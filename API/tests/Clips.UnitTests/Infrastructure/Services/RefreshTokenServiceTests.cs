using System.Security.Cryptography;
using System.Text;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Logging;
using Clips.Application.Settings;
using Clips.Domain.Enums;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services.Authentication;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clips.UnitTests.Infrastructure.Services;

public class RefreshTokenServiceTests
{
    private const string RawToken = "raw-refresh-token";
    private const string UserId = "user-1";

    [Fact]
    public async Task CreateAsync_MissingUserId_Throws()
    {
        await using var harness = await TestHarness.CreateAsync();

        var act = () => harness.Service.CreateAsync(
            new CreateRefreshTokenDto
            {
                UserId = " ",
                DeviceId = "device-1"
            },
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*User ID*");
        harness.Logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateAsync_MissingDeviceId_Throws()
    {
        await using var harness = await TestHarness.CreateAsync();

        var act = () => harness.Service.CreateAsync(
            new CreateRefreshTokenDto
            {
                UserId = UserId,
                DeviceId = " "
            },
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Device ID*");
        harness.Logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateAsync_EnforcesMaxActiveDevices()
    {
        await using var harness = await TestHarness.CreateAsync(
            authSettings: new AuthSettings { MaxActiveDevices = 2 });

        harness.Context.Set<RefreshToken>().AddRange(
            TestData.RefreshToken(
                id: Guid.NewGuid(),
                tokenHash: Hash("device-2-token"),
                deviceId: "device-2"),
            TestData.RefreshToken(
                id: Guid.NewGuid(),
                tokenHash: Hash("device-3-token"),
                deviceId: "device-3"));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var act = () => harness.Service.CreateAsync(
            CreateRequest("device-1"),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Maximum active devices*");

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RefreshTokenDeviceLimitReached,
            LogLevel.Warning);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshTokenDeviceLimitReached);
        entry.State["UserId"].Should().Be(UserId);
        entry.State["MaxActiveDevices"].Should().Be(2);
    }

    [Fact]
    public async Task CreateAsync_RevokesPreviousSessionsForSameDevice()
    {
        await using var harness = await TestHarness.CreateAsync();
        var previous = TestData.RefreshToken(
            id: Guid.NewGuid(),
            tokenHash: Hash("previous-token"),
            deviceId: "device-1");
        harness.Context.Set<RefreshToken>().Add(previous);
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.CreateAsync(
            CreateRequest("device-1"),
            TestContext.Current.CancellationToken);

        result.Token.Should().NotBeNullOrWhiteSpace();

        await using var verifyContext = harness.CreateContext();
        var tokens = await verifyContext.Set<RefreshToken>()
            .Where(token => token.UserId == UserId)
            .ToListAsync(TestContext.Current.CancellationToken);

        tokens.Should().HaveCount(2);
        tokens.Single(token => token.Id == previous.Id)
            .RevokedAtUtc.Should().NotBeNull();
        tokens.Should().ContainSingle(token =>
            token.TokenHash == Hash(result.Token) &&
            token.RevokedAtUtc == null);

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RefreshTokenCreated,
            LogLevel.Information);
    }

    [Fact]
    public async Task CreateAsync_StoresHashNotRawToken()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.CreateAsync(
            CreateRequest("device-1"),
            TestContext.Current.CancellationToken);

        await using var verifyContext = harness.CreateContext();
        var stored = await verifyContext.Set<RefreshToken>()
            .SingleAsync(TestContext.Current.CancellationToken);

        stored.TokenHash.Should().Be(Hash(result.Token));
        stored.TokenHash.Should().NotBe(result.Token);
    }

    [Fact]
    public async Task CreateAsync_DoesNotLogRawTokenOrHash()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.CreateAsync(
            CreateRequest("device-1"),
            TestContext.Current.CancellationToken);

        harness.Logger.Entries.ShouldNotContainSecret(result.Token);
        harness.Logger.Entries.ShouldNotContainSecret(Hash(result.Token));
    }

    [Fact]
    public async Task RotateAsync_ValidToken_RotatesAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        var stored = TestData.RefreshToken(
            id: Guid.NewGuid(),
            tokenHash: Hash(RawToken),
            deviceId: "device-1");
        harness.Context.Set<RefreshToken>().Add(stored);
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.RotateAsync(
            RawToken,
            TestContext.Current.CancellationToken);

        result.Status.Should().Be(RefreshTokenRotationStatus.Rotated);
        result.NewToken.Should().NotBeNull();
        result.NewToken!.Token.Should().NotBeNullOrWhiteSpace();
        result.UserId.Should().Be(UserId);

        await using var verifyContext = harness.CreateContext();
        var tokens = await verifyContext.Set<RefreshToken>()
            .ToListAsync(TestContext.Current.CancellationToken);

