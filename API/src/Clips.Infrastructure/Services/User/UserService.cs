using Clips.Application.DTOs.Users;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.Interfaces.Storage;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clips.Infrastructure.Services;

public partial class UserService : IUserService
{
    private const int MaxDisplayNameLength = 50;
    private const int MaxBioLength = 500;

    private readonly ApplicationDbContext _context;
    private readonly UserManager<User> _userManager;
    private readonly IAvatarService _avatarService;
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly ILogger<UserService> _logger;

    public UserService(
        ApplicationDbContext context,
        UserManager<User> userManager,
        IAvatarService avatarService,
        IRefreshTokenService refreshTokenService,
        ILogger<UserService> logger)
    {
        _context = context;
        _userManager = userManager;
        _avatarService = avatarService;
        _refreshTokenService = refreshTokenService;
        _logger = logger;
    }

    public async Task<ApiResponseGeneric<CurrentUserProfileDto>> GetProfileAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);

        if (user is null)
        {
            return Fail<CurrentUserProfileDto>(
                "User not found.",
                ApiErrorType.NotFound);
        }

        return ApiResponseGeneric<CurrentUserProfileDto>.Ok(
            await MapProfileAsync(user, cancellationToken),
            "Profile retrieved.");
    }

    public async Task<ApiResponseGeneric<CurrentUserProfileDto>> UpdateProfileAsync(
        string userId,
        UpdateUserProfileDto model,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);

        if (user is null)
        {
            return Fail<CurrentUserProfileDto>(
                "User not found.",
                ApiErrorType.NotFound);
        }

        if (!TryNormalizeDisplayName(model.DisplayName, out var displayName, out var error))
        {
            LogAccountSettingsRejected(_logger, userId, "InvalidDisplayName");

            return Fail<CurrentUserProfileDto>(error!, ApiErrorType.Validation);
        }

        if (!TryNormalizeBio(model.Bio, out var bio, out error))
        {
            LogAccountSettingsRejected(_logger, userId, "InvalidBio");

            return Fail<CurrentUserProfileDto>(error!, ApiErrorType.Validation);
        }

        user.DisplayName = displayName;
        user.Bio = bio;

        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded)
        {
            LogAccountSettingsRejected(_logger, userId, "ProfileUpdateFailed");

            return Fail<CurrentUserProfileDto>(
                string.Join(" ", result.Errors.Select(item => item.Description)),
                ApiErrorType.Validation);
        }

        LogProfileUpdated(_logger, userId);

        return ApiResponseGeneric<CurrentUserProfileDto>.Ok(
            await MapProfileAsync(user, cancellationToken),
            "Profile updated.");
    }

    public async Task<ApiResponseGeneric<CurrentUserProfileDto>> UploadAvatarAsync(
        string userId,
        Stream fileStream,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);

        if (user is null)
        {
            return Fail<CurrentUserProfileDto>(
                "User not found.",
                ApiErrorType.NotFound);
        }

        try
        {
            await _avatarService.UploadAvatarAsync(
                userId,
                fileStream,
                fileName,
                contentType,
                fileSize,
                cancellationToken);
        }
        catch (ArgumentException ex)
        {
            LogAccountSettingsRejected(_logger, userId, "InvalidAvatarFile");

            return Fail<CurrentUserProfileDto>(ex.Message, ApiErrorType.Validation);
        }
        catch (InvalidOperationException ex)
        {
            LogAccountSettingsRejected(_logger, userId, "AvatarUpdateFailed");

            return Fail<CurrentUserProfileDto>(ex.Message, ApiErrorType.Validation);
        }

        LogAvatarUpdated(_logger, userId);

        // Reload so the returned key/URL reflect the stored avatar.
        _context.ChangeTracker.Clear();
        var updatedUser = await _userManager.FindByIdAsync(userId);

        return ApiResponseGeneric<CurrentUserProfileDto>.Ok(
            await MapProfileAsync(updatedUser!, cancellationToken),
            "Avatar updated.");
    }

    public async Task<ApiResponseGeneric<CurrentUserProfileDto>> DeleteAvatarAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);

        if (user is null)
        {
            return Fail<CurrentUserProfileDto>(
                "User not found.",
                ApiErrorType.NotFound);
        }

        try
        {
            await _avatarService.DeleteAvatarAsync(userId, cancellationToken);
        }
        catch (ArgumentException ex)
        {
            LogAccountSettingsRejected(_logger, userId, "InvalidAvatarDelete");

            return Fail<CurrentUserProfileDto>(ex.Message, ApiErrorType.Validation);
        }
        catch (InvalidOperationException ex)
        {
            LogAccountSettingsRejected(_logger, userId, "AvatarDeleteFailed");

            return Fail<CurrentUserProfileDto>(ex.Message, ApiErrorType.Validation);
        }

        LogAvatarRemoved(_logger, userId);

        _context.ChangeTracker.Clear();
        var updatedUser = await _userManager.FindByIdAsync(userId);

        return ApiResponseGeneric<CurrentUserProfileDto>.Ok(
            await MapProfileAsync(updatedUser!, cancellationToken),
            "Avatar removed.");
    }

    public async Task<ApiResponse> ChangePasswordAsync(
        string userId,
        string? currentDeviceId,
        ChangePasswordDto model,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(model.CurrentPassword) ||
            string.IsNullOrWhiteSpace(model.NewPassword))
        {
            LogAccountSettingsRejected(_logger, userId, "MissingPassword");

            return ApiResponse.Fail(
                "Current and new passwords are required.",
                ApiErrorType.Validation);
        }

        var user = await _userManager.FindByIdAsync(userId);

        if (user is null)
        {
            return ApiResponse.Fail("User not found.", ApiErrorType.NotFound);
        }

        var result = await _userManager.ChangePasswordAsync(
            user,
            model.CurrentPassword,
            model.NewPassword);

        if (!result.Succeeded)
        {
            LogAccountSettingsRejected(_logger, userId, "PasswordChangeFailed");

            return ApiResponse.Fail(
                "Current password is incorrect, or the new password does not meet the password requirements.",
                ApiErrorType.Validation);
        }

        await RevokeOtherSessionsAsync(userId, currentDeviceId, cancellationToken);

        LogPasswordChanged(_logger, userId);

        return ApiResponse.Ok("Password changed.");
    }

    public async Task<ApiResponseGeneric<IReadOnlyList<UserSessionDto>>> GetSessionsAsync(
        string userId,
        string? currentDeviceId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var tokens = await _context.Set<RefreshToken>()
            .AsNoTracking()
            .Where(token =>
                token.UserId == userId &&
                token.RevokedAtUtc == null &&
                token.ExpiresAtUtc > now)
            .OrderByDescending(token => token.LastUsedAtUtc)
            .ToListAsync(cancellationToken);

        var sessions = tokens
            .GroupBy(token => token.DeviceId)
            .Select(group => group.First())
            .Select(token => new UserSessionDto
            {
                DeviceId = token.DeviceId,
                DeviceName = token.DeviceName,
                DeviceType = token.DeviceType,
                CreatedAtUtc = token.CreatedAtUtc,
                LastUsedAtUtc = token.LastUsedAtUtc,
                ExpiresAtUtc = token.ExpiresAtUtc,
                IsCurrent = !string.IsNullOrWhiteSpace(currentDeviceId) &&
                            token.DeviceId == currentDeviceId
            })
            .ToList();

        return ApiResponseGeneric<IReadOnlyList<UserSessionDto>>.Ok(
            sessions,
            "Sessions retrieved.");
    }

    public async Task<ApiResponse> RevokeSessionAsync(
        string userId,
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return ApiResponse.Fail(
                "Device ID is required.",
                ApiErrorType.Validation);
        }

        await _refreshTokenService.RevokeAsync(
            userId,
            deviceId.Trim(),
            cancellationToken);

        LogSessionRevoked(_logger, userId, deviceId.Trim());

        return ApiResponse.Ok("Session revoked.");
    }

    private async Task RevokeOtherSessionsAsync(
        string userId,
        string? currentDeviceId,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        var deviceIds = await _context.Set<RefreshToken>()
            .AsNoTracking()
            .Where(token =>
                token.UserId == userId &&
                token.RevokedAtUtc == null &&
                token.ExpiresAtUtc > now &&
                (string.IsNullOrWhiteSpace(currentDeviceId) ||
                 token.DeviceId != currentDeviceId))
            .Select(token => token.DeviceId)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var deviceId in deviceIds)
        {
            await _refreshTokenService.RevokeAsync(userId, deviceId, cancellationToken);
        }
    }

    private async Task<CurrentUserProfileDto> MapProfileAsync(
        User user,
        CancellationToken cancellationToken)
    {
        var profileImageUrl = string.IsNullOrWhiteSpace(user.AvatarKey)
            ? null
            : await _avatarService.GetAvatarUrlAsync(user.AvatarKey, cancellationToken);

        var roles = await _userManager.GetRolesAsync(user);

        var followerCount = await _context.Set<Follow>()
            .AsNoTracking()
            .CountAsync(follow => follow.FollowingId == user.Id, cancellationToken);

        var followingCount = await _context.Set<Follow>()
            .AsNoTracking()
            .CountAsync(follow => follow.FollowerId == user.Id, cancellationToken);

        return new CurrentUserProfileDto
        {
            UserId = user.Id,
            DisplayName = user.DisplayName,
            Email = user.Email ?? string.Empty,
            Bio = user.Bio,
            ProfileImageUrl = profileImageUrl,
            CreatedAt = user.CreatedAt,
            Roles = roles.ToArray(),
            FollowerCount = followerCount,
            FollowingCount = followingCount
        };
    }

    private static bool TryNormalizeDisplayName(
        string? value,
        out string displayName,
        out string? error)
    {
        displayName = value?.Trim() ?? string.Empty;

        if (displayName.Length == 0)
        {
            error = "Display name is required.";
            return false;
        }

        if (displayName.Length > MaxDisplayNameLength)
        {
            error = $"Display name must be {MaxDisplayNameLength} characters or fewer.";
            return false;
        }

        error = null;
        return true;
    }

    private static bool TryNormalizeBio(
        string? value,
        out string? bio,
        out string? error)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        bio = trimmed.Length == 0 ? null : trimmed;

        if (bio is not null && bio.Length > MaxBioLength)
        {
            error = $"Bio must be {MaxBioLength} characters or fewer.";
            bio = null;
            return false;
        }

        error = null;
        return true;
    }

    private static ApiResponseGeneric<T> Fail<T>(
        string message,
        ApiErrorType errorType)
    {
        return ApiResponseGeneric<T>.Fail(message, errorType);
    }

    [LoggerMessage(
        EventId = LogEvents.ProfileUpdated,
        Level = LogLevel.Information,
        Message = "User {UserId} updated their profile.")]
    private static partial void LogProfileUpdated(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.AvatarUpdated,
        Level = LogLevel.Information,
        Message = "User {UserId} updated their avatar.")]
    private static partial void LogAvatarUpdated(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.AvatarRemoved,
        Level = LogLevel.Information,
        Message = "User {UserId} removed their avatar.")]
    private static partial void LogAvatarRemoved(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.PasswordChanged,
        Level = LogLevel.Information,
        Message = "User {UserId} changed their password.")]
    private static partial void LogPasswordChanged(
        ILogger logger,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.SessionRevoked,
        Level = LogLevel.Information,
        Message = "Revoked session for user {UserId} on device {DeviceId}.")]
    private static partial void LogSessionRevoked(
        ILogger logger,
        string userId,
        string deviceId);

    [LoggerMessage(
        EventId = LogEvents.AccountSettingsRejected,
        Level = LogLevel.Warning,
        Message = "Rejected account settings change for user {UserId} with reason {Reason}.")]
    private static partial void LogAccountSettingsRejected(
        ILogger logger,
        string userId,
        string reason);
}
