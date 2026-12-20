using Clips.Domain.Enums;
using Clips.Domain.Models;
using Microsoft.AspNetCore.Identity;

namespace Clips.UnitTests.TestSupport;

public static class TestData
{
    private static readonly DateTime DefaultCreatedAtUtc =
        new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static User User(
        string id = "user-1",
        string email = "user@example.com",
        string displayName = "Test User",
        bool emailConfirmed = true,
        string? password = null)
    {
        var user = new User
        {
            Id = id,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = emailConfirmed,
            DisplayName = displayName,
            SecurityStamp = $"{id}-security-stamp",
            ConcurrencyStamp = $"{id}-concurrency-stamp"
        };

        if (!string.IsNullOrEmpty(password))
        {
            user.WithPassword(password);
        }

        return user;
    }

    public static User WithPassword(this User user, string password)
    {
        ArgumentNullException.ThrowIfNull(user);
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        return user;
    }

    public static Game Game(
        int id = 1,
        string name = "Test Game",
        string? coverKey = null)
    {
        return new Game
        {
            Id = id,
            Name = name,
            NormalizedName = Clips.Domain.Models.Game.NormalizeName(name),
            CoverKey = coverKey
        };
    }

    public static Video Video(
        int id = 1,
        string userId = "user-1",
        string title = "Test Video",
        string storageKey = "videos/test.mp4",
        string thumbnailKey = "thumbnails/test.jpg",
        VideoStatus status = VideoStatus.Ready,
        VideoVisibility visibility = VideoVisibility.Public,
        int? gameId = null,
        Guid? publicId = null,
        DateTime? createdAt = null,
        DateTime? updatedAt = null,
        DateTime? deletedAt = null,
        string? description = null,
        string? previewKey = null,
        long sizeBytes = 0,
        int likeCount = 0,
        int commentCount = 0)
    {
        var created = createdAt ?? DefaultCreatedAtUtc;

        return new Video
        {
            Id = id,
            PublicId = publicId ?? DefaultPublicId(id),
            UserId = userId,
            Title = title,
            Description = description,
            StorageKey = storageKey,
            ThumbnailKey = thumbnailKey,
            PreviewKey = previewKey,
            Status = status,
            Visibility = visibility,
            GameId = gameId,
            SizeBytes = sizeBytes,
            CreatedAt = created,
            UpdatedAt = updatedAt ?? created,
            DeletedAt = deletedAt,
            LikeCount = likeCount,
            CommentCount = commentCount
        };
    }

    public static Like Like(
        string userId = "user-1",
        int videoId = 1,
        DateTime? createdAt = null)
    {
        return new Like
        {
            VideoId = videoId,
            UserId = userId,
            CreatedAt = createdAt ?? DefaultCreatedAtUtc
        };
    }

    public static Follow Follow(
        string followerId = "user-1",
        string followingId = "user-2",
        DateTime? createdAt = null)
    {
        return new Follow
        {
            FollowerId = followerId,
            FollowingId = followingId,
            CreatedAt = createdAt ?? DefaultCreatedAtUtc
        };
    }

    public static Notification Notification(
        string userId = "user-1",
        string? actorUserId = "user-2",
        int? videoId = null,
        string type = "NewVideo",
        string? message = "Someone uploaded a new video",
        bool isRead = false,
        DateTime? createdAt = null)
    {
        return new Notification
        {
            UserId = userId,
            Type = type,
            Message = message,
            ActorUserId = actorUserId,
            VideoId = videoId,
            IsRead = isRead,
            CreatedAt = createdAt ?? DefaultCreatedAtUtc
        };
    }

    public static Comment Comment(
        int id = 1,
        string userId = "user-1",
        int videoId = 1,
        string content = "Test comment",
        DateTime? createdAt = null,
        DateTime? updatedAt = null)
    {
        return new Comment
        {
            Id = id,
            VideoId = videoId,
            UserId = userId,
            Content = content,
            CreatedAt = createdAt ?? DefaultCreatedAtUtc,
            UpdatedAt = updatedAt
        };
    }

