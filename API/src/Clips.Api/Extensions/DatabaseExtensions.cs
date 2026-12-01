using Clips.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clips.Api.Extensions;

public static class DatabaseExtensions
{
    public static IServiceCollection AddDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' is not configured.");

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                sql => sql.MigrationsAssembly("Clips.Infrastructure")));

        return services;
    }
}
