using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Storage;
using Clips.Application.Logging;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clips.Infrastructure.Services.Storage;

public partial class AvatarService : IAvatarService
{
    private const string AvatarFolder = "avatars";

    private readonly IFileStorageService _storage;
    private readonly UserManager<User> _userManager;
    private readonly ImageSettings _settings;
    private readonly ILogger<AvatarService> _logger;

    public AvatarService(
        IFileStorageService storage,
        UserManager<User> userManager,
        IOptions<ImageSettings> settings,
        ILogger<AvatarService> logger)
    {
        _storage = storage;
        _userManager = userManager;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<string> UploadAvatarAsync(
        string userId,
        Stream fileStream,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User id is required.", nameof(userId));

        if (fileStream is null || !fileStream.CanRead)
            throw new ArgumentException("A readable avatar stream is required.", nameof(fileStream));

        ValidateFile(fileName, contentType, fileSize);

        var user = await _userManager.FindByIdAsync(userId)
            ?? throw new InvalidOperationException($"User '{userId}' was not found.");

        var previousKey = user.AvatarKey;
        string? newKey = null;
        var updated = false;

        try
        {
            newKey = await _storage.UploadAsync(
                fileStream,
                fileName,
                contentType,
                AvatarFolder,
                cancellationToken);

            user.AvatarKey = newKey;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    "Failed to update the user avatar: " +
                    string.Join(" ", result.Errors.Select(e => e.Description)));
            }

            updated = true;
        }
        catch
        {
            if (!updated && newKey is not null)
            {
                user.AvatarKey = previousKey;
                await TryDeleteAsync(newKey);
            }

            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousKey))
            await TryDeleteAsync(previousKey);

        return await _storage.GetPresignedUrlAsync(newKey!, cancellationToken);
    }

    public async Task DeleteAvatarAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User id is required.", nameof(userId));

        var user = await _userManager.FindByIdAsync(userId)
            ?? throw new InvalidOperationException($"User '{userId}' was not found.");

        var avatarKey = user.AvatarKey;
        if (string.IsNullOrWhiteSpace(avatarKey))
            return;

        user.AvatarKey = null;

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            user.AvatarKey = avatarKey;

            throw new InvalidOperationException(
                "Failed to remove the user avatar: " +
                string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        await TryDeleteAsync(avatarKey);
    }

    public Task DeleteAvatarByKeyAsync(
        string avatarKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(avatarKey))
            throw new ArgumentException("Avatar key is required.", nameof(avatarKey));

        return _storage.DeleteAsync(avatarKey, cancellationToken);
    }

    public Task<string> GetAvatarUrlAsync(
        string? avatarKey,
        CancellationToken cancellationToken = default)
    {
        return string.IsNullOrWhiteSpace(avatarKey)
            ? Task.FromResult(_settings.DefaultAvatarUrl)
            : _storage.GetPresignedUrlAsync(avatarKey, cancellationToken);
    }

    private void ValidateFile(string fileName, string contentType, long fileSize)
    {
        if (fileSize <= 0)
            throw new ArgumentException("The avatar file is empty.", nameof(fileSize));

        if (fileSize > _settings.MaxFileSizeInBytes)
            throw new ArgumentException(
                $"The avatar file must not exceed {_settings.MaxFileSizeInBytes / (1024 * 1024)} MB.",
                nameof(fileSize));

        var extension = Path.GetExtension(fileName);

        if (string.IsNullOrWhiteSpace(extension) ||
            !_settings.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                $"Unsupported avatar extension '{extension}'. " +
                $"Allowed: {string.Join(", ", _settings.AllowedExtensions)}.",
                nameof(fileName));
        }

        if (string.IsNullOrWhiteSpace(contentType) ||
            !_settings.AllowedContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                $"Unsupported avatar content type '{contentType}'. " +
                $"Allowed: {string.Join(", ", _settings.AllowedContentTypes)}.",
                nameof(contentType));
        }
    }

    private async Task TryDeleteAsync(string avatarKey)
    {
        try
        {
            await _storage.DeleteAsync(avatarKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogAvatarStorageCleanupFailed(_logger, ex, avatarKey);
        }
    }

    [LoggerMessage(
        EventId = LogEvents.AvatarStorageCleanupFailed,
        Level = LogLevel.Warning,
        Message = "Failed to delete avatar object {AvatarKey}.")]
    private static partial void LogAvatarStorageCleanupFailed(
        ILogger logger,
        Exception exception,
        string avatarKey);
}
