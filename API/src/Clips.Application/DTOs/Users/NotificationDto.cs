namespace Clips.Application.DTOs.Users;

public sealed class NotificationDto
{
    public int Id { get; init; }

    public string Type { get; init; } = string.Empty;

    public string? Message { get; init; }

    public string? ActorUserId { get; init; }

    public string? ActorDisplayName { get; init; }

    public string? ProfileImageUrl { get; init; }

    public Guid? VideoPublicId { get; init; }

    public string? VideoTitle { get; init; }

    public bool IsRead { get; init; }

    public DateTime CreatedAt { get; init; }
}
