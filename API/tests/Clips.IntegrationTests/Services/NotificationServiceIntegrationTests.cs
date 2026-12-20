using Clips.Application.DTOs.Users;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Services;
using Clips.IntegrationTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.IntegrationTests.Services;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class NotificationServiceIntegrationTests : IntegrationTest
{
    private const string FollowerUserId = "integration-follower-user";
    private const string StrangerUserId = "integration-stranger-user";

    public NotificationServiceIntegrationTests(PostgresFixture database)
        : base(database)
    {
    }

    [Fact]
    public async Task NotifyVideoPublished_PersistsOneRowPerFollowerAcrossContexts()
    {
        Guid publicId;
        int videoId;
        await using (var seed = CreateContext())
        {
            seed.Users.AddRange(
                IntegrationTestData.User(displayName: "Creator User"),
                IntegrationTestData.User(
                    id: FollowerUserId,
                    email: "integration-follower@example.com"),
                IntegrationTestData.User(
                    id: StrangerUserId,
                    email: "integration-stranger@example.com"));
            var video = IntegrationTestData.Video(title: "Speedrun");
            publicId = video.PublicId;
            seed.Set<Video>().Add(video);
            seed.Set<Follow>().Add(new Follow
            {
                FollowerId = FollowerUserId,
                FollowingId = IntegrationTestData.UserId
            });
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
            videoId = video.Id;
        }

        var notifier = Substitute.For<Clips.Application.Interfaces.IRealTimeNotifier>();
        notifier
            .NotifyAsync(
                Arg.Any<string>(),
                Arg.Any<NotificationDto>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await using var context = CreateContext();
        var service = new NotificationService(
            context,
            Substitute.For<Clips.Application.Interfaces.Storage.IAvatarService>(),
            notifier,
            NullLogger<NotificationService>.Instance,
            Options.Create(new VideoSettings()));

        await service.NotifyVideoPublishedAsync(
            videoId,
            publicId,
            IntegrationTestData.UserId,
            "Speedrun",
            TestContext.Current.CancellationToken);

        await using var verify = CreateContext();
        var rows = await verify.Set<Notification>()
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);

        rows.Should().ContainSingle();
        rows[0].UserId.Should().Be(FollowerUserId);
        rows[0].Type.Should().Be(NotificationTypes.NewVideo);
        rows[0].ActorUserId.Should().Be(IntegrationTestData.UserId);
        rows[0].VideoId.Should().Be(videoId);
        rows[0].Message.Should().Be("Creator User uploaded a new video: Speedrun");
        rows[0].IsRead.Should().BeFalse();

        await notifier.Received(1).NotifyAsync(
            FollowerUserId,
            Arg.Is<NotificationDto>(dto => dto.VideoPublicId == publicId),
            Arg.Any<CancellationToken>());

        var marked = await service.MarkReadAsync(
            FollowerUserId, rows[0].Id, TestContext.Current.CancellationToken);
        marked.Data!.IsRead.Should().BeTrue();

        await using var verifyAfterRead = CreateContext();
        (await verifyAfterRead.Set<Notification>()
            .AsNoTracking()
            .CountAsync(
                row => row.Id == rows[0].Id && row.IsRead,
                TestContext.Current.CancellationToken)).Should().Be(1);
    }
}
