namespace Clips.Application.DTOs.Users;

public sealed class NotificationQuery
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
