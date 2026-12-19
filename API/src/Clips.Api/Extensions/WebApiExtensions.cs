using Clips.Api.Logging;
using Clips.Api.Middleware;
using Clips.Application.models;
using Clips.Domain.seeder;
using Clips.Infrastructure.Hubs;
using Clips.Infrastructure.Persistence.Seeders;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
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
