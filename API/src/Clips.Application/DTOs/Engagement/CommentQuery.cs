namespace Clips.Application.DTOs.Engagement;

public sealed class CommentQuery
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
