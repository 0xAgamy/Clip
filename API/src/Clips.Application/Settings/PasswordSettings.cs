using System;

namespace Clips.Application.Settings;

public class PasswordSettings
{
    public const string SectionName = "PasswordReset";

    public int CodeExpirationMinutes { get; set; } = 15;

    public int ResendCooldownSeconds { get; set; } = 60;

    public int MaxAttempts { get; set; } = 5;
}
