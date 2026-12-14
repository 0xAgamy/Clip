using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Engagement;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Storage;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Enums;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Clips.Infrastructure.Services;

public partial class VideoEngagementService : IVideoEngagementService
{
    private readonly ApplicationDbContext _context;
    private readonly IAvatarService _avatarService;
    private readonly ILogger<VideoEngagementService> _logger;
    private readonly VideoSettings _settings;

    public VideoEngagementService(
        ApplicationDbContext context,
        IAvatarService avatarService,
        ILogger<VideoEngagementService> logger,
        IOptions<VideoSettings> videoSettings)
    {
        _context = context;
        _avatarService = avatarService;
        _logger = logger;
        _settings = videoSettings.Value;
    }

    public async Task<ApiResponseGeneric<LikeResultDto>> LikeAsync(
        string userId,
        Guid publicId,
        CancellationToken cancellationToken = default)
    {
        var video = await ResolveVisibleVideoAsync(publicId, userId, cancellationToken);

        if (video is null)
        {
            return Fail<LikeResultDto>("Video not found.", ApiErrorType.NotFound);
        }

        var alreadyLiked = await _context.Set<Like>()
            .AnyAsync(
                like => like.VideoId == video.Id && like.UserId == userId,
                cancellationToken);

        if (!alreadyLiked)
        {
            _context.Set<Like>().Add(new Like
            {
                VideoId = video.Id,
                UserId = userId
            });
            video.LikeCount++;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                LogVideoLiked(_logger, publicId, userId);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                // Concurrent like inserted the same row first; liking is idempotent.
                _context.ChangeTracker.Clear();
                var count = await _context.Set<Like>()
                    .CountAsync(like => like.VideoId == video.Id, cancellationToken);
                return ApiResponseGeneric<LikeResultDto>.Ok(
                    new LikeResultDto { Liked = true, LikeCount = count },
                    "Video liked.");
            }
        }

