namespace Clips.Application.DTOs.Users;

public sealed class FollowUserDto
{
    public string UserId { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string? Bio { get; init; }

    public string? ProfileImageUrl { get; init; }

    public DateTime FollowedAt { get; init; }

    public bool FollowedByMe { get; init; }
}
