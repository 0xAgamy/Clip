using Clips.Domain.Enums;

namespace Clips.Application.DTOs.Video;

public sealed class VideoListItemDto
{
    public Guid PublicId { get; init; }

    public string Title { get; init; } = string.Empty;

    public string ThumbnailUrl { get; init; } = string.Empty;

    public int DurationSeconds { get; init; }

    public long ViewCount { get; init; }

    public int LikeCount { get; init; }

    public int CommentCount { get; init; }

    public DateTime CreatedAt { get; init; }

    public VideoVisibility Visibility { get; init; }

    public string OwnerDisplayName { get; init; } = string.Empty;

    public string? OwnerProfileImageUrl { get; init; }
}
