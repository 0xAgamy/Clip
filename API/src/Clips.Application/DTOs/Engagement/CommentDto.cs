namespace Clips.Application.DTOs.Engagement;

public sealed class CommentDto
{
    public int Id { get; init; }

    public string Content { get; init; } = string.Empty;

    public DateTime CreatedAt { get; init; }

    public DateTime? UpdatedAt { get; init; }

    public CommentAuthorDto Author { get; init; } = null!;
}
