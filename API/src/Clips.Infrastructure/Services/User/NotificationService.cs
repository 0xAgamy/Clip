using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Users;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Storage;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clips.Infrastructure.Services;

public partial class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _context;
    private readonly IAvatarService _avatarService;
    private readonly IRealTimeNotifier _notifier;
    private readonly ILogger<NotificationService> _logger;
    private readonly VideoSettings _settings;

    public NotificationService(
        ApplicationDbContext context,
        IAvatarService avatarService,
        IRealTimeNotifier notifier,
        ILogger<NotificationService> logger,
        IOptions<VideoSettings> videoSettings)
    {
        _context = context;
        _avatarService = avatarService;
        _notifier = notifier;
        _logger = logger;
        _settings = videoSettings.Value;
    }

    public async Task NotifyVideoPublishedAsync(
        int videoId,
        Guid videoPublicId,
        string creatorUserId,
        string videoTitle,
        CancellationToken cancellationToken = default)
    {
        var followerIds = await _context.Set<Follow>()
            .AsNoTracking()
            .Where(follow => follow.FollowingId == creatorUserId)
            .Select(follow => follow.FollowerId)
            .ToListAsync(cancellationToken);

        if (followerIds.Count == 0)
        {
            return;
        }

        var actor = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == creatorUserId, cancellationToken);

        if (actor is null)
        {
            return;
        }

        var message = $"{actor.DisplayName} uploaded a new video: {videoTitle}";
        var createdAt = DateTime.UtcNow;

        var notifications = followerIds
            .Select(followerId => new Notification
            {
                UserId = followerId,
                Type = NotificationTypes.NewVideo,
                Message = message,
                ActorUserId = creatorUserId,
                VideoId = videoId,
                IsRead = false,
                CreatedAt = createdAt
            })
            .ToList();

        _context.Set<Notification>().AddRange(notifications);
        await _context.SaveChangesAsync(cancellationToken);

        LogNotificationCreated(_logger, notifications.Count, videoPublicId, creatorUserId);

        var actorProfileImageUrl = string.IsNullOrWhiteSpace(actor.AvatarKey)
            ? null
            : await _avatarService.GetAvatarUrlAsync(actor.AvatarKey, cancellationToken);

        foreach (var notification in notifications)
        {
            var dto = new NotificationDto
            {
                Id = notification.Id,
                Type = notification.Type,
                Message = notification.Message,
                ActorUserId = notification.ActorUserId,
                ActorDisplayName = actor.DisplayName,
                ProfileImageUrl = actorProfileImageUrl,
                VideoPublicId = videoPublicId,
                VideoTitle = videoTitle,
                IsRead = notification.IsRead,
                CreatedAt = notification.CreatedAt
            };

            await _notifier.NotifyAsync(notification.UserId, dto, cancellationToken);
        }
    }

    public async Task<ApiResponseGeneric<PagedResult<NotificationDto>>> GetMineAsync(
        string userId,
        NotificationQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0
            ? _settings.DefaultNotificationPageSize
            : Math.Min(query.PageSize, _settings.MaxNotificationPageSize);

        var notifications = _context.Set<Notification>()
            .AsNoTracking()
            .Where(notification => notification.UserId == userId);

        var totalCount = await notifications.CountAsync(cancellationToken);

        var pageItems = await notifications
            .Include(notification => notification.ActorUser)
            .Include(notification => notification.Video)
            .OrderByDescending(notification => notification.CreatedAt)
            .ThenByDescending(notification => notification.Id)
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = new List<NotificationDto>(pageItems.Count);

        foreach (var item in pageItems)
        {
            items.Add(await MapAsync(item, cancellationToken));
        }

        return ApiResponseGeneric<PagedResult<NotificationDto>>.Ok(
            new PagedResult<NotificationDto>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            },
            "Notifications retrieved.");
    }

    public async Task<ApiResponseGeneric<UnreadCountDto>> GetUnreadCountAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var count = await _context.Set<Notification>()
            .AsNoTracking()
            .CountAsync(
                notification => notification.UserId == userId && !notification.IsRead,
                cancellationToken);

        return ApiResponseGeneric<UnreadCountDto>.Ok(
            new UnreadCountDto { Count = count },
            "Unread count retrieved.");
    }

    public async Task<ApiResponseGeneric<NotificationDto>> MarkReadAsync(
        string userId,
        int notificationId,
        CancellationToken cancellationToken = default)
    {
        var notification = await _context.Set<Notification>()
            .Include(item => item.ActorUser)
            .Include(item => item.Video)
            .FirstOrDefaultAsync(
                item => item.Id == notificationId && item.UserId == userId,
                cancellationToken);

        if (notification is null)
        {
            return Fail<NotificationDto>(
                "Notification not found.",
                ApiErrorType.NotFound);
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await _context.SaveChangesAsync(cancellationToken);
            LogNotificationRead(_logger, userId, notification.Id);
        }

        return ApiResponseGeneric<NotificationDto>.Ok(
            await MapAsync(notification, cancellationToken),
            "Notification marked as read.");
    }

    public async Task<ApiResponse> MarkAllReadAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        await _context.Set<Notification>()
            .Where(notification => notification.UserId == userId && !notification.IsRead)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(notification => notification.IsRead, true),
                cancellationToken);

        LogNotificationRead(_logger, userId, 0);

        return ApiResponse.Ok("All notifications marked as read.");
    }

    private async Task<NotificationDto> MapAsync(
        Notification notification,
        CancellationToken cancellationToken)
    {
        var actor = notification.ActorUser;
        var profileImageUrl = actor is null || string.IsNullOrWhiteSpace(actor.AvatarKey)
            ? null
            : await _avatarService.GetAvatarUrlAsync(actor.AvatarKey, cancellationToken);

        return new NotificationDto
        {
            Id = notification.Id,
            Type = notification.Type,
            Message = notification.Message,
            ActorUserId = notification.ActorUserId,
            ActorDisplayName = actor?.DisplayName,
            ProfileImageUrl = profileImageUrl,
            VideoPublicId = notification.Video?.PublicId,
            VideoTitle = notification.Video?.Title,
            IsRead = notification.IsRead,
            CreatedAt = notification.CreatedAt
        };
    }

    private static ApiResponseGeneric<T> Fail<T>(
        string message,
        ApiErrorType errorType)
    {
        return ApiResponseGeneric<T>.Fail(message, errorType);
    }

    [LoggerMessage(
        EventId = LogEvents.NotificationCreated,
        Level = LogLevel.Information,
        Message = "Created {Count} notifications for video {VideoPublicId} by user {CreatorUserId}.")]
    private static partial void LogNotificationCreated(
        ILogger logger,
        int count,
        Guid videoPublicId,
        string creatorUserId);

    [LoggerMessage(
        EventId = LogEvents.NotificationRead,
        Level = LogLevel.Information,
        Message = "User {UserId} marked notification {NotificationId} as read.")]
    private static partial void LogNotificationRead(
        ILogger logger,
        string userId,
        int notificationId);
}
