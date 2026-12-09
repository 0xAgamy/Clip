using Clips.Domain.Models;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Clips.UnitTests.TestSupport;

public class TestInfrastructureTests
{
    [Fact]
    public async Task TestDbContextFactory_CreatesRelationalContext()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var factory = new TestDbContextFactory();
        await using var context = factory.CreateContext();

        var user = TestData.User();
        var game = TestData.Game();

        context.Users.Add(user);
        context.Set<Game>().Add(game);
        await context.SaveChangesAsync(cancellationToken);

        context.Set<Video>().Add(TestData.Video(userId: user.Id, gameId: game.Id));
        await context.SaveChangesAsync(cancellationToken);

        (await context.Set<Video>().CountAsync(cancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task TestUserManagerFactory_GeneratesDeterministicPasswordResetToken()
    {
        await using var factory = new TestDbContextFactory();
        await using var context = factory.CreateContext();
        var manager = TestUserManagerFactory.Create(context);

        var user = TestData.User();

        (await manager.CreateAsync(user, "Password123!")).Succeeded.Should().BeTrue();

        var token = await manager.GeneratePasswordResetTokenAsync(user);
        token.Should().Be(TestUserManagerFactory.TestToken);

        var valid = await manager.VerifyUserTokenAsync(
            user,
            TokenOptions.DefaultProvider,
            UserManager<User>.ResetPasswordTokenPurpose,
            token);

        valid.Should().BeTrue();
    }
}
