namespace Clips.Application.DTOs.Users;

public sealed class UserSessionDto
{
    public string DeviceId { get; init; } = string.Empty;

    public string? DeviceName { get; init; }

    public string? DeviceType { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    public DateTime LastUsedAtUtc { get; init; }

    public DateTime ExpiresAtUtc { get; init; }

    public bool IsCurrent { get; init; }
}
