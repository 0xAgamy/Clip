using System;

namespace Clips.Application.DTOs.Authentication;

public class LogoutRequestDto
{

    public string RefreshToken { get; init; } = string.Empty;
}
