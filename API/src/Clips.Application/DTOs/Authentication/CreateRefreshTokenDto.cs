using System;

namespace Clips.Application.DTOs.Authentication;

public class CreateRefreshTokenDto
{
   public string UserId { get; init; } = string.Empty;

    public string DeviceId { get; init; } = string.Empty;

    public string? DeviceName { get; init; }

    public string? DeviceType { get; init; }
}