        tokens.Should().HaveCount(2);
        var oldToken = tokens.Single(token => token.Id == stored.Id);
        oldToken.RevokedAtUtc.Should().NotBeNull();
        oldToken.ReplacedByTokenHash.Should().Be(Hash(result.NewToken.Token));
        tokens.Should().ContainSingle(token =>
            token.TokenHash == Hash(result.NewToken.Token) &&
            token.RevokedAtUtc == null);

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RefreshTokenRotated,
            LogLevel.Information);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshTokenRotated);
        entry.State["UserId"].Should().Be(UserId);
        entry.State["WithinGrace"].Should().Be(false);

        harness.Logger.Entries.ShouldNotContainSecret(RawToken);
        harness.Logger.Entries.ShouldNotContainSecret(Hash(RawToken));
        harness.Logger.Entries.ShouldNotContainSecret(result.NewToken.Token);
        harness.Logger.Entries.ShouldNotContainSecret(
            Hash(result.NewToken.Token));
    }

    [Fact]
    public async Task RotateAsync_InvalidToken_ReturnsInvalidAndLogsDebug()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.RotateAsync(
            "unknown-token",
            TestContext.Current.CancellationToken);

        result.Status.Should().Be(RefreshTokenRotationStatus.Invalid);

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RefreshTokenRejected,
            LogLevel.Debug);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshTokenRejected);
        entry.State["Reason"].Should().Be("NotFound");
        harness.Logger.Entries.ShouldNotContainSecret("unknown-token");
        harness.Logger.Entries.ShouldNotContainSecret(Hash("unknown-token"));
    }

    [Fact]
    public async Task RotateAsync_ExpiredToken_ReturnsInvalid()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<RefreshToken>().Add(
            TestData.RefreshToken(
                id: Guid.NewGuid(),
                tokenHash: Hash(RawToken),
                expiresAtUtc: DateTime.UtcNow.AddMinutes(-1)));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.RotateAsync(
            RawToken,
            TestContext.Current.CancellationToken);

        result.Status.Should().Be(RefreshTokenRotationStatus.Invalid);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshTokenRejected);
        entry.State["Reason"].Should().Be("Expired");
    }

    [Fact]
    public async Task RotateAsync_ReuseWithinGrace_RotatesAgain()
    {
        await using var harness = await TestHarness.CreateAsync(
            authSettings: new AuthSettings
            {
                MaxActiveDevices = 5,
                RefreshTokenReuseGraceSeconds = 30
            });
        harness.Context.Set<RefreshToken>().Add(
            TestData.RefreshToken(
                id: Guid.NewGuid(),
                tokenHash: Hash(RawToken),
                revokedAtUtc: DateTime.UtcNow.AddSeconds(-5),
                replacedByTokenHash: Hash("first-replacement")));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.RotateAsync(
            RawToken,
            TestContext.Current.CancellationToken);

        result.Status.Should().Be(RefreshTokenRotationStatus.Rotated);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshTokenRotated);
        entry.State["WithinGrace"].Should().Be(true);

        harness.Logger.Entries.Should().NotContain(
            log => log.EventId.Id == LogEvents.RefreshTokenReuseDetected);
    }

    [Fact]
    public async Task RotateAsync_ReuseOutsideGrace_RevokesAllSessions()
    {
        await using var harness = await TestHarness.CreateAsync(
            authSettings: new AuthSettings
            {
                MaxActiveDevices = 5,
                RefreshTokenReuseGraceSeconds = 30
            });
        harness.Context.Set<RefreshToken>().AddRange(
            TestData.RefreshToken(
                id: Guid.NewGuid(),
                tokenHash: Hash(RawToken),
                deviceId: "device-1",
                revokedAtUtc: DateTime.UtcNow.AddSeconds(-60),
                replacedByTokenHash: Hash("first-replacement")),
            TestData.RefreshToken(
                id: Guid.NewGuid(),
                tokenHash: Hash("other-device-token"),
                deviceId: "device-2"));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.RotateAsync(
            RawToken,
            TestContext.Current.CancellationToken);

        result.Status.Should().Be(RefreshTokenRotationStatus.Reused);

        await using var verifyContext = harness.CreateContext();
        var activeTokens = await verifyContext.Set<RefreshToken>()
            .CountAsync(
                token => token.UserId == UserId && token.RevokedAtUtc == null,
                TestContext.Current.CancellationToken);
        activeTokens.Should().Be(0);

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RefreshTokenReuseDetected,
            LogLevel.Warning);

        harness.Logger.Entries.ShouldNotContainSecret(RawToken);
        harness.Logger.Entries.ShouldNotContainSecret(Hash(RawToken));
    }

    [Fact]
    public async Task RevokeByTokenAsync_ValidToken_RevokesAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        var stored = TestData.RefreshToken(
            id: Guid.NewGuid(),
            tokenHash: Hash(RawToken));
        harness.Context.Set<RefreshToken>().Add(stored);
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var revoked = await harness.Service.RevokeByTokenAsync(
            RawToken,
            TestContext.Current.CancellationToken);

        revoked.Should().BeTrue();

        await using var verifyContext = harness.CreateContext();
        var token = await verifyContext.Set<RefreshToken>()
            .SingleAsync(TestContext.Current.CancellationToken);
        token.RevokedAtUtc.Should().NotBeNull();

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RefreshTokenRevokedByToken,
            LogLevel.Information);
        harness.Logger.Entries.ShouldNotContainSecret(RawToken);
        harness.Logger.Entries.ShouldNotContainSecret(Hash(RawToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown-token")]
    public async Task RevokeByTokenAsync_MissingOrUnknownToken_ReturnsFalse(
        string token)
    {
        await using var harness = await TestHarness.CreateAsync();

        var revoked = await harness.Service.RevokeByTokenAsync(
            token,
            TestContext.Current.CancellationToken);

        revoked.Should().BeFalse();
        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RefreshTokenRejected,
            LogLevel.Debug);
    }

    [Fact]
    public async Task RevokeAsync_ExistingDevice_RevokesAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        var stored = TestData.RefreshToken(
            id: Guid.NewGuid(),
            tokenHash: Hash(RawToken),
            deviceId: "device-1");
        harness.Context.Set<RefreshToken>().Add(stored);
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var revoked = await harness.Service.RevokeAsync(
            UserId,
            "device-1",
            TestContext.Current.CancellationToken);

        revoked.Should().BeTrue();

        await using var verifyContext = harness.CreateContext();
        var token = await verifyContext.Set<RefreshToken>()
            .SingleAsync(TestContext.Current.CancellationToken);
        token.RevokedAtUtc.Should().NotBeNull();

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RefreshTokenRevoked,
            LogLevel.Information);
    }

    [Fact]
    public async Task RevokeAsync_UnknownDevice_ReturnsFalseAndLogsDebug()
    {
        await using var harness = await TestHarness.CreateAsync();

        var revoked = await harness.Service.RevokeAsync(
            UserId,
            "missing-device",
            TestContext.Current.CancellationToken);

        revoked.Should().BeFalse();
        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RefreshTokenRejected,
            LogLevel.Debug);
    }

    [Fact]
    public async Task RevokeAllAsync_RevokesOnlyActiveUnexpiredTokens()
    {
        await using var harness = await TestHarness.CreateAsync();
        var now = DateTime.UtcNow;
        var alreadyRevokedAt = now.AddHours(-1);
        var active = TestData.RefreshToken(
            id: Guid.NewGuid(),
            tokenHash: Hash("active-token"),
            expiresAtUtc: now.AddDays(1));
        var alreadyRevoked = TestData.RefreshToken(
            id: Guid.NewGuid(),
            tokenHash: Hash("revoked-token"),
            revokedAtUtc: alreadyRevokedAt);
        var expired = TestData.RefreshToken(
            id: Guid.NewGuid(),
            tokenHash: Hash("expired-token"),
            expiresAtUtc: now.AddMinutes(-1));
        harness.Context.Set<RefreshToken>().AddRange(
            active,
            alreadyRevoked,
            expired);
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        await harness.Service.RevokeAllAsync(
            UserId,
            TestContext.Current.CancellationToken);

        await using var verifyContext = harness.CreateContext();
        var tokens = await verifyContext.Set<RefreshToken>()
            .ToListAsync(TestContext.Current.CancellationToken);

        tokens.Single(token => token.Id == active.Id)
            .RevokedAtUtc.Should().NotBeNull();
        tokens.Single(token => token.Id == alreadyRevoked.Id)
            .RevokedAtUtc.Should().BeCloseTo(
                alreadyRevokedAt,
                TimeSpan.FromSeconds(1));
        tokens.Single(token => token.Id == expired.Id)
            .RevokedAtUtc.Should().BeNull();

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RefreshTokensRevoked,
            LogLevel.Information);
    }

    private static CreateRefreshTokenDto CreateRequest(string deviceId)
    {
        return new CreateRefreshTokenDto
        {
            UserId = UserId,
            DeviceId = deviceId,
            DeviceName = "Test device",
            DeviceType = "web"
        };
    }

    private static string Hash(string token)
    {
        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            TestLogger<RefreshTokenService> logger,
            RefreshTokenService service)
        {
            _factory = factory;
            Context = context;
            Logger = logger;
            Service = service;
        }

        public ApplicationDbContext Context { get; }

        public TestLogger<RefreshTokenService> Logger { get; }

        public RefreshTokenService Service { get; }

        public static async Task<TestHarness> CreateAsync(
            AuthSettings? authSettings = null)
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();
            context.Users.Add(TestData.User(id: UserId));
            await context.SaveChangesAsync();
            var logger = new TestLogger<RefreshTokenService>();
            var service = new RefreshTokenService(
                context,
                Options.Create(new jwtSettings
                {
                    RefreshTokenExpirationDays = 7
                }),
                authSettings ?? new AuthSettings
                {
                    MaxActiveDevices = 5,
                    RefreshTokenReuseGraceSeconds = 30
                },
                logger);

            await Task.CompletedTask;

            return new TestHarness(factory, context, logger, service);
        }

        public ApplicationDbContext CreateContext()
        {
            return _factory.CreateContext();
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            _factory.Dispose();
        }
    }
}
