using System.Reflection;
using Clips.Application.Logging;
using FluentAssertions;

namespace Clips.UnitTests.Application.Logging;

public class LogEventsTests
{
    private static readonly (int Min, int Max)[] DocumentedRanges =
    [
        (1000, 1099),
        (2000, 2099),
        (2100, 2199),
        (3000, 3099),
        (3100, 3199),
        (4000, 4099),
        (5000, 5099),
        (6000, 6099),
        (7000, 7099),
        (8000, 8099)
    ];

    [Fact]
    public void EventIds_AreUnique()
    {
        GetEventIds().Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EventIds_AreInsideDocumentedRanges()
    {
        GetEventIds().Should().NotBeEmpty().And.OnlyContain(
            id => DocumentedRanges.Any(
                range => id >= range.Min && id <= range.Max));
    }

    [Fact]
    public void EventIds_AreGroupedByArea()
    {
        var grouped = ApiPipelineEventIds()
            .Concat(AuthenticationEventIds())
            .Concat(RegistrationAndResetEventIds())
            .Concat(VideoEventIds())
            .Concat(StorageEventIds())
            .Concat(GameEventIds())
            .Concat(EngagementEventIds())
            .Concat(AccountSettingsEventIds())
            .Concat(FollowEventIds())
            .Concat(NotificationEventIds())
            .ToArray();

        grouped.Should().BeEquivalentTo(GetEventIds());
    }

    [Fact]
    public void ApiPipelineEventIds_AreInsideApiPipelineRange()
    {
        ApiPipelineEventIds().Should().OnlyContain(id => id >= 1000 && id <= 1099);
    }

    [Fact]
    public void AuthenticationEventIds_AreInsideAuthenticationRange()
    {
        AuthenticationEventIds().Should().OnlyContain(id => id >= 2000 && id <= 2099);
    }

    [Fact]
    public void RegistrationAndResetEventIds_AreInsideRegistrationRange()
    {
        RegistrationAndResetEventIds()
            .Should()
            .OnlyContain(id => id >= 2100 && id <= 2199);
    }

    [Fact]
    public void VideoEventIds_AreInsideVideoRange()
    {
        VideoEventIds().Should().OnlyContain(id => id >= 3000 && id <= 3099);
    }

    [Fact]
    public void StorageEventIds_AreInsideStorageRange()
    {
        StorageEventIds().Should().OnlyContain(id => id >= 3100 && id <= 3199);
    }

    [Fact]
    public void GameEventIds_AreInsideGameRange()
    {
        GameEventIds().Should().OnlyContain(id => id >= 4000 && id <= 4099);
    }

    [Fact]
    public void EngagementEventIds_AreInsideEngagementRange()
    {
        EngagementEventIds().Should().OnlyContain(id => id >= 5000 && id <= 5099);
    }

    private static int[] ApiPipelineEventIds()
    {
        return
        [
            LogEvents.UnhandledException,
            LogEvents.RequestCancelled
        ];
    }

    private static int[] AuthenticationEventIds()
    {
        return
        [
            LogEvents.LoginSucceeded,
            LogEvents.LoginFailed,
            LogEvents.RefreshTokenRotated,
            LogEvents.RefreshTokenReuseDetected,
            LogEvents.LoginLockedOut,
            LogEvents.LoginUnverifiedEmail,
            LogEvents.LoginDeviceLimitReached,
            LogEvents.RefreshTokenCreated,
            LogEvents.RefreshTokenRejected,
            LogEvents.RefreshTokenRevoked,
            LogEvents.RefreshTokensRevoked,
            LogEvents.RefreshTokenDeviceLimitReached,
            LogEvents.RefreshSucceeded,
            LogEvents.RefreshRejected,
            LogEvents.RefreshRejectedUserMissing,
            LogEvents.RefreshRejectedUnverified,
            LogEvents.RefreshRejectedLockedOut,
            LogEvents.AccountDeleted,
            LogEvents.AccountDeleteRejected,
            LogEvents.AvatarCleanupFailed,
            LogEvents.LogoutSucceeded,
            LogEvents.LogoutRejected,
            LogEvents.SessionsRevoked,
            LogEvents.JwtTokenGenerated,
            LogEvents.JwtUserNotFound,
            LogEvents.RefreshTokenRevokedByToken,
            LogEvents.LoginRejected,
            LogEvents.AccountDeleteFailed,
            LogEvents.SessionsRevokeRejected
        ];
    }

    private static int[] RegistrationAndResetEventIds()
    {
        return
        [
            LogEvents.RegistrationStarted,
            LogEvents.OtpSent,
            LogEvents.OtpVerified,
            LogEvents.PasswordResetRequested,
            LogEvents.PasswordResetSucceeded,
            LogEvents.RegistrationRejected,
            LogEvents.RegistrationEmailFailed,
            LogEvents.OtpResendRejected,
            LogEvents.OtpRejected,
            LogEvents.PasswordResetRejected,
            LogEvents.PasswordResetEmailFailed,
            LogEvents.EmailSent,
            LogEvents.EmailSendFailed,
            LogEvents.EmailSendAttempt,
            LogEvents.PasswordResetCooldown
        ];
    }

    private static int[] VideoEventIds()
    {
        return
        [
            LogEvents.UploadTicketCreated,
            LogEvents.UploadCompleted,
            LogEvents.VideoUpdated,
            LogEvents.VideoSoftDeleted,
            LogEvents.UploadTicketCreationFailed,
            LogEvents.VideoStorageKeysInvalid,
            LogEvents.VideoContentTypeMismatch,
            LogEvents.VideoValidationRejected,
            LogEvents.VideoOperationRejected,
            LogEvents.VideoUploadFilesMissing,
            LogEvents.VideoUploadSizeInvalid,
            LogEvents.VideoStorageCleanupFailed,
            LogEvents.VideoThumbnailUpdated
        ];
    }

    private static int[] StorageEventIds()
    {
        return
        [
            LogEvents.PresignedPostCreated,
            LogEvents.ObjectStored,
            LogEvents.ObjectDeleteFailed,
            LogEvents.AvatarStorageCleanupFailed
        ];
    }

    private static int[] GameEventIds()
    {
        return
        [
            LogEvents.GameCreated,
            LogEvents.GameUpdated,
            LogEvents.GameCoverUpdated,
            LogEvents.GameDeleted,
            LogEvents.GameCoverRemoved,
            LogEvents.GameCoverCleanupFailed,
            LogEvents.GameChangeRejected
        ];
    }

    private static int[] EngagementEventIds()
    {
        return
        [
            LogEvents.VideoLiked,
            LogEvents.VideoUnliked,
            LogEvents.CommentCreated,
            LogEvents.CommentUpdated,
            LogEvents.CommentDeleted,
            LogEvents.EngagementRejected
        ];
    }

    [Fact]
    public void AccountSettingsEventIds_AreInsideAccountSettingsRange()
    {
        AccountSettingsEventIds().Should().OnlyContain(id => id >= 6000 && id <= 6099);
    }

    private static int[] AccountSettingsEventIds()
    {
        return
        [
            LogEvents.ProfileUpdated,
            LogEvents.AvatarUpdated,
            LogEvents.AvatarRemoved,
            LogEvents.PasswordChanged,
            LogEvents.SessionRevoked,
            LogEvents.AccountSettingsRejected
        ];
    }

    [Fact]
    public void FollowEventIds_AreInsideFollowRange()
    {
        FollowEventIds().Should().OnlyContain(id => id >= 7000 && id <= 7099);
    }

    private static int[] FollowEventIds()
    {
        return
        [
            LogEvents.UserFollowed,
            LogEvents.UserUnfollowed,
            LogEvents.FollowRejected
        ];
    }

    [Fact]
    public void NotificationEventIds_AreInsideNotificationRange()
    {
        NotificationEventIds().Should().OnlyContain(id => id >= 8000 && id <= 8099);
    }

    private static int[] NotificationEventIds()
    {
        return
        [
            LogEvents.NotificationCreated,
            LogEvents.NotificationPushFailed,
            LogEvents.NotificationRead
        ];
    }

    private static int[] GetEventIds()
    {
        return typeof(LogEvents)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field =>
                field.IsLiteral &&
                !field.IsInitOnly &&
                field.FieldType == typeof(int))
            .Select(field => (int)field.GetRawConstantValue()!)
            .ToArray();
    }
}
