using System.Diagnostics;
using System.Globalization;
using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.Interfaces.Email;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Clips.Infrastructure.Services.Authentication;
public class PendingRegistrationService:IPendingRegistrationService
{
    private const string DefaultRole = "User";

    private readonly ApplicationDbContext _context;
    private readonly UserManager<User> _userManager;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IOtpService _otpService;
    private readonly IEmailService _emailService;
    private readonly PendingRegistrationSettings _PendingRegisterationSettings;


    public PendingRegistrationService(ApplicationDbContext context,
                                    UserManager<User> userManager,
                                    IPasswordHasher<User> passwordHasher,
                                    IOtpService otpService,
                                    IEmailService emailService,
                                    PendingRegistrationSettings pendingRegistrationSettings)
    {
        _context = context;
        _userManager = userManager;
        _passwordHasher = passwordHasher;
        _otpService=otpService;
        _emailService=emailService;
        _PendingRegisterationSettings=pendingRegistrationSettings;

    }

    public async Task<ApiResponseGeneric<RegisterResponseDto>> RegisterAsync(RegisterRequestDto request,
                                                     CancellationToken cancellationToken = default)
    {
        
        if(string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password) ||
            string.IsNullOrWhiteSpace(request.ConfirmPassword) ||
            string.IsNullOrWhiteSpace(request.UserName)) 
                return  ApiResponseGeneric<RegisterResponseDto>.Fail("All Regestration Data is Required");


        if(!string.Equals(request.Password,request.ConfirmPassword,StringComparison.Ordinal))
            return ApiResponseGeneric<RegisterResponseDto>.Fail("Password & Confirm Password does not match");

        
        var email = request.Email.Trim();
        var existingUser = await _userManager.FindByEmailAsync(email);


        if (existingUser is not null) return ApiResponseGeneric<RegisterResponseDto>.Fail("Email Already Exist");
        var normalizedEmail = _userManager.NormalizeEmail(email);

        var now= DateTime.UtcNow;
        var pending = await _context.Set<PendingRegisteration>()
                                    .FirstOrDefaultAsync(
                                        x=>x.NormalizedEmail== normalizedEmail,
                                        cancellationToken);
        var isExpired = pending is not null && pending.ExpiresAtUtc <= now;
        var isResubmission = pending is not null && !isExpired;

        if (isResubmission)
        {
            if (pending!.LastOtpSentAtUtc.HasValue &&
                now < pending.LastOtpSentAtUtc.Value.AddSeconds(
                    _PendingRegisterationSettings.OtpResendCooldownSeconds))
            {
                return ApiResponseGeneric<RegisterResponseDto>.Fail(
                    "A verification code was recently sent. Please wait before trying again.");
            }

            if (pending.ResendCount >= _PendingRegisterationSettings.MaxOtpResendCount)
            {
                return ApiResponseGeneric<RegisterResponseDto>.Fail(
                    "Maximum verification code requests reached. " +
                    "Please use the last code you received or try again later.");
            }
        }
        var temporaryUser = new User
        {
            DisplayName = request.UserName.Trim(),
            Email = email,
            UserName = email
        };


        foreach (var passwordValidator in _userManager.PasswordValidators)
        {
            var validationResult=await passwordValidator.ValidateAsync(
                _userManager,
                temporaryUser,
                request.Password
            );

            if (!validationResult.Succeeded)
            {
                var errors= string.Join(" ", validationResult.Errors.Select(x => x.Description));
                return ApiResponseGeneric<RegisterResponseDto>.Fail(errors);
            }

        }

        var otp= _otpService.GenerateOtp();
        if (pending is null)
        {
            pending= new PendingRegisteration{
                Id= Guid.NewGuid(),
                CreatedAtUtc= now,
                ExpiresAtUtc= now.AddHours(_PendingRegisterationSettings.RegistrationExpirationHours),
                ResendCount=0

            };
            await _context.Set<PendingRegisteration>().AddAsync(pending,cancellationToken);
        }
        else if (isExpired)
        {
            pending.CreatedAtUtc = now;
            pending.ExpiresAtUtc = now.AddHours(
                _PendingRegisterationSettings.RegistrationExpirationHours);
            pending.ResendCount = 0;
            pending.LastOtpSentAtUtc = null;
        }

