using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Users;
using Clips.Application.models;

namespace Clips.Application.Interfaces;

public interface INotificationService
{
    Task NotifyVideoPublishedAsync(
        int videoId,
        Guid videoPublicId,
        string creatorUserId,
        string videoTitle,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<PagedResult<NotificationDto>>> GetMineAsync(
        string userId,
        NotificationQuery query,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<UnreadCountDto>> GetUnreadCountAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task<ApiResponseGeneric<NotificationDto>> MarkReadAsync(
        string userId,
        int notificationId,
        CancellationToken cancellationToken = default);

    Task<ApiResponse> MarkAllReadAsync(
        string userId,
        CancellationToken cancellationToken = default);
}
