using System;

namespace Clips.Application.Settings;

public class AuthSettings
{
    public const string SectionName = "Authentication";

    public int MaxActiveDevices { get; set; } = 5;
    public int RefreshTokenReuseGraceSeconds { get; set; } = 30;
}
