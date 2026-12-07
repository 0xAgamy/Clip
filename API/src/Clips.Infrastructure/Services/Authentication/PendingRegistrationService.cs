using System.Diagnostics;
using System.Globalization;
using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.Interfaces.Email;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Logging;
using Clips.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clips.Infrastructure.Services.Authentication;
public partial class PendingRegistrationService:IPendingRegistrationService
{
    private const string DefaultRole = "User";

    private readonly ApplicationDbContext _context;
    private readonly UserManager<User> _userManager;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IOtpService _otpService;
    private readonly IEmailService _emailService;
    private readonly PendingRegistrationSettings _PendingRegisterationSettings;
    private readonly ILogger<PendingRegistrationService> _logger;


    public PendingRegistrationService(ApplicationDbContext context,
                                    UserManager<User> userManager,
                                    IPasswordHasher<User> passwordHasher,
                                    IOtpService otpService,
                                    IEmailService emailService,
                                    PendingRegistrationSettings pendingRegistrationSettings,
                                    ILogger<PendingRegistrationService> logger)
    {
        _context = context;
        _userManager = userManager;
        _passwordHasher = passwordHasher;
        _otpService=otpService;
        _emailService=emailService;
        _PendingRegisterationSettings=pendingRegistrationSettings;
        _logger=logger;

    }

    public async Task<ApiResponseGeneric<RegisterResponseDto>> RegisterAsync(RegisterRequestDto request,
                                                     CancellationToken cancellationToken = default)
    {
        
        if(string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password) ||
            string.IsNullOrWhiteSpace(request.ConfirmPassword) ||
            string.IsNullOrWhiteSpace(request.UserName)) 
        {
                LogRegistrationRejected(
                    _logger,
                    LogSanitizer.MaskEmail(request.Email),
                    reason: "MissingFields");

                return  ApiResponseGeneric<RegisterResponseDto>.Fail("All Regestration Data is Required");
        }


        if(!string.Equals(request.Password,request.ConfirmPassword,StringComparison.Ordinal))
        {
            LogRegistrationRejected(
                _logger,
                LogSanitizer.MaskEmail(request.Email),
                reason: "PasswordMismatch");

            return ApiResponseGeneric<RegisterResponseDto>.Fail("Password & Confirm Password does not match");
        }

        
        var email = request.Email.Trim();
        var existingUser = await _userManager.FindByEmailAsync(email);


        if (existingUser is not null)
        {
            LogRegistrationRejected(
                _logger,
                LogSanitizer.MaskEmail(email),
                reason: "DuplicateEmail");

            return ApiResponseGeneric<RegisterResponseDto>.Fail("Email Already Exist");
        }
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
                LogOtpResendRejected(
                    _logger,
                    LogSanitizer.MaskEmail(email),
                    reason: "Cooldown");

