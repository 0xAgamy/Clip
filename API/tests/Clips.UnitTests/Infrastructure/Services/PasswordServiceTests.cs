using Clips.Application.DTOs.Authentication;
using Clips.Application.Interfaces;
using Clips.Application.Interfaces.Authentication;
using Clips.Application.Interfaces.Email;
using Clips.Application.Logging;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services.Authentication;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.UnitTests.Infrastructure.Services;

public class PasswordServiceTests
{
    private const string UserEmail = "player@example.com";
    private const string UserId = "user-1";
    private const string ValidCode = "123456";
    private const string NewPassword = "NewPassword123!";

    [Fact]
    public async Task RequestResetAsync_UnknownEmail_ReturnsGenericSuccess()
    {
        await using var harness = await TestHarness.CreateAsync(seedUser: false);

        var result = await harness.Service.RequestResetAsync(
            new ForgotPasswordRequestDto { Email = "missing@example.com" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Message.Should().Be(" a password reset code has been sent.");

        await using var verifyContext = harness.CreateContext();
        (await verifyContext.Set<PasswordReset>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(0);

        harness.EmailService.Sent.Should().BeEmpty();
        harness.Logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task RequestResetAsync_UnconfirmedEmail_ReturnsGenericSuccess()
    {
        await using var harness = await TestHarness.CreateAsync(
            emailConfirmed: false);

        var result = await harness.Service.RequestResetAsync(
            new ForgotPasswordRequestDto { Email = UserEmail },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        await using var verifyContext = harness.CreateContext();
        (await verifyContext.Set<PasswordReset>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(0);

        harness.EmailService.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task RequestResetAsync_Cooldown_ReturnsGenericSuccessAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        var now = DateTime.UtcNow;
        harness.Context.Set<PasswordReset>().Add(
            TestData.PasswordReset(
                userId: UserId,
                email: UserEmail,
                codeHash: harness.Otp.HashOtp(ValidCode),
                createdAtUtc: now.AddSeconds(-10),
                expiresAtUtc: now.AddMinutes(10),
                lastCodeSentAtUtc: now.AddSeconds(-10)));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.RequestResetAsync(
            new ForgotPasswordRequestDto { Email = UserEmail },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        harness.EmailService.Sent.Should().BeEmpty();

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.PasswordResetCooldown,
            LogLevel.Information);
    }

    [Fact]
    public async Task RequestResetAsync_ValidRequest_CreatesRowAndSendsEmail()
    {
        await using var harness = await TestHarness.CreateAsync();

        await harness.Service.RequestResetAsync(
            new ForgotPasswordRequestDto { Email = UserEmail },
            TestContext.Current.CancellationToken);

        var sent = harness.EmailService.Sent.Should().ContainSingle().Subject;
        sent.To.Should().Be(UserEmail);
        var code = ExtractCode(sent.Body);

        await using var verifyContext = harness.CreateContext();
        var row = await verifyContext.Set<PasswordReset>()
            .SingleAsync(TestContext.Current.CancellationToken);

        row.UserId.Should().Be(UserId);
        row.Email.Should().Be(UserEmail);
        row.CodeHash.Should().Be(harness.Otp.HashOtp(code));
        row.Attempts.Should().Be(0);
        row.UsedAtUtc.Should().BeNull();
        row.LastCodeSentAtUtc.Should().NotBeNull();
        row.ExpiresAtUtc.Should().BeAfter(DateTime.UtcNow);

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.PasswordResetRequested,
            LogLevel.Information);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.PasswordResetRequested);
        entry.State["UserId"].Should().Be(UserId);

        harness.Logger.Entries.ShouldNotContainSecret(UserEmail);
        harness.Logger.Entries.ShouldNotContainSecret(code);
        harness.Logger.Entries.ShouldNotContainSecret(sent.Body);
    }

    [Fact]
    public async Task RequestResetAsync_EmailFailure_ReturnsGenericSuccessAndLogsError()
    {
        await using var harness = await TestHarness.CreateAsync();
        var exception = new InvalidOperationException("smtp down");
        harness.EmailService.ExceptionToThrow = exception;

        var result = await harness.Service.RequestResetAsync(
            new ForgotPasswordRequestDto { Email = UserEmail },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.PasswordResetEmailFailed,
            LogLevel.Error);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.PasswordResetEmailFailed);
        entry.Exception.Should().BeSameAs(exception);
        entry.State["UserId"].Should().Be(UserId);

        harness.Logger.Entries.ShouldNotContainSecret(UserEmail);
    }

    [Fact]
    public async Task ResetPasswordAsync_MismatchedPasswords_ReturnsFailureAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.ResetPasswordAsync(
            new ResetPasswordRequestDto
            {
                Email = UserEmail,
                Code = ValidCode,
                NewPassword = NewPassword,
                ConfirmPassword = "Different123!"
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("do not match");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.PasswordResetRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["Reason"].Should().Be("PasswordMismatch");
    }

    [Fact]
    public async Task ResetPasswordAsync_UnknownEmail_ReturnsGenericFailureAndMasksEmail()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.ResetPasswordAsync(
            new ResetPasswordRequestDto
            {
                Email = UserEmail,
                Code = ValidCode,
                NewPassword = NewPassword,
                ConfirmPassword = NewPassword
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Invalid or expired reset code");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.PasswordResetRejected);
        entry.State["Reason"].Should().Be("UnknownEmail");
        entry.State["MaskedEmail"].Should().Be("p***@example.com");

        harness.Logger.Entries.ShouldNotContainSecret(UserEmail);
    }

    [Fact]
    public async Task ResetPasswordAsync_ExpiredCode_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<PasswordReset>().Add(
            TestData.PasswordReset(
                userId: UserId,
                email: UserEmail,
                codeHash: harness.Otp.HashOtp(ValidCode),
                expiresAtUtc: DateTime.UtcNow.AddMinutes(-1)));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.ResetPasswordAsync(
            CreateResetRequest(ValidCode),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.PasswordResetRejected);
        entry.State["Reason"].Should().Be("ExpiredOrUsed");
        entry.State["UserId"].Should().Be(UserId);
    }

    [Fact]
    public async Task ResetPasswordAsync_InvalidCode_IncrementsAttempts()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<PasswordReset>().Add(
            TestData.PasswordReset(
                userId: UserId,
                email: UserEmail,
                codeHash: harness.Otp.HashOtp(ValidCode)));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.ResetPasswordAsync(
            CreateResetRequest("000000"),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        await using var verifyContext = harness.CreateContext();
        var row = await verifyContext.Set<PasswordReset>()
            .SingleAsync(TestContext.Current.CancellationToken);
        row.Attempts.Should().Be(1);
        row.ExpiresAtUtc.Should().BeAfter(DateTime.UtcNow);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.PasswordResetRejected);
        entry.State["Reason"].Should().Be("InvalidCode");
        entry.State["UserId"].Should().Be(UserId);
        harness.Logger.Entries.ShouldNotContainSecret("000000");
    }

    [Fact]
    public async Task ResetPasswordAsync_InvalidCodeAtMaxAttempts_ExpiresCode()
    {
        await using var harness = await TestHarness.CreateAsync(
            settings: new PasswordSettings { MaxAttempts = 2 });
        harness.Context.Set<PasswordReset>().Add(
            TestData.PasswordReset(
                userId: UserId,
                email: UserEmail,
                codeHash: harness.Otp.HashOtp(ValidCode),
                attempts: 1));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.ResetPasswordAsync(
            CreateResetRequest("000000"),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        await using var verifyContext = harness.CreateContext();
        var row = await verifyContext.Set<PasswordReset>()
            .SingleAsync(TestContext.Current.CancellationToken);
        row.Attempts.Should().Be(2);
        row.ExpiresAtUtc.Should().BeOnOrBefore(DateTime.UtcNow);
    }

    [Fact]
    public async Task ResetPasswordAsync_MaxAttemptsAlreadyReached_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync(
            settings: new PasswordSettings { MaxAttempts = 5 });
        harness.Context.Set<PasswordReset>().Add(
            TestData.PasswordReset(
                userId: UserId,
                email: UserEmail,
                codeHash: harness.Otp.HashOtp(ValidCode),
                attempts: 5));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.ResetPasswordAsync(
            CreateResetRequest(ValidCode),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Maximum reset attempts");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.PasswordResetRejected);
        entry.State["Reason"].Should().Be("MaxAttempts");
    }

    [Fact]
    public async Task ResetPasswordAsync_ValidationFailure_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<PasswordReset>().Add(
            TestData.PasswordReset(
                userId: UserId,
                email: UserEmail,
                codeHash: harness.Otp.HashOtp(ValidCode)));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.ResetPasswordAsync(
            new ResetPasswordRequestDto
            {
                Email = UserEmail,
                Code = ValidCode,
                NewPassword = "abc",
                ConfirmPassword = "abc"
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.PasswordResetRejected);
        entry.State["Reason"].Should().Be("ValidationFailed");
        harness.Logger.Entries.ShouldNotContainSecret("abc");
    }

    [Fact]
    public async Task ResetPasswordAsync_ValidCode_UpdatesPasswordAndRevokesSessions()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Set<PasswordReset>().Add(
            TestData.PasswordReset(
                userId: UserId,
                email: UserEmail,
                codeHash: harness.Otp.HashOtp(ValidCode)));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.ResetPasswordAsync(
            CreateResetRequest(ValidCode),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        await using var verifyContext = harness.CreateContext();
        var row = await verifyContext.Set<PasswordReset>()
            .SingleAsync(TestContext.Current.CancellationToken);
        row.UsedAtUtc.Should().NotBeNull();

        (await harness.UserManager.CheckPasswordAsync(
            harness.User,
            NewPassword)).Should().BeTrue();

        await harness.RefreshTokens.Received(1).RevokeAllAsync(
            UserId,
            Arg.Any<CancellationToken>());

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.PasswordResetSucceeded,
            LogLevel.Information);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.PasswordResetSucceeded);
        entry.State["UserId"].Should().Be(UserId);

        harness.Logger.Entries.ShouldNotContainSecret(ValidCode);
        harness.Logger.Entries.ShouldNotContainSecret(NewPassword);
        harness.Logger.Entries.ShouldNotContainSecret(UserEmail);
    }

    private static ResetPasswordRequestDto CreateResetRequest(string code)
    {
        return new ResetPasswordRequestDto
        {
            Email = UserEmail,
            Code = code,
            NewPassword = NewPassword,
            ConfirmPassword = NewPassword
        };
    }

    private static string ExtractCode(string body)
    {
        var firstLine = body.Split('\n')[0];
        return firstLine[(firstLine.LastIndexOf(':') + 1)..].Trim();
    }

    private sealed class RecordingEmailService : IEmailService
    {
        public List<(string To, string Subject, string Body)> Sent { get; } = [];

        public Exception? ExceptionToThrow { get; set; }

        public Task SendEmailAsync(
            string to,
            string subject,
            string body,
            CancellationToken cancellationToken = default)
        {
            Sent.Add((to, subject, body));

            return ExceptionToThrow is null
                ? Task.CompletedTask
                : Task.FromException(ExceptionToThrow);
        }
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            UserManager<User> userManager,
            User user,
            OtpService otp,
            RecordingEmailService email,
            IRefreshTokenService refreshTokens,
            TestLogger<PasswordService> logger,
            PasswordService service)
        {
            _factory = factory;
            Context = context;
            UserManager = userManager;
            User = user;
            Otp = otp;
            EmailService = email;
            RefreshTokens = refreshTokens;
            Logger = logger;
            Service = service;
        }

        public ApplicationDbContext Context { get; }

        public UserManager<User> UserManager { get; }

        public User User { get; }

        public OtpService Otp { get; }

        public RecordingEmailService EmailService { get; }

        public IRefreshTokenService RefreshTokens { get; }

        public TestLogger<PasswordService> Logger { get; }

        public PasswordService Service { get; }

        public static async Task<TestHarness> CreateAsync(
            PasswordSettings? settings = null,
            bool emailConfirmed = true,
            bool seedUser = true)
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();
            var userManager = TestUserManagerFactory.Create(context);
            var user = TestData.User(
                id: UserId,
                email: UserEmail,
                emailConfirmed: emailConfirmed);

            if (seedUser)
            {
                context.Users.Add(user);
                await context.SaveChangesAsync();
            }

            var otp = new OtpService(new PendingRegistrationSettings
            {
                OtpHashSecret = Convert.ToBase64String(new byte[32]),
                OtpLength = 6
            });
            var email = new RecordingEmailService();
            var refreshTokens = Substitute.For<IRefreshTokenService>();
            var logger = new TestLogger<PasswordService>();
            var service = new PasswordService(
                context,
                userManager,
                otp,
                email,
                refreshTokens,
                Options.Create(settings ?? new PasswordSettings()),
                logger);

            return new TestHarness(
                factory,
                context,
                userManager,
                user,
                otp,
                email,
                refreshTokens,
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
