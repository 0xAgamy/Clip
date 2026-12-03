using System;

namespace Clips.Application.DTOs.Authentication;

public class RefreshTokenRequestDto
{
    public string RefreshToken { get; init; } = string.Empty;

}
