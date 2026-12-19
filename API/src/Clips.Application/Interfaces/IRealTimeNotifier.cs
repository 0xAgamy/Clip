using Clips.Application.DTOs.Users;

namespace Clips.Application.Interfaces;

public interface IRealTimeNotifier
{
    Task NotifyAsync(
        string userId,
        NotificationDto notification,
        CancellationToken cancellationToken = default);
}
