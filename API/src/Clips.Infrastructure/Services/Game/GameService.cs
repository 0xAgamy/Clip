using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Game;
using Clips.Application.Interfaces;
using Clips.Application.models;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Clips.Infrastructure.Services;

public class GameService : IGameService
{
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 100;

    private readonly ApplicationDbContext _context;
    private readonly IFileStorageService _storage;
    private readonly ILogger<GameService> _logger;

    public GameService(
        ApplicationDbContext context,
        IFileStorageService storage,
        ILogger<GameService> logger)
    {
        _context = context;
        _storage = storage;
        _logger = logger;
    }

    public async Task<ApiResponseGeneric<PagedResult<GameDto>>> GetGamesAsync(
        GameQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0
            ? DefaultPageSize
            : Math.Min(query.PageSize, MaxPageSize);

        var games = _context.Set<Game>().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{EscapeLikePattern(query.Search.Trim())}%";
            games = games.Where(game =>
                EF.Functions.ILike(game.Name, pattern, "\\"));
        }

        var totalCount = await games.CountAsync(cancellationToken);

        var pageItems = await games
            .OrderBy(game => game.Name)
            .ThenBy(game => game.Id)
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = new List<GameDto>(pageItems.Count);

        foreach (var game in pageItems)
        {
            items.Add(await MapAsync(game, cancellationToken));
        }

        return ApiResponseGeneric<PagedResult<GameDto>>.Ok(
            new PagedResult<GameDto>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            },
            "Games retrieved.");
    }

    public async Task<ApiResponseGeneric<GameDto>> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var game = await _context.Set<Game>()
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (game is null)
        {
            return Fail<GameDto>("Game not found.", ApiErrorType.NotFound);
        }

        return ApiResponseGeneric<GameDto>.Ok(
            await MapAsync(game, cancellationToken),
            "Game retrieved.");
    }

    public async Task<ApiResponseGeneric<GameDto>> CreateAsync(
        CreateGameDto model,
        CancellationToken cancellationToken = default)
    {
        if (!TryNormalizeName(model.Name, out var name, out var normalizedName, out var error))
        {
            return Fail<GameDto>(error!, ApiErrorType.Validation);
        }

        if (await GameNameExistsAsync(normalizedName, null, cancellationToken))
        {
            return Fail<GameDto>(
                "A game with this name already exists.",
                ApiErrorType.Conflict);
        }

        var game = new Game
        {
            Name = name,
            NormalizedName = normalizedName
        };

        _context.Set<Game>().Add(game);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return Fail<GameDto>(
                "A game with this name already exists.",
                ApiErrorType.Conflict);
        }

        _logger.LogInformation(
            "Created game {GameId} with name {GameName}.",
            game.Id,
            game.Name);

        return ApiResponseGeneric<GameDto>.Ok(
            await MapAsync(game, cancellationToken),
            "Game created.");
    }

    public async Task<ApiResponseGeneric<GameDto>> UpdateAsync(
        int id,
        UpdateGameDto model,
        CancellationToken cancellationToken = default)
    {
        var game = await _context.Set<Game>()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (game is null)
        {
            return Fail<GameDto>("Game not found.", ApiErrorType.NotFound);
        }

        if (!TryNormalizeName(model.Name, out var name, out var normalizedName, out var error))
        {
            return Fail<GameDto>(error!, ApiErrorType.Validation);
        }

        if (await GameNameExistsAsync(normalizedName, id, cancellationToken))
        {
            return Fail<GameDto>(
                "A game with this name already exists.",
                ApiErrorType.Conflict);
        }

        game.Name = name;
        game.NormalizedName = normalizedName;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return Fail<GameDto>(
                "A game with this name already exists.",
                ApiErrorType.Conflict);
        }

        _logger.LogInformation(
            "Updated game {GameId} with name {GameName}.",
            game.Id,
            game.Name);

        return ApiResponseGeneric<GameDto>.Ok(
            await MapAsync(game, cancellationToken),
            "Game updated.");
    }

    public async Task<ApiResponse> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var game = await _context.Set<Game>()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (game is null)
        {
            return ApiResponse.Fail("Game not found.", ApiErrorType.NotFound);
        }

        var hasVideos = await _context.Set<Video>()
            .AnyAsync(video => video.GameId == id, cancellationToken);

        if (hasVideos)
        {
            return ApiResponse.Fail(
                "Game cannot be deleted while videos are assigned to it.",
                ApiErrorType.Conflict);
        }

        _context.Set<Game>().Remove(game);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Deleted game {GameId} with name {GameName}.",
            game.Id,
            game.Name);

        return ApiResponse.Ok("Game deleted.");
    }

    private Task<bool> GameNameExistsAsync(
        string normalizedName,
        int? excludedGameId,
        CancellationToken cancellationToken)
    {
        return _context.Set<Game>()
            .AnyAsync(
                game => game.NormalizedName == normalizedName &&
                        (excludedGameId == null || game.Id != excludedGameId),
                cancellationToken);
    }

    private async Task<GameDto> MapAsync(
        Game game,
        CancellationToken cancellationToken)
    {
        return new GameDto
        {
            Id = game.Id,
            Name = game.Name,
            CoverUrl = string.IsNullOrWhiteSpace(game.CoverKey)
                ? null
                : await _storage.GetPresignedUrlAsync(
                    game.CoverKey,
                    cancellationToken)
        };
    }

    private static bool TryNormalizeName(
        string? value,
        out string name,
        out string normalizedName,
        out string? error)
    {
        name = value?.Trim() ?? string.Empty;
        normalizedName = string.Empty;

        if (name.Length == 0)
        {
            error = "Game name is required.";
            return false;
        }

        if (name.Length > 150)
        {
            error = "Game name must be 150 characters or fewer.";
            return false;
        }

        normalizedName = Game.NormalizeName(name);
        error = null;
        return true;
    }

    private static string EscapeLikePattern(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
    }

    private static ApiResponseGeneric<T> Fail<T>(
        string message,
        ApiErrorType errorType)
    {
        return ApiResponseGeneric<T>.Fail(message, errorType);
    }
}
