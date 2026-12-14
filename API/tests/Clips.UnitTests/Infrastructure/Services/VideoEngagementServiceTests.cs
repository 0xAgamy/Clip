using Clips.Application.DTOs.Engagement;
using Clips.Application.Settings;
using Clips.Application.models;
using Clips.Domain.Enums;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.UnitTests.Infrastructure.Services;

public class VideoEngagementServiceTests
{
    private const string OwnerUserId = "user-1";
    private const string OtherUserId = "user-2";
    private const string StrangerUserId = "user-3";
    private static readonly Guid VideoPublicId =
        Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task LikeAsync_LikingTwice_IsIdempotentAndCountsOnce()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness);

        var first = await harness.Service.LikeAsync(
            OtherUserId, VideoPublicId, TestContext.Current.CancellationToken);
        var second = await harness.Service.LikeAsync(
            OtherUserId, VideoPublicId, TestContext.Current.CancellationToken);

        first.Success.Should().BeTrue();
        first.Data!.Liked.Should().BeTrue();
        first.Data.LikeCount.Should().Be(1);
        second.Data!.LikeCount.Should().Be(1);

        var likeRows = await harness.Context.Set<Like>()
            .CountAsync(TestContext.Current.CancellationToken);
        likeRows.Should().Be(1);
        (await ReloadVideoAsync(harness, 1)).LikeCount.Should().Be(1);
    }

    [Fact]
    public async Task UnlikeAsync_LikedVideo_RemovesLikeAndDecrements()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, likeCount: 1);
        harness.Context.Set<Like>().Add(TestData.Like(userId: OtherUserId));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UnlikeAsync(
            OtherUserId, VideoPublicId, TestContext.Current.CancellationToken);
        var again = await harness.Service.UnlikeAsync(
            OtherUserId, VideoPublicId, TestContext.Current.CancellationToken);

        result.Data!.Liked.Should().Be(false);
        result.Data.LikeCount.Should().Be(0);
        again.Data!.LikeCount.Should().Be(0);
        (await harness.Context.Set<Like>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
        (await ReloadVideoAsync(harness, 1)).LikeCount.Should().Be(0);
    }

    [Fact]
    public async Task UnlikeAsync_CountNeverGoesBelowZero()
    {
        await using var harness = await TestHarness.CreateAsync();
        // Drifted counter: like row exists but LikeCount is already 0.
        await SeedVideoAsync(harness, likeCount: 0);
        harness.Context.Set<Like>().Add(TestData.Like(userId: OtherUserId));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UnlikeAsync(
            OtherUserId, VideoPublicId, TestContext.Current.CancellationToken);

        result.Data!.LikeCount.Should().Be(0);
        (await ReloadVideoAsync(harness, 1)).LikeCount.Should().Be(0);
    }

    [Theory]
    [InlineData(VideoVisibility.Private, VideoStatus.Ready)]
    [InlineData(VideoVisibility.Public, VideoStatus.PendingUpload)]
    public async Task LikeAsync_NonOwnerWithoutVisibilityAccess_ReturnsNotFound(
        VideoVisibility visibility, VideoStatus status)
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, visibility: visibility, status: status);

        var result = await harness.Service.LikeAsync(
            OtherUserId, VideoPublicId, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
        (await harness.Context.Set<Like>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
    }

    [Fact]
    public async Task LikeAsync_OwnerOnOwnPrivateVideo_Succeeds()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, visibility: VideoVisibility.Private);

        var result = await harness.Service.LikeAsync(
            OwnerUserId, VideoPublicId, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Liked.Should().BeTrue();
    }

    [Fact]
    public async Task LikeAsync_DeletedVideo_ReturnsNotFound()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, deletedAt: DateTime.UtcNow);

        var result = await harness.Service.LikeAsync(
            OtherUserId, VideoPublicId, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
    }

    [Fact]
    public async Task CreateCommentAsync_TrimsContentAndIncrementsCount()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness);

        var result = await harness.Service.CreateCommentAsync(
            OtherUserId,
            VideoPublicId,
            new CreateCommentDto { Content = "  Nice clip!  " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Content.Should().Be("Nice clip!");
        result.Data.Author.UserId.Should().Be(OtherUserId);
        result.Data.Author.DisplayName.Should().Be("Other User");
        result.Data.Author.ProfileImageUrl
            .Should().Be("https://signed.example/avatars/other.png");
        result.Data.UpdatedAt.Should().BeNull();
        (await ReloadVideoAsync(harness, 1)).CommentCount.Should().Be(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateCommentAsync_EmptyContent_ReturnsValidation(string content)
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness);

        var result = await harness.Service.CreateCommentAsync(
            OtherUserId,
            VideoPublicId,
            new CreateCommentDto { Content = content },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Validation);
        (await harness.Context.Set<Comment>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
    }

    [Fact]
    public async Task CreateCommentAsync_TooLongContent_ReturnsValidation()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness);

        var result = await harness.Service.CreateCommentAsync(
            OtherUserId,
            VideoPublicId,
            new CreateCommentDto { Content = new string('a', 1001) },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Validation);
    }

    [Fact]
    public async Task CreateCommentAsync_StrangerOnPrivateVideo_ReturnsNotFound()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, visibility: VideoVisibility.Private);

        var result = await harness.Service.CreateCommentAsync(
            OtherUserId,
            VideoPublicId,
            new CreateCommentDto { Content = "Hello" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
    }

    [Fact]
    public async Task GetCommentsAsync_ReturnsOldestFirstWithPagination()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, commentCount: 3);
        var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        harness.Context.Set<Comment>().AddRange(
            TestData.Comment(id: 1, content: "first", createdAt: t0),
            TestData.Comment(id: 2, userId: OtherUserId, content: "second", createdAt: t0.AddMinutes(1)),
            TestData.Comment(id: 3, content: "third", createdAt: t0.AddMinutes(2)));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var page2 = await harness.Service.GetCommentsAsync(
            VideoPublicId,
            null,
            new CommentQuery { Page = 2, PageSize = 2 },
            TestContext.Current.CancellationToken);

        page2.Success.Should().BeTrue();
        page2.Data!.TotalCount.Should().Be(3);
        page2.Data.TotalPages.Should().Be(2);
        page2.Data.Items.Single().Content.Should().Be("third");

        var clamped = await harness.Service.GetCommentsAsync(
            VideoPublicId,
            null,
            new CommentQuery { Page = 0, PageSize = 999 },
            TestContext.Current.CancellationToken);

        clamped.Data!.Page.Should().Be(1);
        clamped.Data.PageSize.Should().Be(50);
        clamped.Data.Items.Select(c => c.Content)
            .Should().Equal("first", "second", "third");
    }

    [Fact]
    public async Task GetCommentsAsync_PrivateVideoForAnonymous_ReturnsNotFound()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, visibility: VideoVisibility.Private);

        var result = await harness.Service.GetCommentsAsync(
            VideoPublicId,
            null,
            new CommentQuery(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
    }

    [Fact]
    public async Task UpdateCommentAsync_AuthorUpdatesContentAndTimestamp()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, commentCount: 1);
        harness.Context.Set<Comment>().Add(TestData.Comment(content: "old"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UpdateCommentAsync(
            OwnerUserId,
            VideoPublicId,
            1,
            new UpdateCommentDto { Content = "  edited  " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Content.Should().Be("edited");
        result.Data.UpdatedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task UpdateCommentAsync_NonAuthor_ReturnsForbidden()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, commentCount: 1);
        harness.Context.Set<Comment>().Add(TestData.Comment(content: "mine"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UpdateCommentAsync(
            OtherUserId,
            VideoPublicId,
            1,
            new UpdateCommentDto { Content = "hijacked" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Forbidden);
    }

    [Fact]
    public async Task DeleteCommentAsync_ByVideoOwner_SucceedsAndDecrements()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, commentCount: 1);
        harness.Context.Set<Comment>().Add(
            TestData.Comment(userId: OtherUserId, content: "on my clip"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.DeleteCommentAsync(
            OwnerUserId, VideoPublicId, 1, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        (await harness.Context.Set<Comment>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
        (await ReloadVideoAsync(harness, 1)).CommentCount.Should().Be(0);
    }

    [Fact]
    public async Task DeleteCommentAsync_ByStranger_ReturnsForbidden()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness, commentCount: 1);
        harness.Context.Set<Comment>().Add(TestData.Comment(userId: OtherUserId));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.DeleteCommentAsync(
            StrangerUserId, VideoPublicId, 1, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Forbidden);
        (await harness.Context.Set<Comment>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task DeleteCommentAsync_UnknownComment_ReturnsNotFound()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedVideoAsync(harness);

        var result = await harness.Service.DeleteCommentAsync(
            OwnerUserId, VideoPublicId, 999, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
    }

    private static async Task SeedVideoAsync(
        TestHarness harness,
        VideoVisibility visibility = VideoVisibility.Public,
        VideoStatus status = VideoStatus.Ready,
        DateTime? deletedAt = null,
        int likeCount = 0,
        int commentCount = 0)
    {
        harness.Context.Set<Video>().Add(TestData.Video(
            id: 1,
            publicId: VideoPublicId,
            visibility: visibility,
            status: status,
            deletedAt: deletedAt,
            likeCount: likeCount,
            commentCount: commentCount));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<Video> ReloadVideoAsync(TestHarness harness, int id)
    {
        harness.Context.ChangeTracker.Clear();

        return await harness.Context.Set<Video>()
            .AsNoTracking()
            .SingleAsync(video => video.Id == id, TestContext.Current.CancellationToken);
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            VideoEngagementService service)
        {
            _factory = factory;
            Context = context;
            Service = service;
        }

        public ApplicationDbContext Context { get; }

        public VideoEngagementService Service { get; }

        public static async Task<TestHarness> CreateAsync()
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();
            var otherUser = TestData.User(
                id: OtherUserId,
                email: "other@example.com",
                displayName: "Other User");
            otherUser.AvatarKey = "avatars/other.png";
            context.Users.AddRange(
                TestData.User(id: OwnerUserId),
                otherUser,
                TestData.User(
                    id: StrangerUserId,
                    email: "stranger@example.com",
                    displayName: "Stranger User"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);

            var avatarService = Substitute.For<Clips.Application.Interfaces.Storage.IAvatarService>();
            avatarService
                .GetAvatarUrlAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => Task.FromResult(
                    $"https://signed.example/{call.Arg<string>()}"));

            var service = new VideoEngagementService(
                context,
                avatarService,
                new TestLogger<VideoEngagementService>(),
                Options.Create(new VideoSettings()));

            return new TestHarness(factory, context, service);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            _factory.Dispose();
        }
    }
}
