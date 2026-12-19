
using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.Interfaces.Storage;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Domain.Enums;
using Clips.Domain.Models;
using Clips.Infrastructure.Logging;
using Clips.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clips.Infrastructure.Services.Authentication;

public partial class AuthService : IAuthService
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
        {
                LogLoginRejected(
                    _logger,
                    LogSanitizer.MaskEmail(request.Email),
                    reason: "MissingFields");

                return ApiResponseGeneric<LoginResponseDto>.Fail("Email, Password & Device ID are Required");
        }
        

        var email= request.Email.Trim();
        var user= await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            LogLoginFailed(
                _logger,
                LogSanitizer.MaskEmail(email),
                reason: "UserNotFound");

            return ApiResponseGeneric<LoginResponseDto>.Fail("Invalid Email or Password");
        }
        if(await _userManager.IsLockedOutAsync(user))
        {
            LogLoginLockedOut(_logger, user.Id);

            return ApiResponseGeneric<LoginResponseDto>.Fail("Your Account is Temporarily Locked, Please try again later");
        }
        
        var passwordValid= await _userManager.CheckPasswordAsync(user,request.Password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);

            LogLoginFailed(
                _logger,
                LogSanitizer.MaskEmail(email),
                reason: "InvalidPassword");

            return ApiResponseGeneric<LoginResponseDto>.Fail("Invalid Email or Password");
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        if(!user.EmailConfirmed)
        {
            LogLoginUnverifiedEmail(_logger, user.Id);

            return ApiResponseGeneric<LoginResponseDto>.Fail("Your Email is not Verfied, please verify your email first");
        }
        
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
            LogLoginDeviceLimit(_logger, ex, user.Id);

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

        LogLoginSucceeded(_logger, user.Id);

        return ApiResponseGeneric<LoginResponseDto>.Ok(
            response,
            "Login successful.");

        
    }
    public async Task<ApiResponse> DeleteAccountAsync(string userId, DeleteAccountRequestDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            LogAccountDeleteRejected(
                _logger,
                userId: null,
                reason: "MissingUserId");

            return ApiResponse.Fail("User ID is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            LogAccountDeleteRejected(
                _logger,
                userId,
                reason: "MissingPassword");

            return ApiResponse.Fail(
                "Password is required to delete the account.");
        }
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            LogAccountDeleteRejected(
                _logger,
                userId,
                reason: "UserNotFound");

            return ApiResponse.Fail("User account was not found.");
        }
        if (await _userManager.IsLockedOutAsync(user))
        {
            LogAccountDeleteRejected(
                _logger,
                userId,
                reason: "LockedOut");

            return ApiResponse.Fail(
                "Your account is temporarily locked. Please try again later.");
        }

        var passwordValid = await _userManager.CheckPasswordAsync(
            user,
            request.Password);
        if (!passwordValid)
        {
        
            await _userManager.AccessFailedAsync(user);

            LogAccountDeleteRejected(
                _logger,
                userId,
                reason: "InvalidPassword");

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

        // Decrement denormalised like/comment counters before the user (and, via
        // cascade, their engagement rows) is deleted, so counts stay accurate.
        var likeCountsByVideo = await _context.Set<Like>()
            .Where(like => like.UserId == userId)
            .GroupBy(like => like.VideoId)
            .Select(group => new { VideoId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var commentCountsByVideo = await _context.Set<Comment>()
            .Where(comment => comment.UserId == userId)
            .GroupBy(comment => comment.VideoId)
            .Select(group => new { VideoId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var engagedVideoIds = likeCountsByVideo
            .Select(item => item.VideoId)
            .Concat(commentCountsByVideo.Select(item => item.VideoId))
            .Distinct()
            .ToList();

        if (engagedVideoIds.Count > 0)
        {
            var engagedVideos = await _context.Set<Video>()
                .Where(video => engagedVideoIds.Contains(video.Id))
                .ToListAsync(cancellationToken);

            foreach (var video in engagedVideos)
            {
                var likes = likeCountsByVideo
                    .FirstOrDefault(item => item.VideoId == video.Id)?.Count ?? 0;
                var comments = commentCountsByVideo
                    .FirstOrDefault(item => item.VideoId == video.Id)?.Count ?? 0;

                video.LikeCount = Math.Max(0, video.LikeCount - likes);
                video.CommentCount = Math.Max(0, video.CommentCount - comments);
            }
        }

        await _context.Set<Like>()
            .Where(like => like.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        await _context.Set<Comment>()
            .Where(comment => comment.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        // Both Follow FKs are Restrict, so follow rows in either direction
        // must be removed before the user row can be deleted.
        await _context.Set<Follow>()
            .Where(follow => follow.FollowerId == userId || follow.FollowingId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        // Detach any tracked copies of the deleted rows so the cascade delete
        // below does not try to null their identifying keys.
        foreach (var entry in _context.ChangeTracker.Entries<Follow>().ToList())
        {
            entry.State = EntityState.Detached;
        }

        // Notifications use Restrict FKs on both recipient and actor, so rows
        // in either direction must go before the user row can be deleted.
        await _context.Set<Notification>()
            .Where(notification =>
                notification.UserId == userId || notification.ActorUserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        foreach (var entry in _context.ChangeTracker.Entries<Notification>().ToList())
        {
            entry.State = EntityState.Detached;
        }

        var deleteResult = await _userManager.DeleteAsync(user);
        if (!deleteResult.Succeeded)
        {
            LogAccountDeleteFailed(_logger, userId);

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
                LogAvatarCleanupFailed(
                    _logger,
                    ex,
                    user.AvatarKey,
                    userId);
            }
        }

        LogAccountDeleted(_logger, userId);

        return ApiResponse.Ok(
            "Your account has been deleted successfully.");


    }

    public async Task<ApiResponseGeneric<RefreshAccessTokenResponseDto>> RefreshAccessTokenAsync(RefreshTokenRequestDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            LogRefreshRejected(
                _logger,
                userId: null,
                status: "MissingToken");

            return ApiResponseGeneric<RefreshAccessTokenResponseDto>.Fail(
                "Refresh token is required.");
        }

        var rotation= await _refreshTokenService.RotateAsync(request.RefreshToken,cancellationToken);
        if(rotation.Status != RefreshTokenRotationStatus.Rotated || rotation.NewToken is null)
        {
            LogRefreshRejected(
                _logger,
                userId: rotation.UserId,
                status: rotation.Status.ToString());

            return ApiResponseGeneric<RefreshAccessTokenResponseDto>.Fail("Invalid or Expired refresh token");
        }

        var newToken = rotation.NewToken;
        var user= await _userManager.FindByIdAsync(rotation.UserId);
        if(user is null)
        {
            await KillRotatedSessionAsync(rotation,cancellationToken);

            LogRefreshRejectedUserMissing(_logger, rotation.UserId);

            return ApiResponseGeneric<RefreshAccessTokenResponseDto>.Fail("User account not found");
        }
            
        if (!user.EmailConfirmed)
        {
            await KillRotatedSessionAsync(rotation,cancellationToken);

            LogRefreshRejectedUnverified(_logger, user.Id);

            return ApiResponseGeneric<RefreshAccessTokenResponseDto>.Fail("Your email address is not verified.");
        }

        if(await _userManager.IsLockedOutAsync(user))
        {
             await KillRotatedSessionAsync(rotation,cancellationToken);

             LogRefreshRejectedLockedOut(_logger, user.Id);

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

        LogRefreshSucceeded(_logger, user.Id);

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
            LogSessionsRevokeRejected(_logger, reason: "MissingUserId");

            return ApiResponse.Fail(
                "User ID is required.");
        }

        await _refreshTokenService.RevokeAllAsync(
            userId,
            cancellationToken);

        LogSessionsRevoked(_logger, userId);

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
            LogLogoutRejected(_logger, reason: "MissingToken");

            return ApiResponse.Fail(
                "Refresh token is required.");
        }

        var revoked = await _refreshTokenService.RevokeByTokenAsync(
            request.RefreshToken,
            cancellationToken);

        if (revoked)
        {
            LogLogoutSucceeded(_logger);

            return ApiResponse.Ok("Logged out successfully.");
        }

        LogLogoutRejected(_logger, reason: "NotFound");

        return ApiResponse.Fail("Session not found or already ended.");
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

    [LoggerMessage(
        EventId = LogEvents.LoginSucceeded,
        Level = LogLevel.Information,
        Message = "Login succeeded for user {UserId}.")]
    private static partial void LogLoginSucceeded(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.LoginRejected,
        Level = LogLevel.Warning,
        Message = "Rejected login for {MaskedEmail} with reason {Reason}.")]
    private static partial void LogLoginRejected(
        ILogger logger,
        string maskedEmail,
        string reason);

    [LoggerMessage(
        EventId = LogEvents.LoginFailed,
        Level = LogLevel.Warning,
        Message = "Login failed for {MaskedEmail} with reason {Reason}.")]
    private static partial void LogLoginFailed(
        ILogger logger,
        string maskedEmail,
        string reason);

    [LoggerMessage(
        EventId = LogEvents.LoginLockedOut,
        Level = LogLevel.Warning,
        Message = "Login rejected because user {UserId} is locked out.")]
    private static partial void LogLoginLockedOut(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.LoginUnverifiedEmail,
        Level = LogLevel.Warning,
        Message = "Login rejected because user {UserId} has not verified their email.")]
    private static partial void LogLoginUnverifiedEmail(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.LoginDeviceLimitReached,
        Level = LogLevel.Warning,
        Message = "Login rejected because user {UserId} reached the active-device limit.")]
    private static partial void LogLoginDeviceLimit(
        ILogger logger,
        Exception exception,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.RefreshSucceeded,
        Level = LogLevel.Information,
        Message = "Refreshed the access token for user {UserId}.")]
    private static partial void LogRefreshSucceeded(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.RefreshRejected,
        Level = LogLevel.Warning,
        Message = "Rejected a token refresh for user {UserId} with status {Status}.")]
    private static partial void LogRefreshRejected(
        ILogger logger,
        string? userId,
        string status);

    [LoggerMessage(
        EventId = LogEvents.RefreshRejectedUserMissing,
        Level = LogLevel.Warning,
        Message = "Rejected a token refresh because user {UserId} was not found.")]
    private static partial void LogRefreshRejectedUserMissing(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.RefreshRejectedUnverified,
        Level = LogLevel.Warning,
        Message = "Rejected a token refresh because user {UserId} has not verified their email.")]
    private static partial void LogRefreshRejectedUnverified(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.RefreshRejectedLockedOut,
        Level = LogLevel.Warning,
        Message = "Rejected a token refresh because user {UserId} is locked out.")]
    private static partial void LogRefreshRejectedLockedOut(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.AccountDeleted,
        Level = LogLevel.Information,
        Message = "Deleted the account for user {UserId}.")]
    private static partial void LogAccountDeleted(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.AccountDeleteRejected,
        Level = LogLevel.Warning,
        Message = "Rejected account deletion for user {UserId} with reason {Reason}.")]
    private static partial void LogAccountDeleteRejected(
        ILogger logger,
        string? userId,
        string reason);

    [LoggerMessage(
        EventId = LogEvents.AccountDeleteFailed,
        Level = LogLevel.Warning,
        Message = "Failed to delete the account for user {UserId}.")]
    private static partial void LogAccountDeleteFailed(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.AvatarCleanupFailed,
        Level = LogLevel.Warning,
        Message = "Failed to delete the avatar {AvatarKey} of deleted user {UserId}.")]
    private static partial void LogAvatarCleanupFailed(
        ILogger logger,
        Exception exception,
        string avatarKey,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.LogoutSucceeded,
        Level = LogLevel.Information,
        Message = "Logged out a refresh-token session.")]
    private static partial void LogLogoutSucceeded(
        ILogger logger);

    [LoggerMessage(
        EventId = LogEvents.LogoutRejected,
        Level = LogLevel.Warning,
        Message = "Rejected logout with reason {Reason}.")]
    private static partial void LogLogoutRejected(
        ILogger logger,
        string reason);

    [LoggerMessage(
        EventId = LogEvents.SessionsRevoked,
        Level = LogLevel.Information,
        Message = "Revoked all sessions for user {UserId}.")]
    private static partial void LogSessionsRevoked(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.SessionsRevokeRejected,
        Level = LogLevel.Warning,
        Message = "Rejected revoking all sessions with reason {Reason}.")]
    private static partial void LogSessionsRevokeRejected(
        ILogger logger,
        string reason);
}
