using Clips.Application.DTOs.Users;
using Clips.Application.Settings;
using Clips.Application.models;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.UnitTests.Infrastructure.Services;

public class FollowServiceTests
{
    private const string CallerUserId = "user-1";
    private const string TargetUserId = "user-2";
    private const string StrangerUserId = "user-3";

    [Fact]
    public async Task FollowAsync_FollowingNewUser_CreatesRowAndReturnsCounts()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.FollowAsync(
            CallerUserId, TargetUserId, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Following.Should().BeTrue();
        result.Data.FollowerCount.Should().Be(1);
        result.Data.FollowingCount.Should().Be(0);

        (await harness.Context.Set<Follow>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task FollowAsync_FollowingTwice_IsIdempotentAndCountsOnce()
    {
        await using var harness = await TestHarness.CreateAsync();

        var first = await harness.Service.FollowAsync(
            CallerUserId, TargetUserId, TestContext.Current.CancellationToken);
        var second = await harness.Service.FollowAsync(
            CallerUserId, TargetUserId, TestContext.Current.CancellationToken);

        first.Data!.FollowerCount.Should().Be(1);
        second.Data!.Following.Should().BeTrue();
        second.Data.FollowerCount.Should().Be(1);
        (await harness.Context.Set<Follow>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task FollowAsync_FollowingSelf_ReturnsValidationAndCreatesNoRow()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.FollowAsync(
            CallerUserId, CallerUserId, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Validation);
        (await harness.Context.Set<Follow>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
        harness.Logger.Entries.ShouldContainEvent(
            Clips.Application.Logging.LogEvents.FollowRejected,
            Microsoft.Extensions.Logging.LogLevel.Warning);
    }

    [Fact]
    public async Task FollowAsync_MissingTarget_ReturnsNotFound()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.FollowAsync(
            CallerUserId, "missing-user", TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
        (await harness.Context.Set<Follow>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
    }

    [Fact]
    public async Task UnfollowAsync_FollowingUser_RemovesRowAndIsIdempotent()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<Follow>().Add(
            TestData.Follow(followerId: CallerUserId, followingId: TargetUserId));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UnfollowAsync(
            CallerUserId, TargetUserId, TestContext.Current.CancellationToken);
        var again = await harness.Service.UnfollowAsync(
            CallerUserId, TargetUserId, TestContext.Current.CancellationToken);

        result.Data!.Following.Should().BeFalse();
        result.Data.FollowerCount.Should().Be(0);
        again.Data!.Following.Should().BeFalse();
        (await harness.Context.Set<Follow>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
    }

    [Fact]
    public async Task UnfollowAsync_MissingTarget_ReturnsNotFound()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.UnfollowAsync(
            CallerUserId, "missing-user", TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
    }

    [Fact]
    public async Task GetStatusAsync_ReportsFollowingAndTargetCounts()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<Follow>().AddRange(
            TestData.Follow(followerId: CallerUserId, followingId: TargetUserId),
            TestData.Follow(followerId: TargetUserId, followingId: StrangerUserId));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var signedIn = await harness.Service.GetStatusAsync(
            CallerUserId, TargetUserId, TestContext.Current.CancellationToken);
        var guest = await harness.Service.GetStatusAsync(
            null, TargetUserId, TestContext.Current.CancellationToken);
        var missing = await harness.Service.GetStatusAsync(
            CallerUserId, "missing-user", TestContext.Current.CancellationToken);

        signedIn.Data!.Following.Should().BeTrue();
        signedIn.Data.FollowerCount.Should().Be(1);
        signedIn.Data.FollowingCount.Should().Be(1);
        guest.Data!.Following.Should().BeFalse();
        guest.Data.FollowerCount.Should().Be(1);
        missing.Success.Should().BeFalse();
        missing.ErrorType.Should().Be(ApiErrorType.NotFound);
    }

    [Fact]
    public async Task GetFollowersAsync_OrdersNewestFirstAndFlagsFollowedByMe()
    {
        await using var harness = await TestHarness.CreateAsync();
        var older = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var newer = older.AddDays(1);
        harness.Context.Set<Follow>().AddRange(
            TestData.Follow(followerId: CallerUserId, followingId: TargetUserId, createdAt: newer),
            TestData.Follow(followerId: StrangerUserId, followingId: TargetUserId, createdAt: older),
            TestData.Follow(followerId: CallerUserId, followingId: StrangerUserId, createdAt: older));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetFollowersAsync(
            CallerUserId,
            TargetUserId,
            new FollowQuery { Page = 1, PageSize = 20 },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(2);
        result.Data.Items.Select(item => item.UserId)
            .Should().ContainInOrder(CallerUserId, StrangerUserId);

        var targetRow = result.Data.Items.Single(item => item.UserId == CallerUserId);
        targetRow.DisplayName.Should().Be("Caller User");
        targetRow.FollowedAt.Should().Be(newer);
        targetRow.FollowedByMe.Should().BeFalse();

        var strangerRow = result.Data.Items.Single(item => item.UserId == StrangerUserId);
        strangerRow.FollowedByMe.Should().BeTrue();
        strangerRow.ProfileImageUrl.Should().BeNull();
    }

    [Fact]
    public async Task GetFollowersAsync_MapsAvatarAndBioWhenPresent()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<Follow>().Add(
            TestData.Follow(followerId: TargetUserId, followingId: CallerUserId));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetFollowersAsync(
            StrangerUserId,
            CallerUserId,
            new FollowQuery(),
            TestContext.Current.CancellationToken);

        var row = result.Data!.Items.Should().ContainSingle().Subject;
        row.UserId.Should().Be(TargetUserId);
        row.Bio.Should().Be("Target bio");
        row.ProfileImageUrl.Should().Be("https://signed.example/avatars/target.png");
        row.FollowedByMe.Should().BeFalse();
    }

    [Fact]
    public async Task GetFollowingAsync_ClampsPagingAndFlagsOwnFollows()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<Follow>().AddRange(
            TestData.Follow(followerId: CallerUserId, followingId: TargetUserId),
            TestData.Follow(followerId: CallerUserId, followingId: StrangerUserId));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetFollowingAsync(
            CallerUserId,
            CallerUserId,
            new FollowQuery { Page = 0, PageSize = 999 },
            TestContext.Current.CancellationToken);

        result.Data!.Page.Should().Be(1);
        result.Data.PageSize.Should().Be(50);
        result.Data.TotalCount.Should().Be(2);
        result.Data.Items.Should().OnlyContain(item => item.FollowedByMe);
    }

    [Fact]
    public async Task GetFollowersAsync_MissingTarget_ReturnsNotFound()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.GetFollowersAsync(
            CallerUserId,
            "missing-user",
            new FollowQuery(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
    }

    [Fact]
    public async Task FollowAsync_SelfFollowRow_IsRejectedByCheckConstraint()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<Follow>().Add(
            TestData.Follow(followerId: CallerUserId, followingId: CallerUserId));

        var act = () => harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            FollowService service,
            TestLogger<FollowService> logger)
        {
            _factory = factory;
            Context = context;
            Service = service;
            Logger = logger;
        }

        public ApplicationDbContext Context { get; }

        public FollowService Service { get; }

        public TestLogger<FollowService> Logger { get; }

        public static async Task<TestHarness> CreateAsync()
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();

            var target = TestData.User(
                id: TargetUserId,
                email: "target@example.com",
                displayName: "Target User");
            target.AvatarKey = "avatars/target.png";
            target.Bio = "Target bio";

            context.Users.AddRange(
                TestData.User(
                    id: CallerUserId,
                    email: "caller@example.com",
                    displayName: "Caller User"),
                target,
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

            var logger = new TestLogger<FollowService>();
            var service = new FollowService(
                context,
                avatarService,
                logger,
                Options.Create(new VideoSettings()));

            return new TestHarness(factory, context, service, logger);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            _factory.Dispose();
        }
    }
}
