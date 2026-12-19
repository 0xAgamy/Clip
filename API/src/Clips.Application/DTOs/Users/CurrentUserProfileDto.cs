namespace Clips.Application.DTOs.Users;

public sealed class CurrentUserProfileDto
{
    public string UserId { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? Bio { get; init; }

    public string? ProfileImageUrl { get; init; }

    public DateTime CreatedAt { get; init; }

    public IReadOnlyList<string> Roles { get; init; } = [];

    public int FollowerCount { get; init; }

    public int FollowingCount { get; init; }
}
