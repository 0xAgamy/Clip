
using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.models;
using Clips.Domain.Models;
using Microsoft.AspNetCore.Identity;

namespace Clips.Infrastructure.Services.Authentication;

public class AuthService : IAuthService
{
    private readonly UserManager<User> _userManager;
    private readonly IJwtService _jwtService;
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly IPendingRegistrationService _pendingRegistrationService;

    public AuthService(UserManager<User> userManager, IJwtService jwtService,
                            IPendingRegistrationService pendingRegistration, IRefreshTokenService refreshTokenService)
    {
        _userManager=userManager;
        _jwtService=jwtService;
        _refreshTokenService=refreshTokenService;
        _pendingRegistrationService=pendingRegistration;
        
    }
    public async Task<ApiResponseGeneric<LoginResponseDto>> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default)
    {
        if(string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
                return ApiResponseGeneric<LoginResponseDto>.Fail("Email & Passwrod are Required");
        

        var email= request.Email.Trim();
        var user= await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return ApiResponseGeneric<LoginResponseDto>.Fail("Invalid Email or Password");
        }
        if(await _userManager.IsLockedOutAsync(user))
        {
            return ApiResponseGeneric<LoginResponseDto>.Fail("Your Account is Temporarily Locked, Please try again later");
        }
        
        var passwordValid= await _userManager.CheckPasswordAsync(user,request.Password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);
            return ApiResponseGeneric<LoginResponseDto>.Fail("Invalid Email or Password");
        }
        if(!user.EmailConfirmed)
            return ApiResponseGeneric<LoginResponseDto>.Fail("Your Email is not Verfied, please verify your email first");
        
        RefreshTokenResultDto refreshToken;
        try
        {
            refreshToken= await _refreshTokenService.CreateAsync(
                new CreateRefreshTokenDto
                {
                    UserId=user.Id,
                    DeviceId=request.DeviceId,
                    DeviceName = request.DeviceName,
                    DeviceType = request.DeviceType
                },cancellationToken
            );
        }catch (InvalidOperationException ex)
        {
            return ApiResponseGeneric<LoginResponseDto>.Fail(ex.Message);
        }

        var accessToken = await _jwtService.GenerateAccessTokenAsync(
            user.Id,
            request.DeviceId.Trim(),
            cancellationToken);
        
        var roles = await _userManager.GetRolesAsync(user);
        var response = new LoginResponseDto
        {
            UserId = user.Id,
            DisplayName = user.DisplayName,
            Email = user.Email ?? string.Empty,
            AccessToken = accessToken.Token,
            AccessTokenExpiresAtUtc = accessToken.ExpiresAtUtc,
            RefreshToken = refreshToken.Token,
            RefreshTokenExpiresAtUtc = refreshToken.ExpiresAtUtc,
            Roles = roles.ToList()
        };

        return ApiResponseGeneric<LoginResponseDto>.Ok(
            response,
            "Login successful.");

        
    }

    public Task<ApiResponseGeneric<RegisterResponseDto>> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken = default)
    {
       return  _pendingRegistrationService.RegisterAsync(request,cancellationToken);
        
    }

    public Task<ApiResponseGeneric<RegisterResponseDto>> ResendOtpAsync(ResendEmailOtpRequestDto request, CancellationToken cancellationToken = default)
    {
        return _pendingRegistrationService.ResendOtpAsync(
            request,
            cancellationToken);
    }

    public  Task<ApiResponseGeneric<RegisterResponseDto>> SendOtpAsync(SendOtpRequestDto request, CancellationToken cancellationToken = default)
    {
       return   _pendingRegistrationService.ResendOtpAsync(
            new ResendEmailOtpRequestDto { Email = request.Email },
            cancellationToken);
    }

    public Task<ApiResponse> VerifyEmailAsync(VerifyEmailOtpRequestDto request, CancellationToken cancellationToken = default)
    {
        return _pendingRegistrationService.VerifyEmailAsync(
            request,
            cancellationToken);
    }
}
