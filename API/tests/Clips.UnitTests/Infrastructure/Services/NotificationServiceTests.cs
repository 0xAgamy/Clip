using Clips.Application.DTOs.Users;
using Clips.Application.Interfaces;
using Clips.Application.Settings;
using Clips.Application.models;
using Clips.Domain.Models;
using Clips.Infrastructure.Hubs;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.UnitTests.Infrastructure.Services;

public class NotificationServiceTests
{
    private const string CreatorUserId = "user-1";
    private const string FollowerUserId = "user-2";
    private const string SecondFollowerUserId = "user-3";
    private const string StrangerUserId = "user-4";
    private static readonly Guid VideoPublicId =
        Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task NotifyVideoPublishedAsync_CreatesRowPerFollowerAndPushesEach()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<Follow>().AddRange(
            TestData.Follow(followerId: FollowerUserId, followingId: CreatorUserId),
            TestData.Follow(followerId: SecondFollowerUserId, followingId: CreatorUserId));
        harness.Context.Set<Video>().Add(
            TestData.Video(id: 1, userId: CreatorUserId, publicId: VideoPublicId, title: "Speedrun"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        await harness.Service.NotifyVideoPublishedAsync(
            1, VideoPublicId, CreatorUserId, "Speedrun", TestContext.Current.CancellationToken);

        var rows = await harness.Context.Set<Notification>()
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);

        rows.Should().HaveCount(2);
        rows.Select(row => row.UserId)
            .Should().BeEquivalentTo([FollowerUserId, SecondFollowerUserId]);
        rows.Should().OnlyContain(row =>
            row.Type == NotificationTypes.NewVideo &&
            row.ActorUserId == CreatorUserId &&
            row.VideoId == 1 &&
            row.Message == "Creator User uploaded a new video: Speedrun" &&
            !row.IsRead);

        await harness.Notifier.Received(1).NotifyAsync(
            FollowerUserId,
            Arg.Is<NotificationDto>(dto =>
                dto.VideoPublicId == VideoPublicId &&
                dto.VideoTitle == "Speedrun" &&
                dto.ActorDisplayName == "Creator User" &&
                dto.ProfileImageUrl == "https://signed.example/avatars/creator.png" &&
                dto.Type == NotificationTypes.NewVideo),
            Arg.Any<CancellationToken>());
        await harness.Notifier.Received(1).NotifyAsync(
            SecondFollowerUserId,
            Arg.Any<NotificationDto>(),
            Arg.Any<CancellationToken>());
        await harness.Notifier.DidNotReceive().NotifyAsync(
            StrangerUserId,
            Arg.Any<NotificationDto>(),
            Arg.Any<CancellationToken>());
        await harness.Notifier.DidNotReceive().NotifyAsync(
            CreatorUserId,
            Arg.Any<NotificationDto>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NotifyVideoPublishedAsync_NoFollowers_CreatesNoRowsAndSendsNothing()
    {
        await using var harness = await TestHarness.CreateAsync();

        await harness.Service.NotifyVideoPublishedAsync(
            1, VideoPublicId, CreatorUserId, "Speedrun", TestContext.Current.CancellationToken);

        (await harness.Context.Set<Notification>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
        await harness.Notifier.DidNotReceiveWithAnyArgs().NotifyAsync(
            default!,
            default!,
            default);
    }

    [Fact]
    public async Task GetMineAsync_ReturnsOnlyCallersNewestFirstWithClampedPaging()
    {
        await using var harness = await TestHarness.CreateAsync();
        var older = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        harness.Context.Set<Video>().Add(
            TestData.Video(id: 1, userId: CreatorUserId, publicId: VideoPublicId, title: "Speedrun"));
        harness.Context.Set<Notification>().AddRange(
            TestData.Notification(userId: FollowerUserId, actorUserId: CreatorUserId, videoId: 1, createdAt: older),
            TestData.Notification(userId: FollowerUserId, actorUserId: CreatorUserId, videoId: 1, createdAt: older.AddDays(1)),
            TestData.Notification(userId: StrangerUserId, actorUserId: CreatorUserId, videoId: 1, createdAt: older.AddDays(2)));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetMineAsync(
            FollowerUserId,
            new NotificationQuery { Page = 0, PageSize = 999 },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Page.Should().Be(1);
        result.Data.PageSize.Should().Be(50);
        result.Data.TotalCount.Should().Be(2);
        result.Data.Items.Select(item => item.CreatedAt)
            .Should().ContainInOrder(older.AddDays(1), older);
        result.Data.Items.Should().OnlyContain(item =>
            item.VideoPublicId == VideoPublicId &&
            item.VideoTitle == "Speedrun" &&
            item.ActorDisplayName == "Creator User" &&
            item.ProfileImageUrl == "https://signed.example/avatars/creator.png");
    }

    [Fact]
    public async Task GetUnreadCountAndMarkRead_TrackCallerOnlyAndAreIdempotent()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<Notification>().AddRange(
            TestData.Notification(userId: FollowerUserId, isRead: false),
            TestData.Notification(userId: FollowerUserId, isRead: true),
            TestData.Notification(userId: StrangerUserId, isRead: false));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var before = await harness.Service.GetUnreadCountAsync(
            FollowerUserId, TestContext.Current.CancellationToken);
        var unread = await harness.Context.Set<Notification>()
            .AsNoTracking()
            .SingleAsync(
                row => row.UserId == FollowerUserId && !row.IsRead,
                TestContext.Current.CancellationToken);

        var marked = await harness.Service.MarkReadAsync(
            FollowerUserId, unread.Id, TestContext.Current.CancellationToken);
        var markedAgain = await harness.Service.MarkReadAsync(
            FollowerUserId, unread.Id, TestContext.Current.CancellationToken);
        var after = await harness.Service.GetUnreadCountAsync(
            FollowerUserId, TestContext.Current.CancellationToken);

        before.Data!.Count.Should().Be(1);
        marked.Data!.IsRead.Should().BeTrue();
        markedAgain.Data!.IsRead.Should().BeTrue();
        after.Data!.Count.Should().Be(0);
    }

    [Fact]
    public async Task MarkReadAsync_OtherUsersNotification_ReturnsNotFoundAndLeavesRowUnread()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<Notification>().Add(
            TestData.Notification(userId: StrangerUserId, isRead: false));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var notificationId = await harness.Context.Set<Notification>()
            .AsNoTracking()
            .Select(row => row.Id)
            .SingleAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.MarkReadAsync(
            FollowerUserId, notificationId, TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
        (await harness.Context.Set<Notification>()
            .AsNoTracking()
            .CountAsync(
                row => row.Id == notificationId && !row.IsRead,
                TestContext.Current.CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task MarkAllReadAsync_MarksOnlyCallerNotifications()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<Notification>().AddRange(
            TestData.Notification(userId: FollowerUserId, isRead: false),
            TestData.Notification(userId: FollowerUserId, isRead: false),
            TestData.Notification(userId: StrangerUserId, isRead: false));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.MarkAllReadAsync(
            FollowerUserId, TestContext.Current.CancellationToken);
        var callerUnread = await harness.Service.GetUnreadCountAsync(
            FollowerUserId, TestContext.Current.CancellationToken);
        var strangerUnread = await harness.Service.GetUnreadCountAsync(
            StrangerUserId, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        callerUnread.Data!.Count.Should().Be(0);
        strangerUnread.Data!.Count.Should().Be(1);
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            NotificationService service,
            IRealTimeNotifier notifier)
        {
            _factory = factory;
            Context = context;
            Service = service;
            Notifier = notifier;
        }

        public ApplicationDbContext Context { get; }

        public NotificationService Service { get; }

        public IRealTimeNotifier Notifier { get; }

        public static async Task<TestHarness> CreateAsync()
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();

            var creator = TestData.User(
                id: CreatorUserId,
                email: "creator@example.com",
                displayName: "Creator User");
            creator.AvatarKey = "avatars/creator.png";

            context.Users.AddRange(
                creator,
                TestData.User(
                    id: FollowerUserId,
                    email: "follower@example.com",
                    displayName: "Follower User"),
                TestData.User(
                    id: SecondFollowerUserId,
                    email: "second-follower@example.com",
                    displayName: "Second Follower"),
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

            var notifier = Substitute.For<IRealTimeNotifier>();
            notifier
                .NotifyAsync(
                    Arg.Any<string>(),
                    Arg.Any<NotificationDto>(),
                    Arg.Any<CancellationToken>())
                .Returns(Task.CompletedTask);

            var service = new NotificationService(
                context,
                avatarService,
                notifier,
                new TestLogger<NotificationService>(),
                Options.Create(new VideoSettings()));

            return new TestHarness(factory, context, service, notifier);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            _factory.Dispose();
        }
    }
}

public class SignalRNotificationSenderTests
{
    [Fact]
    public async Task NotifyAsync_SendFailure_IsSwallowedAndLogged()
    {
        var singleClient = Substitute.For<ISingleClientProxy>();
        singleClient
            .SendCoreAsync(
                "NotificationReceived",
                Arg.Any<object[]>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("hub down")));

        var clients = Substitute.For<IHubClients>();
        clients.User(Arg.Any<string>()).Returns(singleClient);

        var hub = Substitute.For<IHubContext<NotificationsHub>>();
        hub.Clients.Returns(clients);

        var logger = new TestLogger<SignalRNotificationSender>();
        var sender = new SignalRNotificationSender(hub, logger);

        var act = () => sender.NotifyAsync(
            "user-1",
            new NotificationDto { Id = 7, Type = NotificationTypes.NewVideo },
            TestContext.Current.CancellationToken);

        await act.Should().NotThrowAsync();

        logger.Entries.ShouldContainEvent(
            Clips.Application.Logging.LogEvents.NotificationPushFailed,
            Microsoft.Extensions.Logging.LogLevel.Warning);
    }
}
