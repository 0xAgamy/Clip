namespace Clips.Application.DTOs.Video;

public sealed class VideoOwnerDto
{
    public string UserId { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string? ProfileImageUrl { get; init; }

    public bool FollowedByMe { get; init; }

    public int FollowerCount { get; init; }
}
