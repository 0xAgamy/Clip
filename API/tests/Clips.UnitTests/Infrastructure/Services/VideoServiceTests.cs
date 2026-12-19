using Clips.Application.DTOs.Storage;
using Clips.Application.DTOs.Video;
using Clips.Application.Interfaces;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Enums;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.UnitTests.Infrastructure.Services;

public class VideoServiceTests
{
    private const string UserId = "user-1";
    private const string OtherUserId = "user-2";
    private const string PresignedUrlPrefix = "https://storage.test/";
    private const string UploadUrl = "https://upload.test/bucket";
    private const string UploadSignature = "secret-signature";
    private const string VideoTitle = "Secret Video Title";
    private const string VideoDescription = "Secret Video Description";
    private static readonly Guid VideoPublicId =
        Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task GetFeedAsync_ReturnsOnlyPublicReadyNonDeletedVideos()
    {
        await using var harness = await TestHarness.CreateAsync();
        var publicVideo = TestData.Video(
            id: 1,
            storageKey: "videos/1/original.mp4",
            thumbnailKey: "videos/1/thumbnail.jpg");
        harness.Context.AddRange(
            publicVideo,
            TestData.Video(
                id: 2,
                storageKey: "videos/2/original.mp4",
                thumbnailKey: "videos/2/thumbnail.jpg",
                visibility: VideoVisibility.Private),
            TestData.Video(
                id: 3,
                storageKey: "videos/3/original.mp4",
                thumbnailKey: "videos/3/thumbnail.jpg",
                deletedAt: DateTime.UtcNow),
            TestData.Video(
                id: 4,
                storageKey: "videos/4/original.mp4",
                thumbnailKey: "videos/4/thumbnail.jpg",
                status: VideoStatus.PendingUpload));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetFeedAsync(
            new VideoQuery(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.Single().PublicId.Should().Be(publicVideo.PublicId);
    }

    [Fact]
    public async Task GetFeedAsync_PaginationAndSorting_ReturnsRequestedPage()
    {
        await using var harness = await TestHarness.CreateAsync();
        var oldest = TestData.Video(
            id: 1,
            storageKey: "videos/1/original.mp4",
            thumbnailKey: "videos/1/thumbnail.jpg",
            createdAt: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var middle = TestData.Video(
            id: 2,
            storageKey: "videos/2/original.mp4",
            thumbnailKey: "videos/2/thumbnail.jpg",
            createdAt: new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        var newest = TestData.Video(
            id: 3,
            storageKey: "videos/3/original.mp4",
            thumbnailKey: "videos/3/thumbnail.jpg",
            createdAt: new DateTime(2026, 1, 3, 0, 0, 0, DateTimeKind.Utc));
        harness.Context.AddRange(oldest, middle, newest);
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetFeedAsync(
            new VideoQuery { Page = 2, PageSize = 1, Sort = VideoSort.Newest },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(3);
        result.Data.TotalPages.Should().Be(3);
        result.Data.Page.Should().Be(2);
        result.Data.PageSize.Should().Be(1);
        result.Data.Items.Single().PublicId.Should().Be(middle.PublicId);
    }

    [Fact]
    public async Task GetFeedAsync_OldestSort_ReturnsOldestFirst()
    {
        await using var harness = await TestHarness.CreateAsync();
        var oldest = TestData.Video(
            id: 1,
            storageKey: "videos/1/original.mp4",
            thumbnailKey: "videos/1/thumbnail.jpg",
            createdAt: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var newest = TestData.Video(
            id: 2,
            storageKey: "videos/2/original.mp4",
            thumbnailKey: "videos/2/thumbnail.jpg",
            createdAt: new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        harness.Context.AddRange(oldest, newest);
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetFeedAsync(
            new VideoQuery { Sort = VideoSort.Oldest },
            TestContext.Current.CancellationToken);

        result.Data!.Items.Select(video => video.PublicId)
            .Should().Equal(oldest.PublicId, newest.PublicId);
    }

    [Fact]
    public async Task GetFeedAsync_GameFilter_ReturnsOnlyMatchingGame()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.AddRange(
            TestData.Game(id: 1, name: "Game One"),
            TestData.Game(id: 2, name: "Game Two"));
        var gameOneVideo = TestData.Video(
            id: 1,
            storageKey: "videos/1/original.mp4",
            thumbnailKey: "videos/1/thumbnail.jpg",
            gameId: 1);
        harness.Context.AddRange(
            gameOneVideo,
            TestData.Video(
                id: 2,
                storageKey: "videos/2/original.mp4",
                thumbnailKey: "videos/2/thumbnail.jpg",
                gameId: 2));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetFeedAsync(
            new VideoQuery { GameId = 1 },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.Single().PublicId.Should().Be(gameOneVideo.PublicId);
    }

    [Fact]
    public async Task GetByIdAsync_PublicVideo_ReturnsDetails()
    {
        await using var harness = await TestHarness.CreateAsync();
        var video = TestData.Video(
            id: 1,
            publicId: VideoPublicId,
            storageKey: "videos/1/original.mp4",
            thumbnailKey: "videos/1/thumbnail.jpg",
            previewKey: "videos/1/preview.mp4",
            description: VideoDescription);
        harness.Context.Add(video);
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetByIdAsync(
            VideoPublicId,
            null,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Title.Should().Be(video.Title);
        result.Data.Description.Should().Be(VideoDescription);
        result.Data.VideoUrl.Should().Be($"{PresignedUrlPrefix}videos/1/original.mp4");
        result.Data.ThumbnailUrl.Should().Be(
            $"{PresignedUrlPrefix}videos/1/thumbnail.jpg");
        result.Data.PreviewUrl.Should().Be(
            $"{PresignedUrlPrefix}videos/1/preview.mp4");

        harness.Logger.Entries.ShouldNotContainSecret(PresignedUrlPrefix);
        harness.Logger.Entries.ShouldNotContainSecret(video.Title);
    }

    [Fact]
    public async Task GetMyVideosAsync_VisibilityFilter_ReturnsOnlyMatchingClips()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.AddRange(
            TestData.Video(id: 1, storageKey: "videos/1/original.mp4"),
            TestData.Video(
                id: 2,
                storageKey: "videos/2/original.mp4",
                visibility: VideoVisibility.Private),
            TestData.Video(
                id: 3,
                storageKey: "videos/3/original.mp4",
                visibility: VideoVisibility.Private));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var privateOnly = await harness.Service.GetMyVideosAsync(
            UserId,
            new VideoQuery { Visibility = VideoVisibility.Private },
            TestContext.Current.CancellationToken);
        var publicOnly = await harness.Service.GetMyVideosAsync(
            UserId,
            new VideoQuery { Visibility = VideoVisibility.Public },
            TestContext.Current.CancellationToken);

        privateOnly.Data!.TotalCount.Should().Be(2);
        privateOnly.Data.Items.Should().OnlyContain(
            video => video.Visibility == VideoVisibility.Private);
        publicOnly.Data!.TotalCount.Should().Be(1);
        publicOnly.Data.Items.Should().OnlyContain(
            video => video.Visibility == VideoVisibility.Public);
    }

    [Fact]
    public async Task GetByIdAsync_LikedByCurrentUser_SetsLikedByMe()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg",
                likeCount: 1));
        harness.Context.Set<Like>().Add(TestData.Like(userId: OtherUserId));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var liked = await harness.Service.GetByIdAsync(
            VideoPublicId,
            OtherUserId,
            TestContext.Current.CancellationToken);
        var anonymous = await harness.Service.GetByIdAsync(
            VideoPublicId,
            null,
            TestContext.Current.CancellationToken);
        var notLiked = await harness.Service.GetByIdAsync(
            VideoPublicId,
            UserId,
            TestContext.Current.CancellationToken);

        liked.Data!.LikedByMe.Should().BeTrue();
        anonymous.Data!.LikedByMe.Should().BeFalse();
        notLiked.Data!.LikedByMe.Should().BeFalse();
    }

    [Fact]
    public async Task GetByIdAndFeed_IncludeOwnerProfileImageUrl()
    {
        await using var harness = await TestHarness.CreateAsync();
        var owner = await harness.Context.Users.SingleAsync(
            user => user.Id == UserId,
            TestContext.Current.CancellationToken);
        owner.AvatarKey = "avatars/owner.png";
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        harness.Context.ChangeTracker.Clear();

        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var details = await harness.Service.GetByIdAsync(
            VideoPublicId,
            null,
            TestContext.Current.CancellationToken);
        var feed = await harness.Service.GetFeedAsync(
            new VideoQuery(),
            TestContext.Current.CancellationToken);

        details.Data!.Owner.ProfileImageUrl
            .Should().Be($"{PresignedUrlPrefix}avatars/owner.png");
        feed.Data!.Items.Single().OwnerProfileImageUrl
            .Should().Be($"{PresignedUrlPrefix}avatars/owner.png");
    }

    [Fact]
    public async Task GetByIdAsync_IncludesOwnerFollowStateAndFollowerCount()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg"));
        harness.Context.Set<Clips.Domain.Models.Follow>().Add(
            TestData.Follow(followerId: OtherUserId, followingId: UserId));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var followerView = await harness.Service.GetByIdAsync(
            VideoPublicId,
            OtherUserId,
            TestContext.Current.CancellationToken);
        var anonymousView = await harness.Service.GetByIdAsync(
            VideoPublicId,
            null,
            TestContext.Current.CancellationToken);

        followerView.Data!.Owner.FollowedByMe.Should().BeTrue();
        followerView.Data.Owner.FollowerCount.Should().Be(1);
        anonymousView.Data!.Owner.FollowedByMe.Should().BeFalse();
        anonymousView.Data.Owner.FollowerCount.Should().Be(1);
    }

    [Fact]
    public async Task GetByIdAsync_PrivateVideo_OwnerCanView()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg",
                visibility: VideoVisibility.Private));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetByIdAsync(
            VideoPublicId,
            UserId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.PublicId.Should().Be(VideoPublicId);
    }

    [Fact]
    public async Task GetByIdAsync_PrivateVideo_NonOwnerGetsNotFoundAndLogsWarning()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg",
                visibility: VideoVisibility.Private));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetByIdAsync(
            VideoPublicId,
            OtherUserId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(Clips.Application.models.ApiErrorType.NotFound);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoOperationRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["PublicId"].Should().Be(VideoPublicId);
        entry.State["UserId"].Should().Be(OtherUserId);
        entry.State["Reason"].Should().Be("NotVisible");
        harness.Logger.Entries.ShouldNotContainSecret(PresignedUrlPrefix);
    }

    [Fact]
    public async Task GetUserVideosAsync_ExcludesPrivateVideos()
    {
        await using var harness = await TestHarness.CreateAsync();
        var publicVideo = TestData.Video(
            id: 1,
            storageKey: "videos/1/original.mp4",
            thumbnailKey: "videos/1/thumbnail.jpg");
        harness.Context.AddRange(
            publicVideo,
            TestData.Video(
                id: 2,
                storageKey: "videos/2/original.mp4",
                thumbnailKey: "videos/2/thumbnail.jpg",
                visibility: VideoVisibility.Private));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetUserVideosAsync(
            UserId,
            new VideoQuery(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Items.Single().PublicId.Should().Be(publicVideo.PublicId);
    }

    [Fact]
    public async Task GetMyVideosAsync_IncludesPublicAndPrivateVideos()
    {
        await using var harness = await TestHarness.CreateAsync();
        var publicVideo = TestData.Video(
            id: 1,
            storageKey: "videos/1/original.mp4",
            thumbnailKey: "videos/1/thumbnail.jpg");
        var privateVideo = TestData.Video(
            id: 2,
            storageKey: "videos/2/original.mp4",
            thumbnailKey: "videos/2/thumbnail.jpg",
            visibility: VideoVisibility.Private);
        harness.Context.AddRange(publicVideo, privateVideo);
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetMyVideosAsync(
            UserId,
            new VideoQuery(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Items.Select(video => video.PublicId)
            .Should().BeEquivalentTo([publicVideo.PublicId, privateVideo.PublicId]);
    }

    [Fact]
    public async Task GetRelatedAsync_ExcludesCurrentAndPrivateVideos()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.AddRange(
            TestData.Game(id: 1, name: "Game One"),
            TestData.Game(id: 2, name: "Game Two"));
        var source = TestData.Video(
            id: 1,
            publicId: VideoPublicId,
            storageKey: "videos/1/original.mp4",
            thumbnailKey: "videos/1/thumbnail.jpg",
            gameId: 1);
        var related = TestData.Video(
            id: 2,
            storageKey: "videos/2/original.mp4",
            thumbnailKey: "videos/2/thumbnail.jpg",
            gameId: 1);
        harness.Context.AddRange(
            source,
            related,
            TestData.Video(
                id: 3,
                storageKey: "videos/3/original.mp4",
                thumbnailKey: "videos/3/thumbnail.jpg",
                gameId: 1,
                visibility: VideoVisibility.Private),
            TestData.Video(
                id: 4,
                storageKey: "videos/4/original.mp4",
                thumbnailKey: "videos/4/thumbnail.jpg",
                gameId: 2));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetRelatedAsync(
            VideoPublicId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Single().PublicId.Should().Be(related.PublicId);
    }

    [Fact]
    public async Task CreateUploadAsync_ValidRequest_CreatesPendingVideoAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(TestData.Game(id: 1, name: "Game One"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.CreateUploadAsync(
            UserId,
            CreateUploadRequest(gameId: 1),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.PublicId.Should().NotBeEmpty();
        result.Data.Video.Url.Should().Be(UploadUrl);
        result.Data.Thumbnail.Url.Should().Be(UploadUrl);
        result.Data.Video.Fields["signature"].Should().Be(UploadSignature);

        var video = await harness.Context.Set<Video>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        video.PublicId.Should().Be(result.Data.PublicId);
        video.Status.Should().Be(VideoStatus.PendingUpload);
        video.Title.Should().Be(VideoTitle);
        video.Description.Should().Be(VideoDescription);
        video.GameId.Should().Be(1);
        video.StorageKey.Should().Contain(result.Data.PublicId.ToString("N"));
        video.ThumbnailKey.Should().Contain(result.Data.PublicId.ToString("N"));

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.UploadTicketCreated);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["PublicId"].Should().Be(result.Data.PublicId);
        entry.State["UserId"].Should().Be(UserId);

        harness.Logger.Entries.ShouldNotContainSecret(VideoTitle);
        harness.Logger.Entries.ShouldNotContainSecret(VideoDescription);
        harness.Logger.Entries.ShouldNotContainSecret(UploadUrl);
        harness.Logger.Entries.ShouldNotContainSecret(UploadSignature);
        harness.Logger.Entries.ShouldNotContainSecret(PresignedUrlPrefix);
    }

    [Theory]
    [InlineData("video.exe", "video/mp4", "thumb.jpg", "image/jpeg", 1024L, 512L, "UnsupportedVideoExtension")]
    [InlineData("video.mp4", "video/webm", "thumb.jpg", "image/jpeg", 1024L, 512L, "VideoContentTypeMismatch")]
    [InlineData("video.mp4", "video/mp4", "thumb.gif", "image/gif", 1024L, 512L, "UnsupportedThumbnailExtension")]
    [InlineData("video.mp4", "video/mp4", "thumb.jpg", "image/png", 1024L, 512L, "ThumbnailContentTypeMismatch")]
    [InlineData("video.mp4", "video/mp4", "thumb.jpg", "image/jpeg", 0L, 512L, "InvalidVideoSize")]
    [InlineData("video.mp4", "video/mp4", "thumb.jpg", "image/jpeg", 524288001L, 512L, "InvalidVideoSize")]
    [InlineData("video.mp4", "video/mp4", "thumb.jpg", "image/jpeg", 1024L, 0L, "InvalidThumbnailSize")]
    [InlineData("video.mp4", "video/mp4", "thumb.jpg", "image/jpeg", 1024L, 5242881L, "InvalidThumbnailSize")]
    public async Task CreateUploadAsync_InvalidRequest_ReturnsValidationFailure(
        string fileName,
        string contentType,
        string thumbnailFileName,
        string thumbnailContentType,
        long sizeBytes,
        long thumbnailSizeBytes,
        string expectedReason)
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.CreateUploadAsync(
            UserId,
            CreateUploadRequest(
                fileName: fileName,
                contentType: contentType,
                sizeBytes: sizeBytes,
                thumbnailFileName: thumbnailFileName,
                thumbnailContentType: thumbnailContentType,
                thumbnailSizeBytes: thumbnailSizeBytes),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(Clips.Application.models.ApiErrorType.Validation);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoValidationRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["UserId"].Should().Be(UserId);
        entry.State["Reason"].Should().Be(expectedReason);

        await harness.Storage.DidNotReceive().CreatePresignedPostAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<long>(),
            Arg.Any<long>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateUploadAsync_PendingLimitReached_ReturnsTooManyRequests()
    {
        await using var harness = await TestHarness.CreateAsync(
            settings => settings.MaxPendingUploadsPerUser = 1);
        harness.Context.Add(
            TestData.Video(
                id: 1,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg",
                status: VideoStatus.PendingUpload));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.CreateUploadAsync(
            UserId,
            CreateUploadRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(
            Clips.Application.models.ApiErrorType.TooManyRequests);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoValidationRejected);
        entry.State["Reason"].Should().Be("PendingUploadLimitReached");
    }

    [Fact]
    public async Task CreateUploadAsync_GameNotFound_ReturnsNotFound()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.CreateUploadAsync(
            UserId,
            CreateUploadRequest(gameId: 999),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(Clips.Application.models.ApiErrorType.NotFound);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoValidationRejected);
        entry.State["Reason"].Should().Be("GameNotFound");
    }

    [Fact]
    public async Task CreateUploadAsync_StorageFailure_ReturnsConflictAndLogsError()
    {
        await using var harness = await TestHarness.CreateAsync();
        var exception = new InvalidOperationException("Storage down.");
        harness.Storage
            .CreatePresignedPostAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<long>(),
                Arg.Any<long>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<PresignedPostDto>(exception));

        var result = await harness.Service.CreateUploadAsync(
            UserId,
            CreateUploadRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(
            Clips.Application.models.ApiErrorType.Conflict);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.UploadTicketCreationFailed);
        entry.Level.Should().Be(LogLevel.Error);
        entry.Exception.Should().BeSameAs(exception);
        entry.State["UserId"].Should().Be(UserId);

        var videoCount = await harness.Context.Set<Video>()
            .CountAsync(TestContext.Current.CancellationToken);
        videoCount.Should().Be(0);
    }

    [Fact]
    public async Task CompleteUploadAsync_ValidObjects_MarksVideoReady()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(CreatePendingVideo());
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        ConfigureMatchingMetadata(harness);

        var result = await harness.Service.CompleteUploadAsync(
            UserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Status.Should().Be(VideoStatus.Ready);
        result.Data.SizeBytes.Should().Be(2048);

        var video = await harness.Context.Set<Video>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        video.Status.Should().Be(VideoStatus.Ready);
        video.SizeBytes.Should().Be(2048);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.UploadCompleted);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["PublicId"].Should().Be(VideoPublicId);
        entry.State["UserId"].Should().Be(UserId);

        harness.Logger.Entries.ShouldNotContainSecret(PresignedUrlPrefix);
        harness.Logger.Entries.ShouldNotContainSecret(video.Title);
    }

    [Fact]
    public async Task CompleteUploadAsync_PublicVideo_NotifiesOnce()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(CreatePendingVideo());
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        ConfigureMatchingMetadata(harness);

        var first = await harness.Service.CompleteUploadAsync(
            UserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);
        var second = await harness.Service.CompleteUploadAsync(
            UserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);

        first.Success.Should().BeTrue();
        second.Success.Should().BeTrue();
        await harness.Notifications.Received(1).NotifyVideoPublishedAsync(
            1,
            VideoPublicId,
            UserId,
            "Test Video",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteUploadAsync_PrivateVideo_DoesNotNotify()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg",
                status: VideoStatus.PendingUpload,
                visibility: VideoVisibility.Private));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        ConfigureMatchingMetadata(harness);

        var result = await harness.Service.CompleteUploadAsync(
            UserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        await harness.Notifications.DidNotReceiveWithAnyArgs().NotifyVideoPublishedAsync(
            default,
            default,
            default!,
            default!,
            default);
    }

    [Fact]
    public async Task CompleteUploadAsync_MissingObject_ReturnsConflictAndLogsWarning()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(CreatePendingVideo());
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        harness.Storage
            .GetObjectMetadataAsync("videos/1/thumbnail.jpg", Arg.Any<CancellationToken>())
            .Returns(new StorageObjectMetadataDto
            {
                SizeBytes = 512,
                ContentType = "image/jpeg"
            });

        var result = await harness.Service.CompleteUploadAsync(
            UserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(Clips.Application.models.ApiErrorType.Conflict);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoUploadFilesMissing);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["PublicId"].Should().Be(VideoPublicId);
        entry.State["UserId"].Should().Be(UserId);

        var video = await harness.Context.Set<Video>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        video.Status.Should().Be(VideoStatus.PendingUpload);
    }

    [Fact]
    public async Task CompleteUploadAsync_ContentTypeMismatch_ReturnsConflictAndLogsWarning()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(CreatePendingVideo());
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        harness.Storage
            .GetObjectMetadataAsync("videos/1/original.mp4", Arg.Any<CancellationToken>())
            .Returns(new StorageObjectMetadataDto
            {
                SizeBytes = 2048,
                ContentType = "video/webm"
            });
        harness.Storage
            .GetObjectMetadataAsync("videos/1/thumbnail.jpg", Arg.Any<CancellationToken>())
            .Returns(new StorageObjectMetadataDto
            {
                SizeBytes = 512,
                ContentType = "image/jpeg"
            });

        var result = await harness.Service.CompleteUploadAsync(
            UserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(Clips.Application.models.ApiErrorType.Conflict);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoContentTypeMismatch);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["PublicId"].Should().Be(VideoPublicId);
    }

    [Theory]
    [InlineData(true, "Video")]
    [InlineData(false, "Thumbnail")]
    public async Task CompleteUploadAsync_InvalidSize_ReturnsConflictAndLogsWarning(
        bool invalidVideoSize,
        string expectedFileKind)
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(CreatePendingVideo());
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        harness.Storage
            .GetObjectMetadataAsync("videos/1/original.mp4", Arg.Any<CancellationToken>())
            .Returns(new StorageObjectMetadataDto
            {
                SizeBytes = invalidVideoSize ? 0 : 2048,
                ContentType = "video/mp4"
            });
        harness.Storage
            .GetObjectMetadataAsync("videos/1/thumbnail.jpg", Arg.Any<CancellationToken>())
            .Returns(new StorageObjectMetadataDto
            {
                SizeBytes = invalidVideoSize ? 512 : 0,
                ContentType = "image/jpeg"
            });

        var result = await harness.Service.CompleteUploadAsync(
            UserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(Clips.Application.models.ApiErrorType.Conflict);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoUploadSizeInvalid);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["FileKind"].Should().Be(expectedFileKind);
        entry.State["PublicId"].Should().Be(VideoPublicId);
    }

    [Fact]
    public async Task CompleteUploadAsync_NonOwner_ReturnsNotFoundAndLogsOwnershipWarning()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(CreatePendingVideo());
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.CompleteUploadAsync(
            OtherUserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(Clips.Application.models.ApiErrorType.NotFound);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoOperationRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["Reason"].Should().Be("NotOwner");

        await harness.Storage.DidNotReceive().GetObjectMetadataAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsync_OwnerUpdatesAllowedFields()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.AddRange(
            TestData.Game(id: 1, name: "Game One"),
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UpdateAsync(
            UserId,
            VideoPublicId,
            new UpdateVideoDto
            {
                Title = "Updated Title",
                Description = "Updated Description",
                Visibility = VideoVisibility.Private,
                GameId = 1
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Title.Should().Be("Updated Title");
        result.Data.Description.Should().Be("Updated Description");
        result.Data.Visibility.Should().Be(VideoVisibility.Private);
        result.Data.Game.Should().NotBeNull();
        result.Data.Game!.Id.Should().Be(1);

        var video = await harness.Context.Set<Video>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        video.Title.Should().Be("Updated Title");
        video.Description.Should().Be("Updated Description");
        video.Visibility.Should().Be(VideoVisibility.Private);
        video.GameId.Should().Be(1);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoUpdated);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["PublicId"].Should().Be(VideoPublicId);
        entry.State["UserId"].Should().Be(UserId);
    }

    [Fact]
    public async Task UpdateAsync_PrivateToPublicReadyVideo_Notifies()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg",
                visibility: VideoVisibility.Private));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UpdateAsync(
            UserId,
            VideoPublicId,
            new UpdateVideoDto
            {
                Title = "Now Public",
                Description = "desc",
                Visibility = VideoVisibility.Public,
                GameId = null
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        await harness.Notifications.Received(1).NotifyVideoPublishedAsync(
            1,
            VideoPublicId,
            UserId,
            "Now Public",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsync_PublicToPrivate_DoesNotNotify()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg",
                visibility: VideoVisibility.Public));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UpdateAsync(
            UserId,
            VideoPublicId,
            new UpdateVideoDto
            {
                Title = "Going Private",
                Description = "desc",
                Visibility = VideoVisibility.Private,
                GameId = null
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        await harness.Notifications.DidNotReceiveWithAnyArgs().NotifyVideoPublishedAsync(
            default,
            default,
            default!,
            default!,
            default);
    }

    [Fact]
    public async Task ReplaceThumbnailAsync_OwnerReplacesThumbnail_UpdatesKeyAndDeletesOldObject()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "thumbnails/old.jpg"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        harness.Storage
            .UploadAsync(
                Arg.Any<Stream>(),
                "new-thumb.png",
                "image/png",
                "thumbnails",
                Arg.Any<CancellationToken>())
            .Returns("thumbnails/new-key.png");

        var result = await harness.Service.ReplaceThumbnailAsync(
            UserId,
            VideoPublicId,
            new MemoryStream(new byte[10]),
            "new-thumb.png",
            "image/png",
            10,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        result.Data!.ThumbnailUrl.Should().Be($"{PresignedUrlPrefix}thumbnails/new-key.png");

        var video = await harness.Context.Set<Video>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        video.ThumbnailKey.Should().Be("thumbnails/new-key.png");

        await harness.Storage.Received(1).DeleteAsync(
            "thumbnails/old.jpg",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReplaceThumbnailAsync_NonOwner_ReturnsNotFoundWithoutUploading()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "thumbnails/old.jpg"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.ReplaceThumbnailAsync(
            OtherUserId,
            VideoPublicId,
            new MemoryStream(new byte[10]),
            "new-thumb.png",
            "image/png",
            10,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
        await harness.Storage.DidNotReceiveWithAnyArgs().UploadAsync(
            default!,
            default!,
            default!,
            default!,
            default);
    }

    [Theory]
    [InlineData("new-thumb.gif", "image/gif", 10)]
    [InlineData("new-thumb.png", "image/png", 5_242_881)]
    public async Task ReplaceThumbnailAsync_InvalidFile_ReturnsValidationWithoutUploading(
        string fileName,
        string contentType,
        long fileSize)
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "thumbnails/old.jpg"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.ReplaceThumbnailAsync(
            UserId,
            VideoPublicId,
            new MemoryStream(new byte[10]),
            fileName,
            contentType,
            fileSize,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Validation);
        await harness.Storage.DidNotReceiveWithAnyArgs().UploadAsync(
            default!,
            default!,
            default!,
            default!,
            default);
    }

    [Fact]
    public async Task UpdateAsync_NonOwner_ReturnsNotFoundAndLogsOwnershipWarning()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UpdateAsync(
            OtherUserId,
            VideoPublicId,
            new UpdateVideoDto { Title = "Hijacked Title" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(Clips.Application.models.ApiErrorType.NotFound);

        var video = await harness.Context.Set<Video>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        video.Title.Should().Be("Test Video");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoOperationRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["Reason"].Should().Be("NotOwner");
        harness.Logger.Entries.ShouldNotContainSecret("Hijacked Title");
    }

    [Fact]
    public async Task UpdateAsync_InvalidGame_ReturnsNotFoundAndLogsValidationWarning()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UpdateAsync(
            UserId,
            VideoPublicId,
            new UpdateVideoDto { Title = "Updated Title", GameId = 999 },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(Clips.Application.models.ApiErrorType.NotFound);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoValidationRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["Reason"].Should().Be("GameNotFound");
    }

    [Fact]
    public async Task DeleteAsync_Owner_SoftDeletesAndRemovesStorageObjects()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg",
                previewKey: "videos/1/preview.mp4"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.DeleteAsync(
            UserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        var video = await harness.Context.Set<Video>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        video.DeletedAt.Should().NotBeNull();

        await harness.Storage.Received(1).DeleteAsync(
            "videos/1/original.mp4",
            Arg.Any<CancellationToken>());
        await harness.Storage.Received(1).DeleteAsync(
            "videos/1/thumbnail.jpg",
            Arg.Any<CancellationToken>());
        await harness.Storage.Received(1).DeleteAsync(
            "videos/1/preview.mp4",
            Arg.Any<CancellationToken>());

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoSoftDeleted);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["PublicId"].Should().Be(VideoPublicId);
        entry.State["UserId"].Should().Be(UserId);
    }

    [Fact]
    public async Task DeleteAsync_StorageCleanupFailure_StillSucceedsAndLogsWarning()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var exception = new InvalidOperationException("Storage down.");
        harness.Storage
            .DeleteAsync("videos/1/original.mp4", Arg.Any<CancellationToken>())
            .Returns(Task.FromException(exception));

        var result = await harness.Service.DeleteAsync(
            UserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        var video = await harness.Context.Set<Video>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        video.DeletedAt.Should().NotBeNull();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoStorageCleanupFailed);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.Exception.Should().BeSameAs(exception);
        entry.State["ObjectKey"].Should().Be("videos/1/original.mp4");
        entry.State["PublicId"].Should().Be(VideoPublicId);
    }

    [Fact]
    public async Task DeleteAsync_NonOwner_ReturnsNotFoundAndLogsOwnershipWarning()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Video(
                id: 1,
                publicId: VideoPublicId,
                storageKey: "videos/1/original.mp4",
                thumbnailKey: "videos/1/thumbnail.jpg"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.DeleteAsync(
            OtherUserId,
            VideoPublicId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(Clips.Application.models.ApiErrorType.NotFound);

        var video = await harness.Context.Set<Video>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        video.DeletedAt.Should().BeNull();
        await harness.Storage.DidNotReceive().DeleteAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.VideoOperationRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["Reason"].Should().Be("NotOwner");
    }

    private static Video CreatePendingVideo()
    {
        return TestData.Video(
            id: 1,
            publicId: VideoPublicId,
            storageKey: "videos/1/original.mp4",
            thumbnailKey: "videos/1/thumbnail.jpg",
            status: VideoStatus.PendingUpload);
    }

    private static void ConfigureMatchingMetadata(TestHarness harness)
    {
        harness.Storage
            .GetObjectMetadataAsync("videos/1/original.mp4", Arg.Any<CancellationToken>())
            .Returns(new StorageObjectMetadataDto
            {
                SizeBytes = 2048,
                ContentType = "video/mp4"
            });
        harness.Storage
            .GetObjectMetadataAsync("videos/1/thumbnail.jpg", Arg.Any<CancellationToken>())
            .Returns(new StorageObjectMetadataDto
            {
                SizeBytes = 512,
                ContentType = "image/jpeg"
            });
    }

    private static CreateVideoUploadDto CreateUploadRequest(
        string? title = VideoTitle,
        string? description = VideoDescription,
        string fileName = "video.mp4",
        string contentType = "video/mp4",
        long sizeBytes = 1024,
        string thumbnailFileName = "thumb.jpg",
        string thumbnailContentType = "image/jpeg",
        long thumbnailSizeBytes = 512,
        VideoVisibility visibility = VideoVisibility.Public,
        int? gameId = null)
    {
        return new CreateVideoUploadDto
        {
            Title = title ?? VideoTitle,
            Description = description,
            FileName = fileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            ThumbnailFileName = thumbnailFileName,
            ThumbnailContentType = thumbnailContentType,
            ThumbnailSizeBytes = thumbnailSizeBytes,
            Visibility = visibility,
            GameId = gameId
        };
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            IFileStorageService storage,
            Clips.Application.Interfaces.INotificationService notifications,
            TestLogger<VideoService> logger,
            VideoSettings settings,
            VideoService service)
        {
            _factory = factory;
            Context = context;
            Storage = storage;
            Notifications = notifications;
            Logger = logger;
            Settings = settings;
            Service = service;
        }

        public ApplicationDbContext Context { get; }

        public IFileStorageService Storage { get; }

        public Clips.Application.Interfaces.INotificationService Notifications { get; }

        public TestLogger<VideoService> Logger { get; }

        public VideoSettings Settings { get; }

        public VideoService Service { get; }

        public static async Task<TestHarness> CreateAsync(
            Action<VideoSettings>? configureSettings = null)
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();
            context.Users.AddRange(
                TestData.User(id: UserId),
                TestData.User(
                    id: OtherUserId,
                    email: "other@example.com",
                    displayName: "Other User"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);

            var settings = new VideoSettings();
            configureSettings?.Invoke(settings);

            var storage = Substitute.For<IFileStorageService>();
            storage
                .GetPresignedUrlAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => Task.FromResult(
                    $"{PresignedUrlPrefix}{call.Arg<string>()}"));
            storage
                .CreatePresignedPostAsync(
                    Arg.Any<string>(),
                    Arg.Any<string>(),
                    Arg.Any<long>(),
                    Arg.Any<long>(),
                    Arg.Any<TimeSpan>(),
                    Arg.Any<CancellationToken>())
                .Returns(new PresignedPostDto
                {
                    Url = UploadUrl,
                    Fields = new Dictionary<string, string>
                    {
                        ["key"] = "videos/key",
                        ["policy"] = "policy-value",
                        ["signature"] = UploadSignature
                    },
                    ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15)
                });

            var logger = new TestLogger<VideoService>();
            var notifications = Substitute.For<Clips.Application.Interfaces.INotificationService>();
            var service = new VideoService(
                context,
                storage,
                notifications,
                logger,
                Options.Create(settings));

            return new TestHarness(
                factory,
                context,
                storage,
                notifications,
                logger,
                settings,
                service);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            _factory.Dispose();
        }
    }
}
