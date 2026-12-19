using Clips.Application.DTOs.Users;
using Clips.Application.Interfaces;
using Clips.Application.Logging;
using Clips.Infrastructure.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Clips.Infrastructure.Services;

public partial class SignalRNotificationSender : IRealTimeNotifier
{
    private readonly IHubContext<NotificationsHub> _hub;
    private readonly ILogger<SignalRNotificationSender> _logger;

    public SignalRNotificationSender(
        IHubContext<NotificationsHub> hub,
        ILogger<SignalRNotificationSender> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public async Task NotifyAsync(
        string userId,
        NotificationDto notification,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _hub.Clients
                .User(userId)
                .SendAsync("NotificationReceived", notification, cancellationToken);
        }
        catch (Exception ex)
        {
            // Pushes are best-effort: the notification row is already stored
            // and the client refetches it from the list API.
            LogNotificationPushFailed(_logger, ex, userId, notification.Id);
        }
    }

    [LoggerMessage(
        EventId = LogEvents.NotificationPushFailed,
        Level = LogLevel.Warning,
        Message = "Failed to push notification {NotificationId} to user {UserId}.")]
    private static partial void LogNotificationPushFailed(
        ILogger logger,
        Exception exception,
        string userId,
        int notificationId);
}
