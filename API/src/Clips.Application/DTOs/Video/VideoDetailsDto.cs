using Clips.Domain.Enums;

namespace Clips.Application.DTOs.Video;

public sealed class VideoDetailsDto
{
    public Guid PublicId { get; init; }

    public string Title { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string VideoUrl { get; init; } = string.Empty;

    public string ThumbnailUrl { get; init; } = string.Empty;

    public string? PreviewUrl { get; init; }

    public int DurationSeconds { get; init; }

    public long SizeBytes { get; init; }

    public VideoStatus Status { get; init; }

    public VideoVisibility Visibility { get; init; }

    public long ViewCount { get; init; }

    public int LikeCount { get; init; }

    public bool LikedByMe { get; init; }

    public int CommentCount { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime? UpdatedAt { get; init; }

    public VideoOwnerDto Owner { get; init; } = null!;

    public VideoGameDto? Game { get; init; }

    public IReadOnlyList<VideoTagDto> Tags { get; init; } = [];
}
