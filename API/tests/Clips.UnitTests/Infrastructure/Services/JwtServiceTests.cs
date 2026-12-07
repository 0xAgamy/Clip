using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Clips.Application.Logging;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clips.UnitTests.Infrastructure.Services;

public class JwtServiceTests
{
    [Fact]
    public async Task GenerateAccessTokenAsync_ExistingUser_ReturnsTokenWithClaims()
    {
        await using var factory = new TestDbContextFactory();
        await using var context = factory.CreateContext();
        var userManager = TestUserManagerFactory.Create(context);
        var user = await SeedUserAsync(context, userManager);
        var settings = CreateSettings();
        var service = new JwtService(
            Options.Create(settings),
            userManager,
            new TestLogger<JwtService>());

        var before = DateTime.UtcNow;
        var result = await service.GenerateAccessTokenAsync(
            user.Id,
            "device-1",
            TestContext.Current.CancellationToken);

        result.Token.Should().NotBeNullOrWhiteSpace();
        result.ExpiresAtUtc.Should().BeCloseTo(
            before.AddMinutes(settings.AccessTokenExpirationMinutes),
            TimeSpan.FromSeconds(5));

        var token = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);

        token.Issuer.Should().Be(settings.Issuer);
        token.Audiences.Should().Contain(settings.Audience);
        token.Claims.Should().Contain(claim =>
            claim.Type == JwtRegisteredClaimNames.Sub &&
            claim.Value == user.Id);
        token.Claims.Should().Contain(claim =>
            claim.Value == user.DisplayName);
        token.Claims.Should().Contain(claim =>
            claim.Type == JwtRegisteredClaimNames.Email &&
            claim.Value == user.Email);
        token.Claims.Should().Contain(claim =>
            claim.Type == ClaimTypes.Role && claim.Value == "User");
        token.Claims.Should().Contain(claim =>
            claim.Type == "device_id" && claim.Value == "device-1");
        token.ValidTo.Should().BeCloseTo(
            result.ExpiresAtUtc,
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_MissingUser_ThrowsAndLogsWarning()
    {
        await using var factory = new TestDbContextFactory();
        await using var context = factory.CreateContext();
        var userManager = TestUserManagerFactory.Create(context);
        var logger = new TestLogger<JwtService>();
        var service = new JwtService(
            Options.Create(CreateSettings()),
            userManager,
            logger);

        var act = () => service.GenerateAccessTokenAsync(
            "missing-user",
            deviceId: null,
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("User does not exist.");

        logger.Entries.ShouldContainEvent(
            LogEvents.JwtUserNotFound,
            LogLevel.Warning);
        logger.Entries.Single().State["UserId"].Should().Be("missing-user");
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_DoesNotLogTokenOrSigningKey()
    {
        await using var factory = new TestDbContextFactory();
        await using var context = factory.CreateContext();
        var userManager = TestUserManagerFactory.Create(context);
        var user = await SeedUserAsync(context, userManager);
        var settings = CreateSettings();
        var logger = new TestLogger<JwtService>();
        var service = new JwtService(
            Options.Create(settings),
            userManager,
            logger);

        var result = await service.GenerateAccessTokenAsync(
            user.Id,
            "device-1",
            TestContext.Current.CancellationToken);

        logger.Entries.ShouldContainEvent(
            LogEvents.JwtTokenGenerated,
            LogLevel.Information);
        logger.Entries.Single().State["UserId"].Should().Be(user.Id);
        logger.Entries.ShouldNotContainSecret(result.Token);
        logger.Entries.ShouldNotContainSecret(settings.SecretKey);
    }

    private static jwtSettings CreateSettings()
    {
        return new jwtSettings
        {
            Issuer = "test-issuer",
            Audience = "test-audience",
            SecretKey = "0123456789abcdef0123456789abcdef",
            AccessTokenExpirationMinutes = 15,
            RefreshTokenExpirationDays = 7
        };
    }

    private static async Task<User> SeedUserAsync(
        ApplicationDbContext context,
        UserManager<User> userManager)
    {
        context.Roles.Add(new IdentityRole("User")
        {
            NormalizedName = "USER"
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var user = TestData.User(
            id: "user-1",
            email: "player@example.com",
            displayName: "Player One");

        (await userManager.CreateAsync(user, "Password123!"))
            .Succeeded.Should().BeTrue();
        (await userManager.AddToRoleAsync(user, "User"))
            .Succeeded.Should().BeTrue();

        return user;
    }
}
