using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Clips.Infrastructure.Hubs;

/// <summary>
/// Server-to-client only hub. Sends are addressed by user id
/// (<c>Clients.User(...)</c>) from <c>SignalRNotificationSender</c>;
/// clients never invoke hub methods in this MVP.
/// A single API instance is assumed (no backplane); scale-out would
/// require a SignalR backplane such as Redis.
/// </summary>
[Authorize]
public class NotificationsHub : Hub
{
}
