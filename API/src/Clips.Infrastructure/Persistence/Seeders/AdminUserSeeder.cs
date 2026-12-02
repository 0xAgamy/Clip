using Clips.Application.Settings;
using Clips.Domain.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clips.Infrastructure.Persistence.Seeders;

public static class AdminUserSeeder
{
    private const string AdminRole = "ADMIN";

    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<User>>();
        var settings = scope.ServiceProvider
            .GetRequiredService<IOptions<AdminSeedSettings>>()
            .Value;
        var logger = scope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("AdminUserSeeder");

        var email = settings.Email.Trim();
        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
        {
            var now = DateTime.UtcNow;

            user = new User
            {
                Id = Guid.NewGuid().ToString(),
                DisplayName = settings.DisplayName.Trim(),
                Email = email,
                UserName = email,
                EmailConfirmed = true,
                CreatedAt = now,
                LastSeenAt = now
            };

            var createResult = await userManager.CreateAsync(
                user,
                settings.Password);

            if (!createResult.Succeeded)
            {
                user = await userManager.FindByEmailAsync(email);

                if (user is null)
                {
                    throw new InvalidOperationException(
                        "Failed to seed the admin user: " +
                        string.Join(
                            " ",
                            createResult.Errors.Select(
                                error => error.Description)));
                }

                logger.LogInformation(
                    "Admin user {Email} was created concurrently; continuing.",
                    email);
            }
            else
            {
                logger.LogInformation(
                    "Seeded admin user {Email}.",
                    email);
            }
        }
        else
        {
            logger.LogInformation(
                "Admin user {Email} already exists; skipping creation.",
                email);
        }

        if (await userManager.IsInRoleAsync(user, AdminRole))
        {
            return;
        }

        var roleResult = await userManager.AddToRoleAsync(user, AdminRole);

        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Failed to assign the admin role: " +
                string.Join(
                    " ",
                    roleResult.Errors.Select(error => error.Description)));
        }

        logger.LogInformation(
            "Assigned the {Role} role to {Email}.",
            AdminRole,
            email);
    }
}
