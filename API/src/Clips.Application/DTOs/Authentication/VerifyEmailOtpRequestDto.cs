using System;

namespace Clips.Application.DTOs.Authentication;

public class VerifyEmailOtpRequestDto
{
    public string Email { get; init; } = string.Empty;

    public string Otp { get; init; } = string.Empty;
}
