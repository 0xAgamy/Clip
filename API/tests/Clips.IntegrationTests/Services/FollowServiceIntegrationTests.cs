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
public sealed class FollowServiceIntegrationTests : IntegrationTest
{
    private const string OtherUserId = "integration-other-user";

    public FollowServiceIntegrationTests(PostgresFixture database)
        : base(database)
    {
    }

    [Fact]
    public async Task Follow_DuplicateFollowerFollowing_ThrowsUniqueViolation()
    {
        await using var context = CreateContext();
        context.Users.AddRange(
            IntegrationTestData.User(),
            IntegrationTestData.User(
                id: OtherUserId,
                email: "integration-other@example.com"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        context.Set<Follow>().Add(
            new Follow { FollowerId = IntegrationTestData.UserId, FollowingId = OtherUserId });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        // EF tracks by the composite key, so clear before inserting the duplicate.
        context.ChangeTracker.Clear();
        context.Set<Follow>().Add(
            new Follow { FollowerId = IntegrationTestData.UserId, FollowingId = OtherUserId });

        var act = () => context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var exception = await act.Should().ThrowAsync<DbUpdateException>();
        var postgresException = exception.Which.InnerException
            .Should().BeOfType<PostgresException>().Subject;

        postgresException.SqlState.Should().Be(
            PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.Should().Be("PK_Follows");
    }

    [Fact]
    public async Task Follow_SelfFollow_ThrowsCheckViolation()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        context.Set<Follow>().Add(
            new Follow
            {
                FollowerId = IntegrationTestData.UserId,
                FollowingId = IntegrationTestData.UserId
            });

        var act = () => context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var exception = await act.Should().ThrowAsync<DbUpdateException>();
        var postgresException = exception.Which.InnerException
            .Should().BeOfType<PostgresException>().Subject;

        postgresException.SqlState.Should().Be(
            PostgresErrorCodes.CheckViolation);
        postgresException.ConstraintName.Should().Be("CK_Follows_NotSelfFollow");
    }

    [Fact]
    public async Task FollowAndUnfollow_ThroughService_PersistsAcrossContexts()
    {
        await using (var seed = CreateContext())
        {
            seed.Users.AddRange(
                IntegrationTestData.User(),
                IntegrationTestData.User(
                    id: OtherUserId,
                    email: "integration-other@example.com"));
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var context = CreateContext();
        var service = new FollowService(
            context,
            Substitute.For<Clips.Application.Interfaces.Storage.IAvatarService>(),
            NullLogger<FollowService>.Instance,
            Options.Create(new VideoSettings()));

        var followed = await service.FollowAsync(
            IntegrationTestData.UserId, OtherUserId, TestContext.Current.CancellationToken);
        var followedAgain = await service.FollowAsync(
            IntegrationTestData.UserId, OtherUserId, TestContext.Current.CancellationToken);
        var status = await service.GetStatusAsync(
            IntegrationTestData.UserId, OtherUserId, TestContext.Current.CancellationToken);

        followed.Data!.Following.Should().BeTrue();
        followed.Data.FollowerCount.Should().Be(1);
        followedAgain.Data!.FollowerCount.Should().Be(1);
        status.Data!.Following.Should().BeTrue();

        var unfollowed = await service.UnfollowAsync(
            IntegrationTestData.UserId, OtherUserId, TestContext.Current.CancellationToken);

        unfollowed.Data!.Following.Should().BeFalse();
        unfollowed.Data.FollowerCount.Should().Be(0);

        await using var verify = CreateContext();
        (await verify.Set<Follow>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(0);
    }
}
