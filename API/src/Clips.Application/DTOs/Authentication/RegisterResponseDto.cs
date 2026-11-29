using System;

namespace Clips.Application.DTOs.Authentication;

public class RegisterResponseDto
{
    public string Email { get; init; } = string.Empty;

    public DateTime OtpExpiresAtUtc { get; init; }

    public DateTime ResendAvailableAtUtc { get; init; }

}