    public static RefreshToken RefreshToken(
        Guid? id = null,
        string userId = "user-1",
        string tokenHash = "token-hash",
        string deviceId = "device-1",
        DateTime? createdAtUtc = null,
        DateTime? expiresAtUtc = null,
        DateTime? revokedAtUtc = null,
        string? replacedByTokenHash = null)
    {
        var now = DateTime.UtcNow;
        var created = createdAtUtc ?? now;

        return new RefreshToken
        {
            Id = id ?? Guid.Parse("22222222-2222-2222-2222-222222222222"),
            UserId = userId,
            TokenHash = tokenHash,
            DeviceId = deviceId,
            CreatedAtUtc = created,
            ExpiresAtUtc = expiresAtUtc ?? now.AddDays(7),
            LastUsedAtUtc = created,
            RevokedAtUtc = revokedAtUtc,
            ReplacedByTokenHash = replacedByTokenHash
        };
    }

    public static PendingRegisteration PendingRegistration(
        Guid? id = null,
        string fullName = "Pending User",
        string email = "pending@example.com",
        string? normalizedEmail = null,
        string passwordHash = "password-hash",
        string otpHash = "otp-hash",
        DateTime? createdAtUtc = null,
        DateTime? expiresAtUtc = null,
        DateTime? otpExpiresAtUtc = null,
        int otpAttempts = 0,
        int resendCount = 0,
        DateTime? lastOtpSentAtUtc = null)
    {
        var now = DateTime.UtcNow;
        var created = createdAtUtc ?? now;

        return new PendingRegisteration
        {
            Id = id ?? Guid.Parse("33333333-3333-3333-3333-333333333333"),
            FullName = fullName,
            Email = email,
            NormalizedEmail = normalizedEmail ?? email.ToUpperInvariant(),
            PasswordHash = passwordHash,
            OtpHash = otpHash,
            OtpExpiresAtUtc = otpExpiresAtUtc ?? now.AddMinutes(10),
            CreatedAtUtc = created,
            ExpiresAtUtc = expiresAtUtc ?? now.AddHours(1),
            LastOtpSentAtUtc = lastOtpSentAtUtc ?? created,
            OtpAttempts = otpAttempts,
            ResendCount = resendCount
        };
    }

    public static PasswordReset PasswordReset(
        Guid? id = null,
        string userId = "user-1",
        string email = "user@example.com",
        string? normalizedEmail = null,
        string codeHash = "code-hash",
        DateTime? createdAtUtc = null,
        DateTime? expiresAtUtc = null,
        DateTime? lastCodeSentAtUtc = null,
        int attempts = 0,
        DateTime? usedAtUtc = null)
    {
        var now = DateTime.UtcNow;
        var created = createdAtUtc ?? now;

        return new PasswordReset
        {
            Id = id ?? Guid.Parse("44444444-4444-4444-4444-444444444444"),
            UserId = userId,
            Email = email,
            NormalizedEmail = normalizedEmail ?? email.ToUpperInvariant(),
            CodeHash = codeHash,
            CreatedAtUtc = created,
            ExpiresAtUtc = expiresAtUtc ?? now.AddMinutes(10),
            LastCodeSentAtUtc = lastCodeSentAtUtc ?? created,
            Attempts = attempts,
            UsedAtUtc = usedAtUtc
        };
    }

    public static Tag Tag(int id = 1, string name = "test")
    {
        return new Tag
        {
            Id = id,
            Name = name
        };
    }

    public static VideoTag VideoTag(int videoId = 1, int tagId = 1)
    {
        return new VideoTag
        {
            VideoId = videoId,
            TagId = tagId
        };
    }

    private static Guid DefaultPublicId(int id)
    {
        return Guid.Parse($"00000000-0000-0000-0000-{id:x12}");
    }
}
