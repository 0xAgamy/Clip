using Clips.Domain.seeder;

namespace Clips.Api.Extensions;

public static class WebApiExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services)
    {
        services.AddControllers();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        services.AddOpenApi();
        services.AddCors();

        return services;
    }

    public static async Task SeedRolesAsync(this WebApplication app)
    {
        await RoleSeeder.SeedRolesAsync(app.Services);
    }

    public static WebApplication UseApiPipeline(this WebApplication app)
    {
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
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithOrigins(origins));

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();

        return app;
    }
}
