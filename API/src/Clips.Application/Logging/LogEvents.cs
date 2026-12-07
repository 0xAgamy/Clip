namespace Clips.Application.Logging;

public static class LogEvents
{
    // API pipeline (1000-1099)
    public const int UnhandledException = 1002;

    public const int RequestCancelled = 1003;

    // Authentication (2000-2099)
    public const int LoginSucceeded = 2001;

    public const int LoginFailed = 2002;

    public const int RefreshTokenRotated = 2003;

    public const int RefreshTokenReuseDetected = 2004;

    public const int LoginLockedOut = 2005;

    public const int LoginUnverifiedEmail = 2006;

    public const int LoginDeviceLimitReached = 2007;

    public const int RefreshTokenCreated = 2008;

    public const int RefreshTokenRejected = 2009;

    public const int RefreshTokenRevoked = 2010;

    public const int RefreshTokensRevoked = 2011;

    public const int RefreshTokenDeviceLimitReached = 2012;

    public const int RefreshSucceeded = 2013;

    public const int RefreshRejected = 2014;

    public const int RefreshRejectedUserMissing = 2015;

    public const int RefreshRejectedUnverified = 2016;

    public const int RefreshRejectedLockedOut = 2017;

    public const int AccountDeleted = 2018;

    public const int AccountDeleteRejected = 2019;

    public const int AvatarCleanupFailed = 2020;

    public const int LogoutSucceeded = 2021;

    public const int LogoutRejected = 2022;

    public const int SessionsRevoked = 2023;

    public const int JwtTokenGenerated = 2024;

    public const int JwtUserNotFound = 2025;

    public const int RefreshTokenRevokedByToken = 2026;

    public const int LoginRejected = 2027;

    public const int AccountDeleteFailed = 2028;

    public const int SessionsRevokeRejected = 2029;

    // Registration, OTP, password reset, and email (2100-2199)
    public const int RegistrationStarted = 2101;

    public const int OtpSent = 2102;

    public const int OtpVerified = 2103;

    public const int PasswordResetRequested = 2104;

    public const int PasswordResetSucceeded = 2105;

    public const int RegistrationRejected = 2106;

    public const int RegistrationEmailFailed = 2107;

    public const int OtpResendRejected = 2108;

    public const int OtpRejected = 2109;

    public const int PasswordResetRejected = 2110;

    public const int PasswordResetEmailFailed = 2111;

    public const int EmailSent = 2112;

    public const int EmailSendFailed = 2113;

    public const int EmailSendAttempt = 2114;

    public const int PasswordResetCooldown = 2115;
}
