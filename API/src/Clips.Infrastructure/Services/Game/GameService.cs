using Clips.Application.DTOs.Common;
using Clips.Application.DTOs.Game;
using Clips.Application.Interfaces;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Clips.Infrastructure.Services;

public partial class GameService : IGameService
{
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 100;
    private const string CoverFolder = "games";

    private readonly ApplicationDbContext _context;
    private readonly IFileStorageService _storage;
    private readonly ILogger<GameService> _logger;
    private readonly ImageSettings _imageSettings;

    public GameService(
        ApplicationDbContext context,
        IFileStorageService storage,
        ILogger<GameService> logger,
        IOptions<ImageSettings> imageSettings)
    {
        _context = context;
        _storage = storage;
        _logger = logger;
        _imageSettings = imageSettings.Value;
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
            LogGameChangeRejected(_logger, null, "InvalidName");

            return Fail<GameDto>(error!, ApiErrorType.Validation);
        }

        if (await GameNameExistsAsync(normalizedName, null, cancellationToken))
        {
            LogGameChangeRejected(_logger, null, "DuplicateName");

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
            LogGameChangeRejected(_logger, null, "DuplicateName");

            return Fail<GameDto>(
                "A game with this name already exists.",
                ApiErrorType.Conflict);
        }

        LogGameCreated(_logger, game.Id, game.Name);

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
            LogGameChangeRejected(_logger, id, "NotFound");

