using Amazon.S3;
using Amazon.S3.Model;
using Clips.Api.Logging;
using Clips.Api.Middleware;
using Clips.Application.models;
using Clips.Domain.seeder;
using Clips.Infrastructure.Hubs;
using Clips.Infrastructure.Options;
using Clips.Infrastructure.Persistence.Seeders;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using Serilog;

namespace Clips.Api.Extensions;

public static class WebApiExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services)
    {
        services.AddControllers();
        services.AddSignalR();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        services.AddOpenApi();
        services.AddCors();

        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(entry => entry.Value?.Errors.Count > 0)
                    .ToDictionary(
                        entry => entry.Key,
                        entry => entry.Value!.Errors
                            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                                ? "Invalid value."
                                : error.ErrorMessage)
                            .ToArray());

                return new BadRequestObjectResult(
                    ApiResponse.Fail(
                        "Validation failed.",
                        ApiErrorType.Validation,
                        errors));
            };
        });

        return services;
    }

    public static async Task SeedRolesAsync(this WebApplication app)
    {
        await RoleSeeder.SeedRolesAsync(app.Services);
    }

    public static async Task SeedAdminAsync(this WebApplication app)
    {
        await AdminUserSeeder.SeedAsync(app.Services);
    }

    public static async Task SeedGamesAsync(this WebApplication app)
    {
        await GameSeeder.SeedAsync(app.Services);
    }

    /// <summary>
    /// Ensures the media bucket allows cross-origin GETs from the configured
    /// frontend origins. Browser canvas capture (edit-page thumbnails) reads
    /// presigned video frames, which requires an untainted canvas — impossible
    /// unless the bucket answers CORS preflights for the app origin.
    /// Non-fatal: a failure is logged and the app still starts.
    /// </summary>
    public static async Task EnsureBucketCorsAsync(this WebApplication app)
    {
        var bucketName = app.Services
            .GetRequiredService<IOptions<S3Options>>()
            .Value
            .BucketName;

        try
        {
            var s3 = app.Services.GetRequiredService<IAmazonS3>();
            var origins = app.Configuration
                .GetSection("Cors:AllowedOrigins")
                .Get<string[]>()
                ?? [];

            if (origins.Length == 0)
            {
                origins = ["http://localhost:4200", "https://localhost:4200"];
            }

            await s3.PutCORSConfigurationAsync(new PutCORSConfigurationRequest
            {
                BucketName = bucketName,
                Configuration = new CORSConfiguration
                {
                    Rules =
                    [
                        new CORSRule
                        {
                            AllowedOrigins = origins.ToList(),
                            AllowedMethods = ["GET", "HEAD"],
                            AllowedHeaders = ["*"],
                            ExposeHeaders =
                            [
                                "Content-Length",
                                "Content-Range",
                                "Accept-Ranges",
                                "ETag",
                                "Last-Modified"
                            ],
                            MaxAgeSeconds = 3000
                        }
                    ]
                }
            });
        }
        catch (Exception ex)
        {
            Log.Warning(
                ex,
                "Failed to configure CORS on bucket {BucketName}.",
                bucketName);
        }
    }

    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(RequestLoggingConfiguration.Configure);
        app.UseMiddleware<GlobalExceptionMiddleware>();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();

        var origins = app.Configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? [];

        app.UseCors(policy => policy
            .AllowCredentials()
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders(CorrelationIdMiddleware.HeaderName)
            .WithOrigins(origins));

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapHub<NotificationsHub>(
            "/hubs/notifications",
            options => options.Transports =
                HttpTransportType.WebSockets | HttpTransportType.ServerSentEvents);

        return app;
    }
}
