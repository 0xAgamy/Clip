using Clips.Application.DTOs.Users;
using Clips.Application.models;

namespace Clips.Application.Interfaces;

public interface IUserService
{
    Task<ApiResponseGeneric<CurrentUserProfileDto>> GetProfileAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<CurrentUserProfileDto>> UpdateProfileAsync(
        string userId,
        UpdateUserProfileDto model,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<CurrentUserProfileDto>> UploadAvatarAsync(
        string userId,
        Stream fileStream,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<CurrentUserProfileDto>> DeleteAvatarAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task<ApiResponse> ChangePasswordAsync(
        string userId,
        string? currentDeviceId,
        ChangePasswordDto model,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<IReadOnlyList<UserSessionDto>>> GetSessionsAsync(
        string userId,
        string? currentDeviceId,
        CancellationToken cancellationToken = default);

    Task<ApiResponse> RevokeSessionAsync(
        string userId,
        string deviceId,
        CancellationToken cancellationToken = default);
}
