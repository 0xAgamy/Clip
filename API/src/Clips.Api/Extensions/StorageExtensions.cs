using Amazon.S3;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Storage;
using Clips.Application.Settings;
using Clips.Infrastructure.Options;
using Clips.Infrastructure.Services.Storage;
using Microsoft.Extensions.Options;

namespace Clips.Api.Extensions;

public static class StorageExtensions
{
    public static IServiceCollection AddStorage(this IServiceCollection services)
    {
        services.AddOptions<S3Options>()
            .BindConfiguration(S3Options.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ImageSettings>()
            .BindConfiguration(ImageSettings.SectionName)
            .Validate(
                settings => settings.MaxFileSizeInBytes > 0,
                "ImageSettings:MaxFileSizeInBytes must be positive.")
            .Validate(
                settings => settings.AllowedExtensions.Length > 0,
                "ImageSettings:AllowedExtensions must not be empty.")
            .Validate(
                settings => settings.AllowedContentTypes.Length > 0,
                "ImageSettings:AllowedContentTypes must not be empty.")
            .Validate(
                settings => !string.IsNullOrWhiteSpace(settings.DefaultAvatarUrl),
                "ImageSettings:DefaultAvatarUrl is required.")
            .ValidateOnStart();

        services.AddSingleton<IAmazonS3>(sp =>
        {
            var s3 = sp.GetRequiredService<IOptions<S3Options>>().Value;

            return new AmazonS3Client(
                s3.AccessKey,
                s3.SecretKey,
                new AmazonS3Config
                {
                    ServiceURL = s3.ServiceUrl,
                    ForcePathStyle = s3.ForcePathStyle,
                    AuthenticationRegion = s3.Region ?? "us-east-1",
                    UseHttp = s3.UseHttp
                });
        });

        services.AddScoped<IFileStorageService, S3StorageService>();
        services.AddScoped<IAvatarService, AvatarService>();

        return services;
    }
}
