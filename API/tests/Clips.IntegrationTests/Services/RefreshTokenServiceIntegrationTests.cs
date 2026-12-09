using Clips.Application.DTOs.Authentication;
using Clips.Application.Settings;
using Clips.Domain.Enums;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services.Authentication;
using Clips.IntegrationTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Clips.IntegrationTests.Services;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RefreshTokenServiceIntegrationTests : IntegrationTest
{
    private const string UserId = IntegrationTestData.UserId;
    private const string RawToken = "integration-refresh-token";

    public RefreshTokenServiceIntegrationTests(PostgresFixture database)
        : base(database)
    {
    }

    [Fact]
    public async Task CreateAsync_ReplacesSameDeviceSessionInOneTransaction()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());
        var previous = IntegrationTestData.RefreshToken(
            IntegrationTestData.HashToken("previous-token"),
            deviceId: "device-1");
        context.Set<RefreshToken>().Add(previous);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var service = CreateService(context);
        var result = await service.CreateAsync(
            new CreateRefreshTokenDto
            {
                UserId = UserId,
                DeviceId = "device-1"
            },
            TestContext.Current.CancellationToken);

        result.Token.Should().NotBeNullOrWhiteSpace();

        await using var verifyContext = CreateContext();
        var tokens = await verifyContext.Set<RefreshToken>()
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);

        tokens.Should().HaveCount(2);
        tokens.Single(token => token.Id == previous.Id)
            .RevokedAtUtc.Should().NotBeNull();
        tokens.Should().ContainSingle(token =>
            token.DeviceId == "device-1" && token.RevokedAtUtc == null);
    }

    [Fact]
    public async Task CreateAsync_DeviceLimitReached_RollsBackWithoutCreatingSession()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());
        context.Set<RefreshToken>().Add(
            IntegrationTestData.RefreshToken(
                IntegrationTestData.HashToken("device-2-token"),
                deviceId: "device-2"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var service = CreateService(context, maxActiveDevices: 1);

        var act = () => service.CreateAsync(
            new CreateRefreshTokenDto
            {
                UserId = UserId,
                DeviceId = "device-1"
            },
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Maximum active devices*");

        await using var verifyContext = CreateContext();
        var tokens = await verifyContext.Set<RefreshToken>()
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);

        tokens.Should().ContainSingle();
        tokens.Single().DeviceId.Should().Be("device-2");
        tokens.Single().RevokedAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task CreateAsync_NewSessionInsertFails_RollsBackPreviousSessionRevocation()
    {
        const string constraintName = "CK_RefreshTokens_IntegrationDeviceType";
        const string blockedDeviceType = "integration-blocked";

        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());
        var previous = IntegrationTestData.RefreshToken(
            IntegrationTestData.HashToken("previous-token"),
            deviceId: "device-1");
        context.Set<RefreshToken>().Add(previous);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        await context.Database.ExecuteSqlRawAsync(
            $"""
            ALTER TABLE "RefreshTokens"
            ADD CONSTRAINT "{constraintName}"
            CHECK ("DeviceType" IS DISTINCT FROM '{blockedDeviceType}')
            """,
            TestContext.Current.CancellationToken);

        try
        {
            var service = CreateService(context);
            var cancellationToken = TestContext.Current.CancellationToken;

            var act = () => service.CreateAsync(
                new CreateRefreshTokenDto
                {
                    UserId = UserId,
                    DeviceId = "device-1",
                    DeviceType = blockedDeviceType
                },
                cancellationToken);

            var exception = await act.Should().ThrowAsync<DbUpdateException>();
            var postgresException = exception.Which.InnerException
                .Should().BeOfType<PostgresException>().Subject;

            postgresException.SqlState.Should().Be(
                PostgresErrorCodes.CheckViolation);
            postgresException.ConstraintName.Should().Be(constraintName);

            await using var verifyContext = CreateContext();
            var tokens = await verifyContext.Set<RefreshToken>()
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            tokens.Should().ContainSingle();
            tokens.Single().RevokedAtUtc.Should().BeNull();
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(
                $"""ALTER TABLE "RefreshTokens" DROP CONSTRAINT IF EXISTS "{constraintName}" """,
                CancellationToken.None);
        }
    }

    [Fact]
    public async Task RevokeAllAsync_RevokesOnlyActiveUnexpiredTokens()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());

        var now = DateTime.UtcNow;
        var alreadyRevokedAt = now.AddHours(-1);
        var active = IntegrationTestData.RefreshToken(
            IntegrationTestData.HashToken("active-token"));
        var alreadyRevoked = IntegrationTestData.RefreshToken(
            IntegrationTestData.HashToken("revoked-token"),
            revokedAtUtc: alreadyRevokedAt);
        var expired = IntegrationTestData.RefreshToken(
            IntegrationTestData.HashToken("expired-token"),
            expiresAtUtc: now.AddMinutes(-1));

        context.Set<RefreshToken>().AddRange(active, alreadyRevoked, expired);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var service = CreateService(context);
        await service.RevokeAllAsync(
            UserId,
            TestContext.Current.CancellationToken);

        await using var verifyContext = CreateContext();
        var tokens = await verifyContext.Set<RefreshToken>()
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);

        tokens.Single(token => token.Id == active.Id)
            .RevokedAtUtc.Should().NotBeNull();
        tokens.Single(token => token.Id == alreadyRevoked.Id)
            .RevokedAtUtc.Should().BeCloseTo(
                alreadyRevokedAt,
                TimeSpan.FromSeconds(1));
        tokens.Single(token => token.Id == expired.Id)
            .RevokedAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task RevokeByTokenAsync_RevokesMatchingTokenOnlyOnce()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());
        context.Set<RefreshToken>().Add(
            IntegrationTestData.RefreshToken(
                IntegrationTestData.HashToken(RawToken)));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var service = CreateService(context);
        var first = await service.RevokeByTokenAsync(
            RawToken,
            TestContext.Current.CancellationToken);

        first.Should().BeTrue();

        await using var verifyContext = CreateContext();
        var token = await verifyContext.Set<RefreshToken>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        token.RevokedAtUtc.Should().NotBeNull();

        var second = await CreateService(verifyContext).RevokeByTokenAsync(
            RawToken,
            TestContext.Current.CancellationToken);

        second.Should().BeFalse();
    }

    [Fact]
    public async Task RotateAsync_SequentialReuseOutsideGrace_RevokesAllSessions()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());
        context.Set<RefreshToken>().Add(
            IntegrationTestData.RefreshToken(
                IntegrationTestData.HashToken(RawToken)));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var service = CreateService(context, graceSeconds: -1);
        var first = await service.RotateAsync(
            RawToken,
            TestContext.Current.CancellationToken);
        var second = await service.RotateAsync(
            RawToken,
            TestContext.Current.CancellationToken);

        first.Status.Should().Be(RefreshTokenRotationStatus.Rotated);
        second.Status.Should().Be(RefreshTokenRotationStatus.Reused);

        await using var verifyContext = CreateContext();
        var tokens = await verifyContext.Set<RefreshToken>()
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);

        tokens.Should().HaveCount(2);
        tokens.Should().OnlyContain(token => token.RevokedAtUtc != null);
    }

    [Fact]
    public async Task RotateAsync_ConcurrentCallsOutsideGrace_RotateOnceAndDetectReuse()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());
        var original = IntegrationTestData.RefreshToken(
            IntegrationTestData.HashToken(RawToken));
        context.Set<RefreshToken>().Add(original);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var firstContext = CreateContext();
        await using var secondContext = CreateContext();
        var firstService = CreateService(firstContext, graceSeconds: -1);
        var secondService = CreateService(secondContext, graceSeconds: -1);

        var cancellationToken = TestContext.Current.CancellationToken;
        var results = await Task.WhenAll(
            Task.Run(() => firstService.RotateAsync(
                RawToken,
                cancellationToken)),
            Task.Run(() => secondService.RotateAsync(
                RawToken,
                cancellationToken)));

        results.Should().ContainSingle(result =>
            result.Status == RefreshTokenRotationStatus.Rotated);
        results.Should().ContainSingle(result =>
            result.Status == RefreshTokenRotationStatus.Reused);
        results.Should().NotContain(result =>
            result.Status == RefreshTokenRotationStatus.Invalid);

        var rotated = results.Single(result =>
            result.Status == RefreshTokenRotationStatus.Rotated);

        rotated.NewToken.Should().NotBeNull();
        rotated.NewToken!.Token.Should().NotBeNullOrWhiteSpace();

        var replacementHash = IntegrationTestData.HashToken(
            rotated.NewToken.Token);

        await using var verifyContext = CreateContext();
        var tokens = await verifyContext.Set<RefreshToken>()
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);

        tokens.Should().HaveCount(2);

        var storedOriginal = tokens.Single(token =>
            token.TokenHash == IntegrationTestData.HashToken(RawToken));
        storedOriginal.RevokedAtUtc.Should().NotBeNull();
        storedOriginal.ReplacedByTokenHash.Should().Be(replacementHash);

        var replacement = tokens.Single(token =>
            token.TokenHash == replacementHash);
        replacement.RevokedAtUtc.Should().NotBeNull();

        tokens.Should().OnlyContain(token => token.RevokedAtUtc != null);
    }

    private static RefreshTokenService CreateService(
        ApplicationDbContext context,
        int maxActiveDevices = 5,
        int graceSeconds = 30)
    {
        return new RefreshTokenService(
            context,
            Options.Create(new jwtSettings
            {
                RefreshTokenExpirationDays = 7
            }),
            new AuthSettings
            {
                MaxActiveDevices = maxActiveDevices,
                RefreshTokenReuseGraceSeconds = graceSeconds
            },
            NullLogger<RefreshTokenService>.Instance);
    }
}
