using System;

namespace Clips.Application.DTOs.Authentication;

public class ResetPasswordRequestDto
{
    public string Email { get; init; } = string.Empty;

    public string Code { get; init; } = string.Empty;

    public string NewPassword { get; init; } = string.Empty;

    public string ConfirmPassword { get; init; } = string.Empty;
}
