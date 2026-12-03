using Clips.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Clips.Infrastructure.Persistence.Seeders;

public static class GameSeeder
{
    private static readonly string[] DefaultGames =
    [
        "Valorant",
        "Counter-Strike 2",
        "League of Legends",
        "Fortnite"
    ];

    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();

        var context = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();
        var logger = scope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("GameSeeder");

        var normalizedNames = DefaultGames
            .Select(Game.NormalizeName)
            .ToArray();

        var existingNames = await context.Set<Game>()
            .AsNoTracking()
            .Where(game => normalizedNames.Contains(game.NormalizedName))
            .Select(game => game.NormalizedName)
            .ToListAsync();

        var existing = existingNames.ToHashSet(StringComparer.Ordinal);

        var gamesToAdd = DefaultGames
            .Where(game => !existing.Contains(Game.NormalizeName(game)))
            .Select(game => new Game
            {
                Name = game,
                NormalizedName = Game.NormalizeName(game)
            })
            .ToList();

        if (gamesToAdd.Count == 0)
        {
            logger.LogInformation("Default games are already seeded.");
            return;
        }

        context.Set<Game>().AddRange(gamesToAdd);
        await context.SaveChangesAsync();

        logger.LogInformation(
            "Seeded {Count} games: {Games}.",
            gamesToAdd.Count,
            string.Join(", ", gamesToAdd.Select(game => game.Name)));
    }
}
