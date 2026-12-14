namespace Clips.Application.DTOs.Engagement;

public sealed class CommentAuthorDto
{
    public string UserId { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string? ProfileImageUrl { get; init; }
}