                return ApiResponseGeneric<RegisterResponseDto>.Fail(
                    "A verification code was recently sent. Please wait before trying again.");
            }

            if (pending.ResendCount >= _PendingRegisterationSettings.MaxOtpResendCount)
            {
                LogOtpResendRejected(
                    _logger,
                    LogSanitizer.MaskEmail(email),
                    reason: "MaxResends");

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

                LogRegistrationRejected(
                    _logger,
                    LogSanitizer.MaskEmail(email),
                    reason: "ValidationFailed");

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

        LogRegistrationStarted(_logger, LogSanitizer.MaskEmail(email));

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
            LogRegistrationEmailFailed(
                _logger,
                ex,
                LogSanitizer.MaskEmail(email));

             return ApiResponseGeneric<RegisterResponseDto>.Fail(
                "Your registration was saved, but the verification email could not be sent. Please try again later.");
        }

        pending.LastOtpSentAtUtc = DateTime.UtcNow;
        if (isResubmission)
        {
            pending.ResendCount++;
        }

        await _context.SaveChangesAsync(cancellationToken);

        LogOtpSent(_logger, LogSanitizer.MaskEmail(email));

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
        {
            LogOtpRejected(
                _logger,
                LogSanitizer.MaskEmail(request.Email),
                reason: "MissingFields",
                attempts: null);

            return ApiResponse.Fail("Email and Verification code are Required");
        }
        
        var normalizedEmail= _userManager.NormalizeEmail(request.Email);
        var pendingReg= await _context.Set<PendingRegisteration>()
                                    .FirstOrDefaultAsync(a=>a.NormalizedEmail == normalizedEmail,
                                    cancellationToken);
        if (pendingReg is null)
        {
            LogOtpRejected(
                _logger,
                LogSanitizer.MaskEmail(request.Email),
                reason: "NotFound",
                attempts: null);

            return ApiResponse.Fail("Registeration Not found or Expired");
        }

        var now = DateTime.UtcNow;

        if (pendingReg.ExpiresAtUtc <= now)
        {
            _context.Set<PendingRegisteration>().Remove(pendingReg);
            await _context.SaveChangesAsync();

            LogOtpRejected(
                _logger,
                LogSanitizer.MaskEmail(pendingReg.Email),
                reason: "Expired",
                attempts: pendingReg.OtpAttempts);

            return ApiResponse.Fail("Registeration is Expired");
        }
        if(pendingReg.OtpAttempts >= _PendingRegisterationSettings.MaxOtpAttempts)
        {
            LogOtpRejected(
                _logger,
                LogSanitizer.MaskEmail(pendingReg.Email),
                reason: "MaxAttempts",
                attempts: pendingReg.OtpAttempts);

            return ApiResponse.Fail("Maximum verification attempts reached. Request a new code.");
        }

        
        if(pendingReg.OtpExpiresAtUtc <= now)
        {
            LogOtpRejected(
                _logger,
                LogSanitizer.MaskEmail(pendingReg.Email),
                reason: "OtpExpired",
                attempts: pendingReg.OtpAttempts);

            return ApiResponse.Fail(
                "Verification code has expired. Request a new code.");
        }

        if(!_otpService.VerifyOtp( request.Otp,pendingReg.OtpHash))
        {
            pendingReg.OtpAttempts++;

            if(pendingReg.OtpAttempts >= _PendingRegisterationSettings.MaxOtpAttempts)
            {
                pendingReg.OtpExpiresAtUtc= now;
            }
            await _context.SaveChangesAsync(cancellationToken);

            LogOtpRejected(
                _logger,
                LogSanitizer.MaskEmail(pendingReg.Email),
                reason: "InvalidCode",
                attempts: pendingReg.OtpAttempts);

            return ApiResponse.Fail(
                "Invalid verification code.");

        }

        var existingUser= await _userManager.FindByEmailAsync(pendingReg.Email);
        if (existingUser is not null)
        {
            _context.Set<PendingRegisteration>().Remove(pendingReg);
            await _context.SaveChangesAsync();

            LogRegistrationRejected(
                _logger,
                LogSanitizer.MaskEmail(pendingReg.Email),
                reason: "DuplicateEmail");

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
        {
            LogRegistrationRejected(
                _logger,
                LogSanitizer.MaskEmail(pendingReg.Email),
                reason: "CreateFailed");

            return ApiResponse.Fail(string.Join("", CreattionResult.Errors.Select(e=>e.Description)));
        }
        
        var roleResult= await _userManager.AddToRoleAsync(user,DefaultRole);
        if(!roleResult.Succeeded)
        {
            LogRegistrationRejected(
                _logger,
                LogSanitizer.MaskEmail(pendingReg.Email),
                reason: "RoleFailed");

            return ApiResponse.Fail(
                "Unable to assign the default role:" +
                string.Join("", roleResult.Errors.Select(e=>e.Description)));
        }
        

        _context.Set<PendingRegisteration>().Remove(pendingReg);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        LogOtpVerified(
            _logger,
            user.Id,
            LogSanitizer.MaskEmail(user.Email));

        return ApiResponse.Ok(
            "Email Verified and Account Created Successfully"
        );



        
        

    }

    public async Task<ApiResponseGeneric<RegisterResponseDto>> ResendOtpAsync(ResendEmailOtpRequestDto request, CancellationToken cancellationToken = default)
    {
        if(string.IsNullOrWhiteSpace(request.Email))
        {
            LogOtpResendRejected(
                _logger,
                LogSanitizer.MaskEmail(request.Email),
                reason: "MissingEmail");

            return ApiResponseGeneric<RegisterResponseDto>.Fail("Email is Required");
        }
        
        var normalizedEmail = _userManager.NormalizeEmail(
            request.Email.Trim());

        var pending = await _context.Set<PendingRegisteration>()
            .FirstOrDefaultAsync(
                x => x.NormalizedEmail == normalizedEmail,
                cancellationToken);
        
        var now= DateTime.UtcNow;

        if(pending is null || pending.ExpiresAtUtc <=now)
        {
            LogOtpResendRejected(
                _logger,
                LogSanitizer.MaskEmail(request.Email),
                reason: "NotFoundOrExpired");

            return ApiResponseGeneric<RegisterResponseDto>.Fail("Registeration not Found or expired, Please Register Again");
        }

        if (pending.LastOtpSentAtUtc.HasValue)
        {
            var resendAvaliableAt= pending.LastOtpSentAtUtc.Value.AddSeconds(_PendingRegisterationSettings.OtpResendCooldownSeconds);
            if (now < resendAvaliableAt)
            {
                LogOtpResendRejected(
                    _logger,
                    LogSanitizer.MaskEmail(pending.Email),
                    reason: "Cooldown");

                return ApiResponseGeneric<RegisterResponseDto>.Fail("Please Wait before requesting another Verfication code ");
            }
            
            
        }

        if(pending.ResendCount >= _PendingRegisterationSettings.MaxOtpResendCount)
        {
            LogOtpResendRejected(
                _logger,
                LogSanitizer.MaskEmail(pending.Email),
                reason: "MaxResends");

            return ApiResponseGeneric<RegisterResponseDto>.Fail("Max resend attempts reached");
        }
        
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
            LogRegistrationEmailFailed(
                _logger,
                ex,
                LogSanitizer.MaskEmail(pending.Email));

            return ApiResponseGeneric<RegisterResponseDto>.Fail("The Verification Email Could not be sent, Please Try again Later");
        }
            
        pending.LastOtpSentAtUtc= DateTime.UtcNow;

        pending.ResendCount++;
        await _context.SaveChangesAsync(cancellationToken);

        LogOtpSent(_logger, LogSanitizer.MaskEmail(pending.Email));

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

    [LoggerMessage(
        EventId = LogEvents.RegistrationStarted,
        Level = LogLevel.Information,
        Message = "Started registration for {MaskedEmail}.")]
    private static partial void LogRegistrationStarted(
        ILogger logger,
        string maskedEmail);

    [LoggerMessage(
        EventId = LogEvents.OtpSent,
        Level = LogLevel.Information,
        Message = "Sent a registration verification code to {MaskedEmail}.")]
    private static partial void LogOtpSent(
        ILogger logger,
        string maskedEmail);

    [LoggerMessage(
        EventId = LogEvents.OtpVerified,
        Level = LogLevel.Information,
        Message = "Verified the registration email for user {UserId} ({MaskedEmail}).")]
    private static partial void LogOtpVerified(
        ILogger logger,
        string userId,
        string maskedEmail);

    [LoggerMessage(
        EventId = LogEvents.RegistrationRejected,
        Level = LogLevel.Warning,
        Message = "Rejected registration for {MaskedEmail} with reason {Reason}.")]
    private static partial void LogRegistrationRejected(
        ILogger logger,
        string maskedEmail,
        string reason);

    [LoggerMessage(
        EventId = LogEvents.RegistrationEmailFailed,
        Level = LogLevel.Error,
        Message = "Failed to send a registration email to {MaskedEmail}.")]
    private static partial void LogRegistrationEmailFailed(
        ILogger logger,
        Exception exception,
        string maskedEmail);

    [LoggerMessage(
        EventId = LogEvents.OtpResendRejected,
        Level = LogLevel.Warning,
        Message = "Rejected an OTP resend for {MaskedEmail} with reason {Reason}.")]
    private static partial void LogOtpResendRejected(
        ILogger logger,
        string maskedEmail,
        string reason);

    [LoggerMessage(
        EventId = LogEvents.OtpRejected,
        Level = LogLevel.Warning,
        Message = "Rejected an OTP for {MaskedEmail} with reason {Reason} after {Attempts} attempts.")]
    private static partial void LogOtpRejected(
        ILogger logger,
        string maskedEmail,
        string reason,
        int? attempts);

  
}