            return Fail<GameDto>("Game not found.", ApiErrorType.NotFound);
        }

        if (!TryNormalizeName(model.Name, out var name, out var normalizedName, out var error))
        {
            LogGameChangeRejected(_logger, id, "InvalidName");

            return Fail<GameDto>(error!, ApiErrorType.Validation);
        }

        if (await GameNameExistsAsync(normalizedName, id, cancellationToken))
        {
            LogGameChangeRejected(_logger, id, "DuplicateName");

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
            LogGameChangeRejected(_logger, id, "DuplicateName");

            return Fail<GameDto>(
                "A game with this name already exists.",
                ApiErrorType.Conflict);
        }

        LogGameUpdated(_logger, game.Id, game.Name);

        return ApiResponseGeneric<GameDto>.Ok(
            await MapAsync(game, cancellationToken),
            "Game updated.");
    }

    public async Task<ApiResponseGeneric<GameDto>> UpdateCoverAsync(
        int id,
        Stream fileStream,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default)
    {
        var game = await _context.Set<Game>()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (game is null)
        {
            LogGameChangeRejected(_logger, id, "NotFound");

            return Fail<GameDto>("Game not found.", ApiErrorType.NotFound);
        }

        if (fileStream is null || !fileStream.CanRead)
        {
            LogGameChangeRejected(_logger, id, "InvalidCover");

            return Fail<GameDto>("A cover image is required.", ApiErrorType.Validation);
        }

        if (!TryValidateCover(fileName, contentType, fileSize, out var error))
        {
            LogGameChangeRejected(_logger, id, "InvalidCover");

            return Fail<GameDto>(error!, ApiErrorType.Validation);
        }

        var previousKey = game.CoverKey;
        string? newKey = null;

        try
        {
            newKey = await _storage.UploadAsync(
                fileStream,
                fileName,
                contentType,
                CoverFolder,
                cancellationToken);

            game.CoverKey = newKey;
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            game.CoverKey = previousKey;

            if (newKey is not null)
            {
                await TryDeleteCoverAsync(newKey, game.Id);
            }

            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousKey))
        {
            await TryDeleteCoverAsync(previousKey, game.Id);
        }

        LogGameCoverUpdated(_logger, game.Id, game.Name);

        return ApiResponseGeneric<GameDto>.Ok(
            await MapAsync(game, cancellationToken),
            "Game cover updated.");
    }

    public async Task<ApiResponseGeneric<GameDto>> DeleteCoverAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var game = await _context.Set<Game>()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (game is null)
        {
            LogGameChangeRejected(_logger, id, "NotFound");

            return Fail<GameDto>("Game not found.", ApiErrorType.NotFound);
        }

        var coverKey = game.CoverKey;

        if (string.IsNullOrWhiteSpace(coverKey))
        {
            return ApiResponseGeneric<GameDto>.Ok(
                await MapAsync(game, cancellationToken),
                "Game has no cover image.");
        }

        game.CoverKey = null;
        await _context.SaveChangesAsync(cancellationToken);

        await TryDeleteCoverAsync(coverKey, game.Id);

        LogGameCoverRemoved(_logger, game.Id, game.Name);

        return ApiResponseGeneric<GameDto>.Ok(
            await MapAsync(game, cancellationToken),
            "Game cover removed.");
    }

    public async Task<ApiResponse> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var game = await _context.Set<Game>()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (game is null)
        {
            LogGameChangeRejected(_logger, id, "NotFound");

            return ApiResponse.Fail("Game not found.", ApiErrorType.NotFound);
        }

        var hasVideos = await _context.Set<Video>()
            .AnyAsync(video => video.GameId == id, cancellationToken);

        if (hasVideos)
        {
            LogGameChangeRejected(_logger, id, "HasVideos");

            return ApiResponse.Fail(
                "Game cannot be deleted while videos are assigned to it.",
                ApiErrorType.Conflict);
        }

        var coverKey = game.CoverKey;

        _context.Set<Game>().Remove(game);
        await _context.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(coverKey))
        {
            await TryDeleteCoverAsync(coverKey, game.Id);
        }

        LogGameDeleted(_logger, game.Id, game.Name);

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

    private bool TryValidateCover(
        string fileName,
        string contentType,
        long fileSize,
        out string? error)
    {
        if (fileSize <= 0)
        {
            error = "The cover image is empty.";
            return false;
        }

        if (fileSize > _imageSettings.MaxFileSizeInBytes)
        {
            error =
                $"The cover image must not exceed " +
                $"{_imageSettings.MaxFileSizeInBytes / (1024 * 1024)} MB.";
            return false;
        }

        var extension = Path.GetExtension(fileName);

        if (string.IsNullOrWhiteSpace(extension) ||
            !_imageSettings.AllowedExtensions.Contains(
                extension,
                StringComparer.OrdinalIgnoreCase))
        {
            error =
                $"Unsupported cover extension '{extension}'. " +
                $"Allowed: {string.Join(", ", _imageSettings.AllowedExtensions)}.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(contentType) ||
            !_imageSettings.AllowedContentTypes.Contains(
                contentType,
                StringComparer.OrdinalIgnoreCase))
        {
            error =
                $"Unsupported cover content type '{contentType}'. " +
                $"Allowed: {string.Join(", ", _imageSettings.AllowedContentTypes)}.";
            return false;
        }

        error = null;
        return true;
    }

    private async Task TryDeleteCoverAsync(string coverKey, int? gameId)
    {
        try
        {
            await _storage.DeleteAsync(coverKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogGameCoverCleanupFailed(_logger, ex, coverKey, gameId);
        }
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

    [LoggerMessage(
        EventId = LogEvents.GameCreated,
        Level = LogLevel.Information,
        Message = "Created game {GameId} with name {GameName}.")]
    private static partial void LogGameCreated(
        ILogger logger,
        int gameId,
        string gameName);

    [LoggerMessage(
        EventId = LogEvents.GameUpdated,
        Level = LogLevel.Information,
        Message = "Updated game {GameId} with name {GameName}.")]
    private static partial void LogGameUpdated(
        ILogger logger,
        int gameId,
        string gameName);

    [LoggerMessage(
        EventId = LogEvents.GameCoverUpdated,
        Level = LogLevel.Information,
        Message = "Updated cover for game {GameId} with name {GameName}.")]
    private static partial void LogGameCoverUpdated(
        ILogger logger,
        int gameId,
        string gameName);

    [LoggerMessage(
        EventId = LogEvents.GameCoverRemoved,
        Level = LogLevel.Information,
        Message = "Removed cover for game {GameId} with name {GameName}.")]
    private static partial void LogGameCoverRemoved(
        ILogger logger,
        int gameId,
        string gameName);

    [LoggerMessage(
        EventId = LogEvents.GameDeleted,
        Level = LogLevel.Information,
        Message = "Deleted game {GameId} with name {GameName}.")]
    private static partial void LogGameDeleted(
        ILogger logger,
        int gameId,
        string gameName);

    [LoggerMessage(
        EventId = LogEvents.GameCoverCleanupFailed,
        Level = LogLevel.Warning,
        Message = "Failed to delete cover object {CoverKey} for game {GameId}.")]
    private static partial void LogGameCoverCleanupFailed(
        ILogger logger,
        Exception exception,
        string coverKey,
        int? gameId);

    [LoggerMessage(
        EventId = LogEvents.GameChangeRejected,
        Level = LogLevel.Warning,
        Message = "Rejected game change for {GameId} with reason {Reason}.")]
    private static partial void LogGameChangeRejected(
        ILogger logger,
        int? gameId,
        string reason);
}
