using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.Interfaces.Storage;
using Clips.Application.Logging;
using Clips.Domain.Enums;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services.Authentication;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Serilog.Events;

namespace Clips.UnitTests.Infrastructure.Services;

public class AuthServiceTests
{
    private const string UserId = "user-1";
    private const string UserEmail = "player@example.com";
    private const string Password = "Password123!";
    private const string DeviceId = "device-1";
    private const string AccessToken = "access-token-value";
    private const string RefreshToken = "refresh-token-value";

    [Theory]
    [InlineData("", Password, DeviceId)]
    [InlineData(UserEmail, "", DeviceId)]
    [InlineData(UserEmail, Password, "")]
    public async Task LoginAsync_MissingFields_ReturnsFailure(
        string email,
        string password,
        string deviceId)
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.LoginAsync(
            new LoginRequestDto
            {
                Email = email,
                Password = password,
                DeviceId = deviceId
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Required");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.LoginRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["Reason"].Should().Be("MissingFields");
    }

    [Fact]
    public async Task LoginAsync_UnknownUser_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync(seedUser: false);

        var result = await harness.Service.LoginAsync(
            CreateLoginRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Invalid Email or Password");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.LoginFailed);
        entry.State["Reason"].Should().Be("UserNotFound");
        entry.State["MaskedEmail"].Should().Be("p***@example.com");

        harness.Logger.Entries.ShouldNotContainSecret(UserEmail);
    }

    [Fact]
    public async Task LoginAsync_InvalidPassword_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.LoginAsync(
            new LoginRequestDto
            {
                Email = UserEmail,
                Password = "WrongPassword123!",
                DeviceId = DeviceId
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Invalid Email or Password");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.LoginFailed);
        entry.State["Reason"].Should().Be("InvalidPassword");

        harness.Logger.Entries.ShouldNotContainSecret("WrongPassword123!");
        harness.Logger.Entries.ShouldNotContainSecret(Password);
    }

    [Fact]
    public async Task LoginAsync_LockedOut_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync(lockedOut: true);

        var result = await harness.Service.LoginAsync(
            CreateLoginRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Locked");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.LoginLockedOut);
        entry.State["UserId"].Should().Be(UserId);
    }

    [Fact]
    public async Task LoginAsync_UnconfirmedEmail_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync(
            emailConfirmed: false);

        var result = await harness.Service.LoginAsync(
            CreateLoginRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("not Verfied");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.LoginUnverifiedEmail);
        entry.State["UserId"].Should().Be(UserId);
    }

    [Fact]
    public async Task LoginAsync_DeviceLimit_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        var exception = new InvalidOperationException(
            "Maximum active devices limit reached.");
        harness.RefreshTokens
            .CreateAsync(
                Arg.Any<CreateRefreshTokenDto>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<RefreshTokenResultDto>(exception));

        var result = await harness.Service.LoginAsync(
            CreateLoginRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Maximum active devices");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.LoginDeviceLimitReached);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.Exception.Should().BeSameAs(exception);
        entry.State["UserId"].Should().Be(UserId);
    }

    [Fact]
    public async Task LoginAsync_ValidCredentials_ReturnsTokensAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.LoginAsync(
            CreateLoginRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.UserId.Should().Be(UserId);
        result.Data.Email.Should().Be(UserEmail);
        result.Data.AccessToken.Should().Be(AccessToken);
        result.Data.RefreshToken.Should().Be(RefreshToken);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.LoginSucceeded);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["UserId"].Should().Be(UserId);

        harness.Logger.Entries.ShouldNotContainSecret(AccessToken);
        harness.Logger.Entries.ShouldNotContainSecret(RefreshToken);
        harness.Logger.Entries.ShouldNotContainSecret(Password);
        harness.Logger.Entries.ShouldNotContainSecret(UserEmail);
    }

    [Fact]
    public async Task RefreshAccessTokenAsync_MissingToken_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.RefreshAccessTokenAsync(
            new RefreshTokenRequestDto { RefreshToken = " " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("required");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshRejected);
        entry.State["Status"].Should().Be("MissingToken");
    }

