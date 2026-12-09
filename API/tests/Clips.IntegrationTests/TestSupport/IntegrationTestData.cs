using System.Security.Cryptography;
using System.Text;
using Clips.Domain.Enums;
using Clips.Domain.Models;

namespace Clips.IntegrationTests.TestSupport;

public static class IntegrationTestData
{
    public const string UserId = "integration-user";

    private static readonly DateTime DefaultCreatedAtUtc =
        new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static User User(
        string id = UserId,
        string email = "integration@example.com",
        string displayName = "Integration User")
    {
        return new User
        {
            Id = id,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            DisplayName = displayName,
            SecurityStamp = $"{id}-security-stamp",
            ConcurrencyStamp = $"{id}-concurrency-stamp"
        };
    }

    public static Game Game(
        string name,
        int? id = null,
        string? coverKey = null)
    {
        return new Game
        {
            Id = id ?? 0,
            Name = name,
            NormalizedName = Clips.Domain.Models.Game.NormalizeName(name),
            CoverKey = coverKey
        };
    }

    public static Video Video(
        string title = "Test Video",
        string userId = UserId,
        Guid? publicId = null,
        string? storageKey = null,
        string? thumbnailKey = null,
        int? gameId = null,
        VideoStatus status = VideoStatus.Ready,
        VideoVisibility visibility = VideoVisibility.Public,
        DateTime? createdAt = null,
        DateTime? deletedAt = null,
        IEnumerable<string>? tags = null)
    {
        var created = createdAt ?? DefaultCreatedAtUtc;

        var video = new Video
        {
            PublicId = publicId ?? Guid.NewGuid(),
            UserId = userId,
            Title = title,
            StorageKey = storageKey ?? $"videos/{Guid.NewGuid():N}.mp4",
            ThumbnailKey = thumbnailKey ?? $"thumbnails/{Guid.NewGuid():N}.jpg",
            GameId = gameId,
            Status = status,
            Visibility = visibility,
            CreatedAt = created,
            UpdatedAt = created,
            DeletedAt = deletedAt
        };

        if (tags is not null)
        {
            foreach (var tag in tags)
            {
                video.VideoTags.Add(new VideoTag
                {
                    Tag = new Tag { Name = tag }
                });
            }
        }

        return video;
    }

    public static RefreshToken RefreshToken(
        string tokenHash,
        string userId = UserId,
        string deviceId = "device-1",
        DateTime? expiresAtUtc = null,
        DateTime? revokedAtUtc = null,
        string? replacedByTokenHash = null)
    {
        var now = DateTime.UtcNow;

        return new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            DeviceId = deviceId,
            TokenHash = tokenHash,
            CreatedAtUtc = now,
            LastUsedAtUtc = now,
            ExpiresAtUtc = expiresAtUtc ?? now.AddDays(7),
            RevokedAtUtc = revokedAtUtc,
            ReplacedByTokenHash = replacedByTokenHash
        };
    }

    public static string HashToken(string token)
    {
        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
