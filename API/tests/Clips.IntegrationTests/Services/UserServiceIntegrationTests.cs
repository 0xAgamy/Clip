using Clips.Application.DTOs.Users;
using Clips.Application.Interfaces.Storage;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services;
using Clips.Infrastructure.Services.Authentication;
using Clips.IntegrationTests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.IntegrationTests.Services;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class UserServiceIntegrationTests : IntegrationTest
{
    private const string CurrentPassword = "Current1!";
    private const string NewPassword = "NewPass1!";

    public UserServiceIntegrationTests(PostgresFixture database)
        : base(database)
    {
    }

    [Fact]
    public async Task UpdateProfile_PersistsAcrossContexts()
    {
        await using (var seed = CreateContext())
        {
            seed.Users.Add(IntegrationTestData.User());
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = CreateContext())
        {
            var service = CreateService(context);
            var result = await service.UpdateProfileAsync(
                IntegrationTestData.UserId,
                new UpdateUserProfileDto
                {
                    DisplayName = "  Grace Hopper  ",
                    Bio = "  Compilers  "
                },
                TestContext.Current.CancellationToken);

            result.Success.Should().BeTrue();
            result.Data!.DisplayName.Should().Be("Grace Hopper");
            result.Data.Bio.Should().Be("Compilers");
            result.Data.ProfileImageUrl.Should().BeNull();
        }

        await using var verify = CreateContext();
        var persisted = await verify.Users
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        persisted.DisplayName.Should().Be("Grace Hopper");
        persisted.Bio.Should().Be("Compilers");
    }

    [Fact]
    public async Task Sessions_ListAndRevoke_OperateOnRealRows()
    {
        await using (var seed = CreateContext())
        {
            seed.Users.Add(IntegrationTestData.User());
            seed.Set<RefreshToken>().AddRange(
                RefreshToken(deviceId: "device-a", createdAt: DateTime.UtcNow.AddMinutes(-5)),
                RefreshToken(deviceId: "device-b", createdAt: DateTime.UtcNow.AddMinutes(-1)));
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var context = CreateContext();
        var service = CreateService(context);

        var sessions = await service.GetSessionsAsync(
            IntegrationTestData.UserId,
            "device-a",
            TestContext.Current.CancellationToken);

        sessions.Data!.Select(session => session.DeviceId)
            .Should().Equal("device-b", "device-a");
        sessions.Data.Single(session => session.IsCurrent).DeviceId.Should().Be("device-a");

        var revoked = await service.RevokeSessionAsync(
            IntegrationTestData.UserId,
            "device-b",
            TestContext.Current.CancellationToken);
        revoked.Success.Should().BeTrue();

        context.ChangeTracker.Clear();
        var tokens = await context.Set<RefreshToken>()
            .AsNoTracking()
            .OrderBy(token => token.DeviceId)
            .ToListAsync(TestContext.Current.CancellationToken);
        tokens.Single(token => token.DeviceId == "device-a")
            .RevokedAtUtc.Should().BeNull();
        tokens.Single(token => token.DeviceId == "device-b")
            .RevokedAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task ChangePassword_RevokesOtherSessionsInPostgres()
    {
        await using (var seed = CreateContext())
        {
            var user = IntegrationTestData.User();
            user.PasswordHash =
                new PasswordHasher<User>().HashPassword(user, CurrentPassword);
            seed.Users.Add(user);
            seed.Set<RefreshToken>().AddRange(
                RefreshToken(deviceId: "device-a", createdAt: DateTime.UtcNow.AddMinutes(-5)),
                RefreshToken(deviceId: "device-b", createdAt: DateTime.UtcNow.AddMinutes(-1)));
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var context = CreateContext();
        var service = CreateService(context);

        var result = await service.ChangePasswordAsync(
            IntegrationTestData.UserId,
            "device-a",
            new ChangePasswordDto
            {
                CurrentPassword = CurrentPassword,
                NewPassword = NewPassword
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        context.ChangeTracker.Clear();
        var tokens = await context.Set<RefreshToken>()
            .AsNoTracking()
            .OrderBy(token => token.DeviceId)
            .ToListAsync(TestContext.Current.CancellationToken);
        tokens.Single(token => token.DeviceId == "device-a")
            .RevokedAtUtc.Should().BeNull();
        tokens.Single(token => token.DeviceId == "device-b")
            .RevokedAtUtc.Should().NotBeNull();
    }

    private static RefreshToken RefreshToken(string deviceId, DateTime createdAt)
    {
        return new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = IntegrationTestData.UserId,
            TokenHash = IntegrationTestData.HashToken($"token-{deviceId}"),
            DeviceId = deviceId,
            DeviceName = $"Device {deviceId}",
            DeviceType = "desktop",
            CreatedAtUtc = createdAt,
            LastUsedAtUtc = createdAt,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(7)
        };
    }

    private static UserService CreateService(ApplicationDbContext context)
    {
        return new UserService(
            context,
            CreateUserManager(context),
            Substitute.For<IAvatarService>(),
            new RefreshTokenService(
                context,
                Options.Create(new jwtSettings()),
                new AuthSettings(),
                NullLogger<RefreshTokenService>.Instance),
            NullLogger<UserService>.Instance);
    }

    private static UserManager<User> CreateUserManager(ApplicationDbContext context)
    {
        var store = new UserStore<User, IdentityRole, ApplicationDbContext>(context);
        var services = new ServiceCollection().BuildServiceProvider();

        return new UserManager<User>(
            store,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<User>(),
            [new UserValidator<User>()],
            [new PasswordValidator<User>()],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            services,
            NullLogger<UserManager<User>>.Instance);
    }
}
