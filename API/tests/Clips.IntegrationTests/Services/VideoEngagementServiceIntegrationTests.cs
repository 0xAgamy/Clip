using Clips.Application.DTOs.Engagement;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Services;
using Clips.IntegrationTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;

namespace Clips.IntegrationTests.Services;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class VideoEngagementServiceIntegrationTests : IntegrationTest
{
    public VideoEngagementServiceIntegrationTests(PostgresFixture database)
        : base(database)
    {
    }

    [Fact]
    public async Task Like_DuplicateUserVideo_ThrowsUniqueViolation()
    {
        await using var context = CreateContext();
        var user = IntegrationTestData.User();
        var video = IntegrationTestData.Video();
        context.Users.Add(user);
        context.Set<Video>().Add(video);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        context.Set<Like>().AddRange(
            new Like { UserId = user.Id, VideoId = video.Id },
            new Like { UserId = user.Id, VideoId = video.Id });

        var act = () => context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var exception = await act.Should().ThrowAsync<DbUpdateException>();
        var postgresException = exception.Which.InnerException
            .Should().BeOfType<PostgresException>().Subject;

        postgresException.SqlState.Should().Be(
            PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.Should().Be(
            "IX_Likes_VideoId_UserId");
    }

    [Fact]
    public async Task LikeAndComment_ThroughService_PersistsCounters()
    {
        Guid publicId;
        await using (var seed = CreateContext())
        {
            seed.Users.Add(IntegrationTestData.User());
            var video = IntegrationTestData.Video();
            publicId = video.PublicId;
            seed.Set<Video>().Add(video);
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var context = CreateContext();
        var service = new VideoEngagementService(
            context,
            Substitute.For<Clips.Application.Interfaces.Storage.IAvatarService>(),
            NullLogger<VideoEngagementService>.Instance,
            Options.Create(new VideoSettings()));

        var like = await service.LikeAsync(
            IntegrationTestData.UserId, publicId, TestContext.Current.CancellationToken);
        var likeAgain = await service.LikeAsync(
            IntegrationTestData.UserId, publicId, TestContext.Current.CancellationToken);
        var comment = await service.CreateCommentAsync(
            IntegrationTestData.UserId,
            publicId,
            new CreateCommentDto { Content = "Postgres-backed comment" },
            TestContext.Current.CancellationToken);

        like.Data!.LikeCount.Should().Be(1);
        likeAgain.Data!.LikeCount.Should().Be(1);
        comment.Success.Should().BeTrue();

        await using var verify = CreateContext();
        var persisted = await verify.Set<Video>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        persisted.LikeCount.Should().Be(1);
        persisted.CommentCount.Should().Be(1);
        (await verify.Set<Like>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
        (await verify.Set<Comment>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task DeletingUser_CascadesLikesAndComments()
    {
        await using var context = CreateContext();
        var owner = IntegrationTestData.User(
            id: "owner-user", email: "owner@example.com", displayName: "Owner");
        var fan = IntegrationTestData.User(
            id: "fan-user", email: "fan@example.com", displayName: "Fan");
        var video = IntegrationTestData.Video(userId: owner.Id);
        context.Users.AddRange(owner, fan);
        context.Set<Video>().Add(video);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        context.Set<Like>().Add(new Like { UserId = fan.Id, VideoId = video.Id });
        context.Set<Comment>().Add(new Comment
        {
            UserId = fan.Id,
            VideoId = video.Id,
            Content = "Cascade me"
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        context.Users.Remove(fan);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        (await context.Set<Like>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
        (await context.Set<Comment>()
            .CountAsync(TestContext.Current.CancellationToken)).Should().Be(0);
    }
}
