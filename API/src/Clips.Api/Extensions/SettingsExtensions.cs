using Clips.Application.Settings;
using Microsoft.Extensions.Options;

namespace Clips.Api.Extensions;

public static class SettingsExtensions
{
    public static IServiceCollection AddApplicationSettings(this IServiceCollection services)
    {
        services.AddPasswordSettings();
        services.AddAuthSettings();
        services.AddPendingRegistrationSettings();
        services.AddEmailSettings();
        services.AddVideoSettings();
        services.AddAdminSeedSettings();

        return services;
    }

    private static IServiceCollection AddAdminSeedSettings(this IServiceCollection services)
    {
        services.AddOptions<AdminSeedSettings>()
            .BindConfiguration(AdminSeedSettings.SectionName)
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.Email),
                "AdminSeed:Email is required.")
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.Password) &&
                            settings.Password.Length >= 6,
                "AdminSeed:Password must be at least 6 characters.")
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.DisplayName),
                "AdminSeed:DisplayName is required.")
            .ValidateOnStart();

        services.AddSingleton(sp =>
            sp.GetRequiredService<IOptions<AdminSeedSettings>>().Value);

        return services;
    }

    private static IServiceCollection AddPasswordSettings(this IServiceCollection services)
    {
        services.AddOptions<PasswordSettings>()
            .BindConfiguration(PasswordSettings.SectionName)
            .Validate(
                settings => settings.CodeExpirationMinutes > 0,
                "PasswordReset:CodeExpirationMinutes must be positive.")
            .Validate(
                settings => settings.ResendCooldownSeconds >= 0,
                "PasswordReset:ResendCooldownSeconds must not be negative.")
            .Validate(
                settings => settings.MaxAttempts > 0,
                "PasswordReset:MaxAttempts must be positive.")
            .ValidateOnStart();


        services.AddSingleton(sp =>
            sp.GetRequiredService<IOptions<PasswordSettings>>().Value);

        return services;
    }

    private static IServiceCollection AddAuthSettings(this IServiceCollection services)
    {
        services.AddOptions<AuthSettings>()
            .BindConfiguration(AuthSettings.SectionName)
            .ValidateOnStart();

        services.AddSingleton(sp =>
            sp.GetRequiredService<IOptions<AuthSettings>>().Value);

        return services;
    }

    private static IServiceCollection AddPendingRegistrationSettings(this IServiceCollection services)
    {
        services.AddOptions<PendingRegistrationSettings>()
            .BindConfiguration(PendingRegistrationSettings.SectionName)
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.OtpHashSecret),
                "PendingRegistration:OtpHashSecret is required.")
            .Validate(
                settings => IsValidOtpHashSecret(settings.OtpHashSecret),
                "PendingRegistration:OtpHashSecret must be valid Base64 with at least 32 bytes.")
            .Validate(
                settings => settings.RegistrationExpirationHours > 0,
                "PendingRegistration:RegistrationExpirationHours must be positive.")
            .Validate(
                settings => settings.OtpLength is >= 4 and <= 8,
                "PendingRegistration:OtpLength must be between 4 and 8.")
            .Validate(
                settings => settings.OtpExpirationMinutes > 0,
                "PendingRegistration:OtpExpirationMinutes must be positive.")
            .Validate(
                settings => settings.OtpResendCooldownSeconds >= 0,
                "PendingRegistration:OtpResendCooldownSeconds must not be negative.")
            .Validate(
                settings => settings.MaxOtpAttempts > 0,
                "PendingRegistration:MaxOtpAttempts must be positive.")
            .Validate(
                settings => settings.MaxOtpResendCount >= 0,
                "PendingRegistration:MaxOtpResendCount must not be negative.")
            .ValidateOnStart();

        services.AddSingleton(sp =>
            sp.GetRequiredService<IOptions<PendingRegistrationSettings>>().Value);

        return services;
    }

    private static IServiceCollection AddEmailSettings(this IServiceCollection services)
    {
        services.AddOptions<EmailSettings>()
            .BindConfiguration(EmailSettings.SectionName)
            .Validate(
                settings =>
                    !string.IsNullOrWhiteSpace(settings.Host) &&
                    settings.Port > 0 &&
                    !string.IsNullOrWhiteSpace(settings.Username) &&
                    !string.IsNullOrWhiteSpace(settings.Password) &&
                    !string.IsNullOrWhiteSpace(settings.FromEmail),
                "Email settings are invalid.")
            .ValidateOnStart();

        return services;
    }

    private static IServiceCollection AddVideoSettings(this IServiceCollection services)
    {
        services.AddOptions<VideoSettings>()
            .BindConfiguration(VideoSettings.SectionName)
            .Validate(
                settings => settings.MaxVideoBytes > 0,
                "Video:MaxVideoBytes must be positive.")
            .Validate(
                settings => settings.MaxThumbnailBytes > 0,
                "Video:MaxThumbnailBytes must be positive.")
            .Validate(
                settings => settings.MaxThumbnailBytes <= settings.MaxVideoBytes,
                "Video:MaxThumbnailBytes must not exceed Video:MaxVideoBytes.")
            .Validate(
                settings =>
                    settings.VideoContentTypesByExtension is { Count: > 0 } &&
                    settings.VideoContentTypesByExtension.All(
                        pair => HasValidExtensionFormat(pair.Key) &&
                                !string.IsNullOrWhiteSpace(pair.Value)),
                "Video:VideoContentTypesByExtension must map dot-prefixed extensions to content types.")
            .Validate(
                settings =>
                    settings.ThumbnailContentTypesByExtension is { Count: > 0 } &&
                    settings.ThumbnailContentTypesByExtension.All(
                        pair => HasValidExtensionFormat(pair.Key) &&
                                !string.IsNullOrWhiteSpace(pair.Value)),
                "Video:ThumbnailContentTypesByExtension must map dot-prefixed extensions to content types.")
            .Validate(
                settings => settings.UploadTicketExpiryMinutes > 0,
                "Video:UploadTicketExpiryMinutes must be positive.")
            .Validate(
                settings => settings.PendingUploadExpiryHours > 0,
                "Video:PendingUploadExpiryHours must be positive.")
            .Validate(
                settings => settings.MaxPendingUploadsPerUser > 0,
                "Video:MaxPendingUploadsPerUser must be positive.")
            .Validate(
                settings =>
                    settings.DefaultPageSize > 0 &&
                    settings.MaxPageSize >= settings.DefaultPageSize,
                "Video:MaxPageSize must be greater than or equal to Video:DefaultPageSize.")
            .Validate(
                settings => settings.RelatedVideosLimit > 0,
                "Video:RelatedVideosLimit must be positive.")
            .Validate(
                settings => settings.CleanupIntervalSeconds > 0,
                "Video:CleanupIntervalSeconds must be positive.")
            .Validate(
                settings => settings.CleanupBatchSize > 0,
                "Video:CleanupBatchSize must be positive.")
            .Validate(
                settings => settings.MaxCommentLength > 0,
                "Video:MaxCommentLength must be positive.")
            .Validate(
                settings =>
                    settings.DefaultCommentPageSize > 0 &&
                    settings.MaxCommentPageSize >= settings.DefaultCommentPageSize,
                "Video:MaxCommentPageSize must be greater than or equal to Video:DefaultCommentPageSize.")
            .ValidateOnStart();

        services.AddSingleton(sp =>
            sp.GetRequiredService<IOptions<VideoSettings>>().Value);

        return services;
    }

    private static bool HasValidExtensionFormat(string extension)
    {
        return !string.IsNullOrWhiteSpace(extension) &&
               extension.StartsWith('.') &&
               extension.Length > 1;
    }

    private static bool IsValidOtpHashSecret(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
            return false;

        try
        {
            return Convert.FromBase64String(secret).Length >= 32;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