        return ApiResponseGeneric<LikeResultDto>.Ok(
            new LikeResultDto { Liked = true, LikeCount = video.LikeCount },
            "Video liked.");
    }

    public async Task<ApiResponseGeneric<LikeResultDto>> UnlikeAsync(
        string userId,
        Guid publicId,
        CancellationToken cancellationToken = default)
    {
        var video = await ResolveVisibleVideoAsync(publicId, userId, cancellationToken);

        if (video is null)
        {
            return Fail<LikeResultDto>("Video not found.", ApiErrorType.NotFound);
        }

        var like = await _context.Set<Like>()
            .FirstOrDefaultAsync(
                item => item.VideoId == video.Id && item.UserId == userId,
                cancellationToken);

        if (like is not null)
        {
            _context.Set<Like>().Remove(like);
            video.LikeCount = Math.Max(0, video.LikeCount - 1);
            await _context.SaveChangesAsync(cancellationToken);
            LogVideoUnliked(_logger, publicId, userId);
        }

        return ApiResponseGeneric<LikeResultDto>.Ok(
            new LikeResultDto { Liked = false, LikeCount = video.LikeCount },
            "Video unliked.");
    }

    public async Task<ApiResponseGeneric<PagedResult<CommentDto>>> GetCommentsAsync(
        Guid publicId,
        string? currentUserId,
        CommentQuery query,
        CancellationToken cancellationToken = default)
    {
        var video = await ResolveVisibleVideoAsync(publicId, currentUserId, cancellationToken);

        if (video is null)
        {
            return Fail<PagedResult<CommentDto>>(
                "Video not found.",
                ApiErrorType.NotFound);
        }

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0
            ? _settings.DefaultCommentPageSize
            : Math.Min(query.PageSize, _settings.MaxCommentPageSize);

        var comments = _context.Set<Comment>()
            .AsNoTracking()
            .Where(comment => comment.VideoId == video.Id);

        var totalCount = await comments.CountAsync(cancellationToken);

        var pageItems = await comments
            .Include(comment => comment.User)
            .OrderBy(comment => comment.CreatedAt)
            .ThenBy(comment => comment.Id)
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = new List<CommentDto>(pageItems.Count);

        foreach (var item in pageItems)
        {
            items.Add(await MapCommentAsync(item, cancellationToken));
        }

        return ApiResponseGeneric<PagedResult<CommentDto>>.Ok(
            new PagedResult<CommentDto>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            },
            "Comments retrieved.");
    }

    public async Task<ApiResponseGeneric<CommentDto>> CreateCommentAsync(
        string userId,
        Guid publicId,
        CreateCommentDto model,
        CancellationToken cancellationToken = default)
    {
        var video = await ResolveVisibleVideoAsync(publicId, userId, cancellationToken);

        if (video is null)
        {
            return Fail<CommentDto>("Video not found.", ApiErrorType.NotFound);
        }

        if (!TryNormalizeContent(model.Content, out var content, out var error))
        {
            LogEngagementRejected(_logger, publicId, userId, "InvalidCommentContent");

            return Fail<CommentDto>(error!, ApiErrorType.Validation);
        }

        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == userId, cancellationToken);

        var comment = new Comment
        {
            VideoId = video.Id,
            UserId = userId,
            Content = content
        };

        _context.Set<Comment>().Add(comment);
        video.CommentCount++;
        await _context.SaveChangesAsync(cancellationToken);

        LogCommentCreated(_logger, publicId, comment.Id, userId);

        // Attach the author for mapping without an extra round trip when already loaded.
        comment.User = user!;

        return ApiResponseGeneric<CommentDto>.Ok(
            await MapCommentAsync(comment, cancellationToken),
            "Comment created.");
    }

    public async Task<ApiResponseGeneric<CommentDto>> UpdateCommentAsync(
        string userId,
        Guid publicId,
        int commentId,
        UpdateCommentDto model,
        CancellationToken cancellationToken = default)
    {
        var video = await ResolveVisibleVideoAsync(publicId, userId, cancellationToken);

        if (video is null)
        {
            return Fail<CommentDto>("Video not found.", ApiErrorType.NotFound);
        }

        if (!TryNormalizeContent(model.Content, out var content, out var error))
        {
            LogEngagementRejected(_logger, publicId, userId, "InvalidCommentContent");

            return Fail<CommentDto>(error!, ApiErrorType.Validation);
        }

        var comment = await _context.Set<Comment>()
            .Include(item => item.User)
            .FirstOrDefaultAsync(
                item => item.Id == commentId && item.VideoId == video.Id,
                cancellationToken);

        if (comment is null)
        {
            return Fail<CommentDto>("Comment not found.", ApiErrorType.NotFound);
        }

        if (comment.UserId != userId)
        {
            LogEngagementRejected(_logger, publicId, userId, "NotCommentAuthor");

            return Fail<CommentDto>(
                "You can only edit your own comments.",
                ApiErrorType.Forbidden);
        }

        comment.Content = content;
        comment.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        LogCommentUpdated(_logger, publicId, comment.Id, userId);

        return ApiResponseGeneric<CommentDto>.Ok(
            await MapCommentAsync(comment, cancellationToken),
            "Comment updated.");
    }

    public async Task<ApiResponse> DeleteCommentAsync(
        string userId,
        Guid publicId,
        int commentId,
        CancellationToken cancellationToken = default)
    {
        var video = await ResolveVisibleVideoAsync(publicId, userId, cancellationToken);

        if (video is null)
        {
            return ApiResponse.Fail("Video not found.", ApiErrorType.NotFound);
        }

        var comment = await _context.Set<Comment>()
            .FirstOrDefaultAsync(
                item => item.Id == commentId && item.VideoId == video.Id,
                cancellationToken);

        if (comment is null)
        {
            return ApiResponse.Fail("Comment not found.", ApiErrorType.NotFound);
        }

        var isAuthor = comment.UserId == userId;
        var isVideoOwner = video.UserId == userId;

        if (!isAuthor && !isVideoOwner)
        {
            LogEngagementRejected(_logger, publicId, userId, "DeleteNotAllowed");

            return ApiResponse.Fail(
                "You can only delete your own comments or comments on your videos.",
                ApiErrorType.Forbidden);
        }

        _context.Set<Comment>().Remove(comment);
        video.CommentCount = Math.Max(0, video.CommentCount - 1);
        await _context.SaveChangesAsync(cancellationToken);

        LogCommentDeleted(_logger, publicId, comment.Id, userId);

        return ApiResponse.Ok("Comment deleted.");
    }

    private async Task<Video?> ResolveVisibleVideoAsync(
        Guid publicId,
        string? currentUserId,
        CancellationToken cancellationToken)
    {
        var video = await _context.Set<Video>()
            .FirstOrDefaultAsync(
                item => item.PublicId == publicId && item.DeletedAt == null,
                cancellationToken);

        if (video is null)
        {
            return null;
        }

        var isOwner = !string.IsNullOrWhiteSpace(currentUserId) &&
                      video.UserId == currentUserId;

        if (!isOwner &&
            (video.Status != VideoStatus.Ready ||
             video.Visibility != VideoVisibility.Public))
        {
            LogEngagementRejected(
                _logger,
                publicId,
                currentUserId,
                "NotVisible");

            return null;
        }

        return video;
    }

    private bool TryNormalizeContent(
        string? value,
        out string content,
        out string? error)
    {
        content = value?.Trim() ?? string.Empty;

        if (content.Length == 0)
        {
            error = "Comment content is required.";
            return false;
        }

        if (content.Length > _settings.MaxCommentLength)
        {
            error = $"Comment content must be {_settings.MaxCommentLength} characters or fewer.";
            return false;
        }

        error = null;
        return true;
    }

    private async Task<CommentDto> MapCommentAsync(
        Comment comment,
        CancellationToken cancellationToken)
    {
        var avatarKey = comment.User?.AvatarKey;
        var profileImageUrl = string.IsNullOrWhiteSpace(avatarKey)
            ? null
            : await _avatarService.GetAvatarUrlAsync(avatarKey, cancellationToken);

        return new CommentDto
        {
            Id = comment.Id,
            Content = comment.Content,
            CreatedAt = comment.CreatedAt,
            UpdatedAt = comment.UpdatedAt,
            Author = new CommentAuthorDto
            {
                UserId = comment.UserId,
                DisplayName = comment.User?.DisplayName ?? string.Empty,
                ProfileImageUrl = profileImageUrl
            }
        };
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
    }

    private static ApiResponseGeneric<T> Fail<T>(
        string message,
        ApiErrorType errorType)
    {
        return ApiResponseGeneric<T>.Fail(message, errorType);
    }

    [LoggerMessage(
        EventId = LogEvents.VideoLiked,
        Level = LogLevel.Information,
        Message = "User {UserId} liked video {PublicId}.")]
    private static partial void LogVideoLiked(
        ILogger logger,
        Guid publicId,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.VideoUnliked,
        Level = LogLevel.Information,
        Message = "User {UserId} unliked video {PublicId}.")]
    private static partial void LogVideoUnliked(
        ILogger logger,
        Guid publicId,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.CommentCreated,
        Level = LogLevel.Information,
        Message = "User {UserId} commented on video {PublicId} (comment {CommentId}).")]
    private static partial void LogCommentCreated(
        ILogger logger,
        Guid publicId,
        int commentId,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.CommentUpdated,
        Level = LogLevel.Information,
        Message = "User {UserId} updated comment {CommentId} on video {PublicId}.")]
    private static partial void LogCommentUpdated(
        ILogger logger,
        Guid publicId,
        int commentId,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.CommentDeleted,
        Level = LogLevel.Information,
        Message = "User {UserId} deleted comment {CommentId} on video {PublicId}.")]
    private static partial void LogCommentDeleted(
        ILogger logger,
        Guid publicId,
        int commentId,
        string userId);

    [LoggerMessage(
        EventId = LogEvents.EngagementRejected,
        Level = LogLevel.Warning,
        Message = "Rejected engagement on video {PublicId} for user {UserId} with reason {Reason}.")]
    private static partial void LogEngagementRejected(
        ILogger logger,
        Guid publicId,
        string? userId,
        string reason);
}
