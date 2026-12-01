
using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.Interfaces.Storage;
using Clips.Application.models;
using Clips.Domain.Enums;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clips.Infrastructure.Services.Authentication;

public class AuthService : IAuthService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<User> _userManager;
    private readonly IJwtService _jwtService;
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly IPendingRegistrationService _pendingRegistrationService;
    private readonly IAvatarService _avatarService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(ApplicationDbContext context, UserManager<User> userManager, IJwtService jwtService,
                            IPendingRegistrationService pendingRegistration, IRefreshTokenService refreshTokenService,
                            IAvatarService avatarService, ILogger<AuthService> logger)
    {
        _context= context;
        _userManager=userManager;
        _jwtService=jwtService;
        _refreshTokenService=refreshTokenService;
        _pendingRegistrationService=pendingRegistration;
        _avatarService=avatarService;
        _logger=logger;
    }



    public async Task<ApiResponseGeneric<LoginResponseDto>> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default)
    {
        if(string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password) ||
            string.IsNullOrWhiteSpace(request.DeviceId))
                return ApiResponseGeneric<LoginResponseDto>.Fail("Email, Password & Device ID are Required");
        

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

        await _userManager.ResetAccessFailedCountAsync(user);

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
    public async Task<ApiResponse> DeleteAccountAsync(string userId, DeleteAccountRequestDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return ApiResponse.Fail("User ID is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            return ApiResponse.Fail(
                "Password is required to delete the account.");
        }
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return ApiResponse.Fail("User account was not found.");
        }
        if (await _userManager.IsLockedOutAsync(user))
        {
            return ApiResponse.Fail(
                "Your account is temporarily locked. Please try again later.");
        }

        var passwordValid = await _userManager.CheckPasswordAsync(
            user,
            request.Password);
        if (!passwordValid)
        {
        
            await _userManager.AccessFailedAsync(user);

            return ApiResponse.Fail("Incorrect password.");
        }
        await _userManager.ResetAccessFailedCountAsync(user);

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);
        
        await _context.Set<RefreshToken>()
            .Where(x => x.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        await _context.Set<PasswordReset>()
            .Where(x => x.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        
         if (!string.IsNullOrWhiteSpace(user.Email))
        {
            var normalizedEmail = _userManager.NormalizeEmail(user.Email);

            await _context.Set<PendingRegisteration>()
                .Where(x => x.NormalizedEmail == normalizedEmail)
                .ExecuteDeleteAsync(cancellationToken);
        }

        var deleteResult = await _userManager.DeleteAsync(user);
        if (!deleteResult.Succeeded)
        {
            return ApiResponse.Fail(
                string.Join(
                    " ",
                    deleteResult.Errors.Select(x => x.Description)));
        }

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(user.AvatarKey))
        {
            try
            {
                await _avatarService.DeleteAvatarByKeyAsync(
                    user.AvatarKey,
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to delete the avatar {AvatarKey} of deleted user {UserId}.",
                    user.AvatarKey,
                    userId);
            }
        }

        return ApiResponse.Ok(
            "Your account has been deleted successfully.");


    }

    public async Task<ApiResponseGeneric<RefreshAccessTokenResponseDto>> RefreshAccessTokenAsync(RefreshTokenRequestDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return ApiResponseGeneric<RefreshAccessTokenResponseDto>.Fail(
                "Refresh token is required.");
        }

        var rotation= await _refreshTokenService.RotateAsync(request.RefreshToken,cancellationToken);
        if(rotation.Status != RefreshTokenRotationStatus.Rotated || rotation.NewToken is null)
        {
            return ApiResponseGeneric<RefreshAccessTokenResponseDto>.Fail("Invalid or Expired refresh token");
        }

        var newToken = rotation.NewToken;
        var user= await _userManager.FindByIdAsync(rotation.UserId);
        if(user is null)
        {
            await KillRotatedSessionAsync(rotation,cancellationToken);
            return ApiResponseGeneric<RefreshAccessTokenResponseDto>.Fail("User account not found");
        }
            
        if (!user.EmailConfirmed)
        {
            await KillRotatedSessionAsync(rotation,cancellationToken);
            return ApiResponseGeneric<RefreshAccessTokenResponseDto>.Fail("Your email address is not verified.");
        }

        if(await _userManager.IsLockedOutAsync(user))
        {
             await KillRotatedSessionAsync(rotation,cancellationToken);
              return ApiResponseGeneric<RefreshAccessTokenResponseDto>.Fail(
                "Your account is temporarily locked.");
        }
        var accessToken= await _jwtService.GenerateAccessTokenAsync(user.Id,rotation.DeviceId,cancellationToken);
        var response= new RefreshAccessTokenResponseDto
        {
            AccessToken= accessToken.Token,
            AccessTokenExpiresAtUtc= accessToken.ExpiresAtUtc,
            RefreshToken=newToken.Token,
            RefreshTokenExpiresAtUtc=newToken.ExpiresAtUtc
        };
        return ApiResponseGeneric<RefreshAccessTokenResponseDto>.Ok(
            response,
            "Access token refreshed successfully.");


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

    public async Task<ApiResponse> RevokeAllSessionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return ApiResponse.Fail(
                "User ID is required.");
        }

        await _refreshTokenService.RevokeAllAsync(
            userId,
            cancellationToken);

        return ApiResponse.Ok(
            "All sessions have been revoked.");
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

    public async Task<ApiResponse> LogoutAsync(LogoutRequestDto request,CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return ApiResponse.Fail(
                "Refresh token is required.");
        }

        var revoked = await _refreshTokenService.RevokeByTokenAsync(
            request.RefreshToken,
            cancellationToken);

        return revoked
            ? ApiResponse.Ok("Logged out successfully.")
            : ApiResponse.Fail("Session not found or already ended.");
    }










    private async Task KillRotatedSessionAsync(
        RefreshTokenRotationResultDto rotation,
        CancellationToken cancellationToken)
    {
        if (rotation.NewToken is not null)
        {
            await _refreshTokenService.RevokeByTokenAsync(
                rotation.NewToken.Token,
                cancellationToken);
        }
    }
}