    [Fact]
    public async Task RefreshAccessTokenAsync_InvalidToken_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.RefreshTokens
            .RotateAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new RefreshTokenRotationResultDto
            {
                Status = RefreshTokenRotationStatus.Invalid
            });

        var result = await harness.Service.RefreshAccessTokenAsync(
            new RefreshTokenRequestDto { RefreshToken = "old-token" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshRejected);
        entry.State["Status"].Should().Be("Invalid");

        harness.Logger.Entries.ShouldNotContainSecret("old-token");
    }

    [Fact]
    public async Task RefreshAccessTokenAsync_UserMissing_KillsSessionAndReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync(seedUser: false);
        harness.RefreshTokens
            .RotateAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Rotation(userId: "missing-user"));

        var result = await harness.Service.RefreshAccessTokenAsync(
            new RefreshTokenRequestDto { RefreshToken = "old-token" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("not found");

        await harness.RefreshTokens.Received(1).RevokeByTokenAsync(
            "new-refresh-token",
            Arg.Any<CancellationToken>());

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshRejectedUserMissing);
        entry.State["UserId"].Should().Be("missing-user");

        harness.Logger.Entries.ShouldNotContainSecret("old-token");
        harness.Logger.Entries.ShouldNotContainSecret("new-refresh-token");
    }

    [Fact]
    public async Task RefreshAccessTokenAsync_UnconfirmedEmail_KillsSessionAndReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync(
            emailConfirmed: false);
        harness.RefreshTokens
            .RotateAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Rotation());

        var result = await harness.Service.RefreshAccessTokenAsync(
            new RefreshTokenRequestDto { RefreshToken = "old-token" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("not verified");

        await harness.RefreshTokens.Received(1).RevokeByTokenAsync(
            "new-refresh-token",
            Arg.Any<CancellationToken>());

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshRejectedUnverified);
        entry.State["UserId"].Should().Be(UserId);
    }

    [Fact]
    public async Task RefreshAccessTokenAsync_LockedOut_KillsSessionAndReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync(lockedOut: true);
        harness.RefreshTokens
            .RotateAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Rotation());

        var result = await harness.Service.RefreshAccessTokenAsync(
            new RefreshTokenRequestDto { RefreshToken = "old-token" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("locked");

        await harness.RefreshTokens.Received(1).RevokeByTokenAsync(
            "new-refresh-token",
            Arg.Any<CancellationToken>());

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshRejectedLockedOut);
        entry.State["UserId"].Should().Be(UserId);
    }

    [Fact]
    public async Task RefreshAccessTokenAsync_ValidToken_ReturnsNewTokensAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.RefreshTokens
            .RotateAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Rotation());

        var result = await harness.Service.RefreshAccessTokenAsync(
            new RefreshTokenRequestDto { RefreshToken = "old-token" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.AccessToken.Should().Be(AccessToken);
        result.Data.RefreshToken.Should().Be("new-refresh-token");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RefreshSucceeded);
        entry.State["UserId"].Should().Be(UserId);

        harness.Logger.Entries.ShouldNotContainSecret("old-token");
        harness.Logger.Entries.ShouldNotContainSecret("new-refresh-token");
        harness.Logger.Entries.ShouldNotContainSecret(AccessToken);
    }

    [Fact]
    public async Task DeleteAccountAsync_MissingUserId_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.DeleteAccountAsync(
            " ",
            new DeleteAccountRequestDto { Password = Password },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.AccountDeleteRejected);
        entry.State["Reason"].Should().Be("MissingUserId");
    }

    [Fact]
    public async Task DeleteAccountAsync_MissingPassword_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.DeleteAccountAsync(
            UserId,
            new DeleteAccountRequestDto { Password = " " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.AccountDeleteRejected);
        entry.State["Reason"].Should().Be("MissingPassword");
        entry.State["UserId"].Should().Be(UserId);
    }

    [Fact]
    public async Task DeleteAccountAsync_UnknownUser_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync(seedUser: false);

        var result = await harness.Service.DeleteAccountAsync(
            "missing-user",
            new DeleteAccountRequestDto { Password = Password },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.AccountDeleteRejected);
        entry.State["Reason"].Should().Be("UserNotFound");
    }

    [Fact]
    public async Task DeleteAccountAsync_LockedOut_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync(lockedOut: true);

        var result = await harness.Service.DeleteAccountAsync(
            UserId,
            new DeleteAccountRequestDto { Password = Password },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("locked");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.AccountDeleteRejected);
        entry.State["Reason"].Should().Be("LockedOut");
    }

    [Fact]
    public async Task DeleteAccountAsync_InvalidPassword_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.DeleteAccountAsync(
            UserId,
            new DeleteAccountRequestDto { Password = "WrongPassword123!" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Incorrect password");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.AccountDeleteRejected);
        entry.State["Reason"].Should().Be("InvalidPassword");
        harness.Logger.Entries.ShouldNotContainSecret("WrongPassword123!");
    }

    [Fact]
    public async Task DeleteAccountAsync_ValidPassword_DeletesUserAndRelatedRows()
    {
        await using var harness = await TestHarness.CreateAsync(
            avatarKey: "avatars/user-1.png",
            seedRelatedRows: true);

        var result = await harness.Service.DeleteAccountAsync(
            UserId,
            new DeleteAccountRequestDto { Password = Password },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);

        (await harness.UserManager.FindByIdAsync(UserId)).Should().BeNull();

        await using var verifyContext = harness.CreateContext();
        (await verifyContext.Set<RefreshToken>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(0);
        (await verifyContext.Set<PasswordReset>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(0);
        (await verifyContext.Set<PendingRegisteration>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(0);

        await harness.AvatarService.Received(1).DeleteAvatarByKeyAsync(
            "avatars/user-1.png",
            Arg.Any<CancellationToken>());

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.AccountDeleted);
        entry.State["UserId"].Should().Be(UserId);

        harness.Logger.Entries.ShouldNotContainSecret(Password);
        harness.Logger.Entries.ShouldNotContainSecret(UserEmail);
    }

    [Fact]
    public async Task DeleteAccountAsync_WithFollowRelationships_DeletesUserAndFollowRows()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Users.Add(
            TestData.User(
                id: "user-2",
                email: "other@example.com",
                displayName: "Other User"));
        harness.Context.Set<Follow>().AddRange(
            TestData.Follow(followerId: UserId, followingId: "user-2"),
            TestData.Follow(followerId: "user-2", followingId: UserId));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.DeleteAccountAsync(
            UserId,
            new DeleteAccountRequestDto { Password = Password },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        (await harness.UserManager.FindByIdAsync(UserId)).Should().BeNull();

        await using var verifyContext = harness.CreateContext();
        (await verifyContext.Set<Follow>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(0);
    }

    [Fact]
    public async Task DeleteAccountAsync_WithNotifications_DeletesUserAndNotificationRows()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Users.Add(
            TestData.User(
                id: "user-2",
                email: "other@example.com",
                displayName: "Other User"));
        harness.Context.Set<Notification>().AddRange(
            TestData.Notification(userId: UserId, actorUserId: "user-2", videoId: null),
            TestData.Notification(userId: "user-2", actorUserId: UserId, videoId: null));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.DeleteAccountAsync(
            UserId,
            new DeleteAccountRequestDto { Password = Password },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue(result.Message);
        (await harness.UserManager.FindByIdAsync(UserId)).Should().BeNull();

        await using var verifyContext = harness.CreateContext();
        (await verifyContext.Set<Notification>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(0);
    }

    [Fact]
    public async Task DeleteAccountAsync_AvatarCleanupFails_StillDeletesAndLogsWarning()
    {
        await using var harness = await TestHarness.CreateAsync(
            avatarKey: "avatars/user-1.png");
        var exception = new InvalidOperationException("storage down");
        harness.AvatarService
            .DeleteAvatarByKeyAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException(exception));

        var result = await harness.Service.DeleteAccountAsync(
            UserId,
            new DeleteAccountRequestDto { Password = Password },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        (await harness.UserManager.FindByIdAsync(UserId)).Should().BeNull();

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.AvatarCleanupFailed,
            LogLevel.Warning);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.AvatarCleanupFailed);
        entry.Exception.Should().BeSameAs(exception);
        entry.State["UserId"].Should().Be(UserId);
        entry.State["AvatarKey"].Should().Be("avatars/user-1.png");
    }

    [Fact]
    public async Task LogoutAsync_MissingToken_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.LogoutAsync(
            new LogoutRequestDto { RefreshToken = " " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.LogoutRejected);
        entry.State["Reason"].Should().Be("MissingToken");
    }

    [Fact]
    public async Task LogoutAsync_ValidToken_ReturnsSuccessAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.RefreshTokens
            .RevokeByTokenAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await harness.Service.LogoutAsync(
            new LogoutRequestDto { RefreshToken = "refresh-token-value" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.LogoutSucceeded,
            LogLevel.Information);
        harness.Logger.Entries.ShouldNotContainSecret("refresh-token-value");
    }

    [Fact]
    public async Task LogoutAsync_UnknownToken_ReturnsFailureAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.RefreshTokens
            .RevokeByTokenAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await harness.Service.LogoutAsync(
            new LogoutRequestDto { RefreshToken = "unknown-token" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.LogoutRejected);
        entry.State["Reason"].Should().Be("NotFound");
        harness.Logger.Entries.ShouldNotContainSecret("unknown-token");
    }

    [Fact]
    public async Task RevokeAllSessionsAsync_MissingUserId_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.RevokeAllSessionsAsync(
            " ",
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.SessionsRevokeRejected);
        entry.State["Reason"].Should().Be("MissingUserId");
    }

    [Fact]
    public async Task RevokeAllSessionsAsync_ValidUser_RevokesAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.RevokeAllSessionsAsync(
            UserId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        await harness.RefreshTokens.Received(1).RevokeAllAsync(
            UserId,
            Arg.Any<CancellationToken>());

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.SessionsRevoked);
        entry.State["UserId"].Should().Be(UserId);
    }

    [Fact]
    public async Task LoginAsync_SerilogSink_EmitsEventIdAndStructuredProperties()
    {
        await using var factory = new TestDbContextFactory();
        await using var context = factory.CreateContext();
        var userManager = TestUserManagerFactory.Create(context);
        context.Users.Add(
            TestData.User(
                id: UserId,
                email: UserEmail,
                displayName: "Player One",
                password: Password));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var (loggerFactory, sink) = SerilogTestLoggerFactory.Create();
        using var _ = loggerFactory;

        var jwtService = Substitute.For<IJwtService>();
        jwtService
            .GenerateAccessTokenAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(new AccessTokenResultDto
            {
                Token = AccessToken,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15)
            });
        var refreshTokens = Substitute.For<IRefreshTokenService>();
        refreshTokens
            .CreateAsync(
                Arg.Any<CreateRefreshTokenDto>(),
                Arg.Any<CancellationToken>())
            .Returns(new RefreshTokenResultDto
            {
                Token = RefreshToken,
                ExpiresAtUtc = DateTime.UtcNow.AddDays(7)
            });

        var service = new AuthService(
            context,
            userManager,
            jwtService,
            Substitute.For<IPendingRegistrationService>(),
            refreshTokens,
            Substitute.For<IAvatarService>(),
            loggerFactory.CreateLogger<AuthService>());

        await service.LoginAsync(
            CreateLoginRequest(),
            TestContext.Current.CancellationToken);

        var logEvent = sink.Events
            .Should()
            .ContainSingle(log => GetEventId(log) == LogEvents.LoginSucceeded)
            .Subject;

        logEvent.Level.Should().Be(LogEventLevel.Information);
        logEvent.Properties["UserId"]
            .Should()
            .BeOfType<ScalarValue>()
            .Which.Value.Should().Be(UserId);

        logEvent.RenderMessage().Should()
            .NotContain(AccessToken)
            .And.NotContain(RefreshToken)
            .And.NotContain(Password)
            .And.NotContain(UserEmail);
    }

    private static int? GetEventId(LogEvent logEvent)
    {
        if (!logEvent.Properties.TryGetValue("EventId", out var value) ||
            value is not StructureValue structure)
        {
            return null;
        }

        var id = structure.Properties
            .FirstOrDefault(property => property.Name == "Id")
            ?.Value;

        return id is ScalarValue { Value: int eventId } ? eventId : null;
    }

    private static LoginRequestDto CreateLoginRequest()
    {
        return new LoginRequestDto
        {
            Email = UserEmail,
            Password = Password,
            DeviceId = DeviceId,
            DeviceName = "Test device",
            DeviceType = "web"
        };
    }

    private static RefreshTokenRotationResultDto Rotation(
        string userId = UserId)
    {
        return new RefreshTokenRotationResultDto
        {
            Status = RefreshTokenRotationStatus.Rotated,
            UserId = userId,
            DeviceId = DeviceId,
            NewToken = new RefreshTokenResultDto
            {
                Token = "new-refresh-token",
                ExpiresAtUtc = DateTime.UtcNow.AddDays(7)
            }
        };
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            UserManager<User> userManager,
            IJwtService jwtService,
            IRefreshTokenService refreshTokens,
            IAvatarService avatarService,
            TestLogger<AuthService> logger,
            AuthService service)
        {
            _factory = factory;
            Context = context;
            UserManager = userManager;
            JwtService = jwtService;
            RefreshTokens = refreshTokens;
            AvatarService = avatarService;
            Logger = logger;
            Service = service;
        }

        public ApplicationDbContext Context { get; }

        public UserManager<User> UserManager { get; }

        public IJwtService JwtService { get; }

        public IRefreshTokenService RefreshTokens { get; }

        public IAvatarService AvatarService { get; }

        public TestLogger<AuthService> Logger { get; }

        public AuthService Service { get; }

        public static async Task<TestHarness> CreateAsync(
            bool seedUser = true,
            bool emailConfirmed = true,
            bool lockedOut = false,
            string? avatarKey = null,
            bool seedRelatedRows = false)
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();
            var userManager = TestUserManagerFactory.Create(context);

            var user = TestData.User(
                id: UserId,
                email: UserEmail,
                displayName: "Player One",
                emailConfirmed: emailConfirmed,
                password: Password);

            if (lockedOut)
            {
                user.LockoutEnabled = true;
                user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10);
            }

            user.AvatarKey = avatarKey;

            if (seedUser)
            {
                context.Users.Add(user);
                await context.SaveChangesAsync();
            }

            if (seedRelatedRows)
            {
                await using var seedContext = factory.CreateContext();
                seedContext.Set<RefreshToken>().Add(
                    TestData.RefreshToken(
                        id: Guid.NewGuid(),
                        userId: UserId));
                seedContext.Set<PasswordReset>().Add(
                    TestData.PasswordReset(
                        id: Guid.NewGuid(),
                        userId: UserId,
                        email: UserEmail,
                        normalizedEmail: UserEmail.ToUpperInvariant()));
                seedContext.Set<PendingRegisteration>().Add(
                    TestData.PendingRegistration(
                        id: Guid.NewGuid(),
                        email: UserEmail,
                        normalizedEmail: UserEmail.ToUpperInvariant()));
                await seedContext.SaveChangesAsync();
            }

            var jwtService = Substitute.For<IJwtService>();
            jwtService
                .GenerateAccessTokenAsync(
                    Arg.Any<string>(),
                    Arg.Any<string?>(),
                    Arg.Any<CancellationToken>())
                .Returns(new AccessTokenResultDto
                {
                    Token = AccessToken,
                    ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15)
                });

            var refreshTokens = Substitute.For<IRefreshTokenService>();
            refreshTokens
                .CreateAsync(
                    Arg.Any<CreateRefreshTokenDto>(),
                    Arg.Any<CancellationToken>())
                .Returns(new RefreshTokenResultDto
                {
                    Token = RefreshToken,
                    ExpiresAtUtc = DateTime.UtcNow.AddDays(7)
                });

            var avatarService = Substitute.For<IAvatarService>();
            var pendingRegistration = Substitute.For<IPendingRegistrationService>();
            var logger = new TestLogger<AuthService>();
            var service = new AuthService(
                context,
                userManager,
                jwtService,
                pendingRegistration,
                refreshTokens,
                avatarService,
                logger);

            return new TestHarness(
                factory,
                context,
                userManager,
                jwtService,
                refreshTokens,
                avatarService,
                logger,
                service);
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