        pending.FullName = request.UserName.Trim();
        pending.Email = email;
        pending.NormalizedEmail = normalizedEmail!;
        pending.PasswordHash = _passwordHasher.HashPassword(
            temporaryUser,
            request.Password);

        pending.OtpHash = _otpService.HashOtp(otp);
        pending.OtpExpiresAtUtc = now.AddMinutes(
            _PendingRegisterationSettings.OtpExpirationMinutes);
        pending.OtpAttempts = 0;

        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            
            await _emailService.SendEmailAsync(
                email,
                "Verify your email address",
                $"Your CvAi verification code is: {otp}\n" +
                $"This code expires in {_PendingRegisterationSettings.OtpExpirationMinutes} minutes.",
                cancellationToken
            );

        }
        catch(Exception ex)
        {
            //loging
             return ApiResponseGeneric<RegisterResponseDto>.Fail(
                "Your registration was saved, but the verification email could not be sent. Please try again later.");
        }

        pending.LastOtpSentAtUtc = DateTime.UtcNow;
        if (isResubmission)
        {
            pending.ResendCount++;
        }

        await _context.SaveChangesAsync(cancellationToken);
        var sentAt = pending.LastOtpSentAtUtc.Value;


        return ApiResponseGeneric<RegisterResponseDto>.Ok(
            new RegisterResponseDto
            {
                Email = pending.Email,
                OtpExpiresAtUtc = pending.OtpExpiresAtUtc,
                ResendAvailableAtUtc = sentAt.AddSeconds(
                    _PendingRegisterationSettings.OtpResendCooldownSeconds)
            },
            "Registration saved. Please check your email for the verification code.");






        

        


    }

    public async Task<ApiResponse> VerifyEmailAsync(VerifyEmailOtpRequestDto request, CancellationToken cancellationToken = default)
    {
        if(string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Otp)) 
            return ApiResponse.Fail("Email and Verification code are Required");
        
        var normalizedEmail= _userManager.NormalizeEmail(request.Email);
        var pendingReg= await _context.Set<PendingRegisteration>()
                                    .FirstOrDefaultAsync(a=>a.NormalizedEmail == normalizedEmail,
                                    cancellationToken);
        if (pendingReg is null) return ApiResponse.Fail("Registeration Not found or Expired");

        var now = DateTime.UtcNow;

        if (pendingReg.ExpiresAtUtc <= now)
        {
            _context.Set<PendingRegisteration>().Remove(pendingReg);
            await _context.SaveChangesAsync();
            return ApiResponse.Fail("Registeration is Expired");
        }
        if(pendingReg.OtpAttempts >= _PendingRegisterationSettings.MaxOtpAttempts)
            return ApiResponse.Fail("Maximum verification attempts reached. Request a new code.");

        
        if(pendingReg.OtpExpiresAtUtc <= now)
            return ApiResponse.Fail(
                "Verification code has expired. Request a new code.");

        if(!_otpService.VerifyOtp( request.Otp,pendingReg.OtpHash))
        {
            pendingReg.OtpAttempts++;

            if(pendingReg.OtpAttempts >= _PendingRegisterationSettings.MaxOtpAttempts)
            {
                pendingReg.OtpExpiresAtUtc= now;
            }
            await _context.SaveChangesAsync(cancellationToken);

            return ApiResponse.Fail(
                "Invalid verification code.");

        }

        var existingUser= await _userManager.FindByEmailAsync(pendingReg.Email);
        if (existingUser is not null)
        {
            _context.Set<PendingRegisteration>().Remove(pendingReg);
            await _context.SaveChangesAsync();
            return ApiResponse.Fail("An Account with this Email is Aleady Exist");
        }
            
        using var transaction= await _context.Database.BeginTransactionAsync(cancellationToken);

        var user= new User
        {
            Id= Guid.NewGuid().ToString(),
            DisplayName=pendingReg.FullName,
            Email=pendingReg.Email,
            UserName=pendingReg.Email,
            NormalizedEmail=pendingReg.NormalizedEmail,
            NormalizedUserName= _userManager.NormalizeEmail(pendingReg.Email),
            EmailConfirmed=true,
            PasswordHash=pendingReg.PasswordHash,
        };

        var CreattionResult= await _userManager.CreateAsync(user);
        if (!CreattionResult.Succeeded)
            return ApiResponse.Fail(string.Join("", CreattionResult.Errors.Select(e=>e.Description)));
        
        var roleResult= await _userManager.AddToRoleAsync(user,DefaultRole);
        if(!roleResult.Succeeded)
            return ApiResponse.Fail(
                "Unable to assign the default role:" +
                string.Join("", roleResult.Errors.Select(e=>e.Description)));
        

        _context.Set<PendingRegisteration>().Remove(pendingReg);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return ApiResponse.Ok(
            "Email Verified and Account Created Successfully"
        );



        
        


    }

    public async Task<ApiResponseGeneric<RegisterResponseDto>> ResendOtpAsync(ResendEmailOtpRequestDto request, CancellationToken cancellationToken = default)
    {
        if(string.IsNullOrWhiteSpace(request.Email))
            return ApiResponseGeneric<RegisterResponseDto>.Fail("Email is Required");
        
        var normalizedEmail = _userManager.NormalizeEmail(
            request.Email.Trim());

        var pending = await _context.Set<PendingRegisteration>()
            .FirstOrDefaultAsync(
                x => x.NormalizedEmail == normalizedEmail,
                cancellationToken);
        
        var now= DateTime.UtcNow;

        if(pending is null || pending.ExpiresAtUtc <=now)
            return ApiResponseGeneric<RegisterResponseDto>.Fail("Registeration not Found or expired, Please Register Again");

        if (pending.LastOtpSentAtUtc.HasValue)
        {
            var resendAvaliableAt= pending.LastOtpSentAtUtc.Value.AddSeconds(_PendingRegisterationSettings.OtpResendCooldownSeconds);
            if (now < resendAvaliableAt)
                return ApiResponseGeneric<RegisterResponseDto>.Fail("Please Wait before requesting another Verfication code ");
            
            
        }

        if(pending.ResendCount >= _PendingRegisterationSettings.MaxOtpResendCount)
            return ApiResponseGeneric<RegisterResponseDto>.Fail("Max resend attempts reached");
        
        var otp= _otpService.GenerateOtp();
        pending.OtpHash= _otpService.HashOtp(otp);
        pending.OtpExpiresAtUtc=now.AddMinutes(_PendingRegisterationSettings.OtpExpirationMinutes);
        pending.OtpAttempts=0;

        await _context.SaveChangesAsync(cancellationToken);
        try
        {
            await _emailService.SendEmailAsync(pending.Email,
            "Your New CLIP Verification Code is",
            $"Your New ClIP Verfication Cdoe is: {otp}\n" + 
            $"This Code Expired in {_PendingRegisterationSettings.OtpExpirationMinutes} Minuts",
            cancellationToken);
        }
        catch(Exception ex)
        {
            return ApiResponseGeneric<RegisterResponseDto>.Fail("The Verification Email Could not be sent, Please Try again Later");
        }
            
        pending.LastOtpSentAtUtc= DateTime.UtcNow;

        pending.ResendCount++;
        await _context.SaveChangesAsync(cancellationToken);

        var sentAt = pending.LastOtpSentAtUtc.Value;

        return ApiResponseGeneric<RegisterResponseDto>.Ok(
            new RegisterResponseDto
            {
                Email = pending.Email,
                OtpExpiresAtUtc = pending.OtpExpiresAtUtc,
                ResendAvailableAtUtc = sentAt.AddSeconds(
                    _PendingRegisterationSettings.OtpResendCooldownSeconds)
            },
            "A new verification code has been sent.");
    }

  
}
