using Clips.Application.DTOs.Account;
using Clips.Application.DTOs.Authentication;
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

namespace Clips.UnitTests.Infrastructure.Services;

public class PendingRegistrationServiceTests
{
    private const string UserEmail = "new@example.com";
    private const string UserName = "New Player";
    private const string Password = "Password123!";
    private const string ValidCode = "123456";

    [Fact]
    public async Task RegisterAsync_MissingFields_ReturnsFailureAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.RegisterAsync(
            new RegisterRequestDto
            {
                Email = " ",
                UserName = UserName,
                Password = Password,
                ConfirmPassword = Password
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Required");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RegistrationRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["Reason"].Should().Be("MissingFields");
    }

    [Fact]
    public async Task RegisterAsync_PasswordMismatch_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.RegisterAsync(
            new RegisterRequestDto
            {
                Email = UserEmail,
                UserName = UserName,
                Password = Password,
                ConfirmPassword = "Different123!"
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("does not match");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RegistrationRejected);
        entry.State["Reason"].Should().Be("PasswordMismatch");
    }

    [Fact]
    public async Task RegisterAsync_ExistingUser_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Users.Add(
            TestData.User(id: "existing-user", email: UserEmail));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.RegisterAsync(
            CreateRegisterRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Be("Email Already Exist");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RegistrationRejected);
        entry.State["Reason"].Should().Be("DuplicateEmail");
        harness.Email.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterAsync_ResubmissionDuringCooldown_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        var now = DateTime.UtcNow;
        harness.Context.Set<PendingRegisteration>().Add(
            TestData.PendingRegistration(
                email: UserEmail,
                createdAtUtc: now.AddSeconds(-10),
                expiresAtUtc: now.AddHours(1),
                otpExpiresAtUtc: now.AddMinutes(5),
                lastOtpSentAtUtc: now.AddSeconds(-10)));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.RegisterAsync(
            CreateRegisterRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("recently sent");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.OtpResendRejected);
        entry.State["Reason"].Should().Be("Cooldown");
        harness.Email.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterAsync_MaxResendsReached_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        var now = DateTime.UtcNow;
        harness.Context.Set<PendingRegisteration>().Add(
            TestData.PendingRegistration(
                email: UserEmail,
                createdAtUtc: now.AddHours(-2),
                expiresAtUtc: now.AddHours(1),
                otpExpiresAtUtc: now.AddMinutes(5),
                resendCount: 5,
                lastOtpSentAtUtc: now.AddMinutes(-10)));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var result = await harness.Service.RegisterAsync(
            CreateRegisterRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Maximum verification code requests");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.OtpResendRejected);
        entry.State["Reason"].Should().Be("MaxResends");
    }

    [Fact]
    public async Task RegisterAsync_WeakPassword_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.RegisterAsync(
            new RegisterRequestDto
            {
                Email = UserEmail,
                UserName = UserName,
                Password = "abc",
                ConfirmPassword = "abc"
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RegistrationRejected);
        entry.State["Reason"].Should().Be("ValidationFailed");
        harness.Email.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterAsync_ValidRequest_CreatesPendingAndSendsOtp()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.RegisterAsync(
            CreateRegisterRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        var sent = harness.Email.Sent.Should().ContainSingle().Subject;
        sent.To.Should().Be(UserEmail);
        var code = ExtractCode(sent.Body);

        await using var verifyContext = harness.CreateContext();
        var pending = await verifyContext.Set<PendingRegisteration>()
            .SingleAsync(TestContext.Current.CancellationToken);

        pending.Email.Should().Be(UserEmail);
        pending.NormalizedEmail.Should().Be(UserEmail.ToUpperInvariant());
        pending.FullName.Should().Be(UserName);
        pending.OtpHash.Should().Be(harness.Otp.HashOtp(code));
        pending.PasswordHash.Should().NotBe(Password);
        pending.OtpAttempts.Should().Be(0);
        pending.LastOtpSentAtUtc.Should().NotBeNull();

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RegistrationStarted,
            LogLevel.Information);
        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.OtpSent,
            LogLevel.Information);

        harness.Logger.Entries.ShouldNotContainSecret(UserEmail);
        harness.Logger.Entries.ShouldNotContainSecret(code);
        harness.Logger.Entries.ShouldNotContainSecret(Password);
        harness.Logger.Entries.ShouldNotContainSecret(sent.Body);
    }

    [Fact]
    public async Task RegisterAsync_EmailFailure_ReturnsFailureAndLogsError()
    {
        await using var harness = await TestHarness.CreateAsync();
        var exception = new InvalidOperationException("smtp down");
        harness.Email.ExceptionToThrow = exception;

        var result = await harness.Service.RegisterAsync(
            CreateRegisterRequest(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("verification email could not be sent");

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RegistrationEmailFailed,
            LogLevel.Error);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RegistrationEmailFailed);
        entry.Exception.Should().BeSameAs(exception);

        await using var verifyContext = harness.CreateContext();
        (await verifyContext.Set<PendingRegisteration>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task VerifyEmailAsync_ValidCode_CreatesUserAndAssignsRole()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedPendingAsync(harness, ValidCode);

        var result = await harness.Service.VerifyEmailAsync(
            new VerifyEmailOtpRequestDto
            {
                Email = UserEmail,
                Otp = ValidCode
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        var user = await harness.UserManager.FindByEmailAsync(UserEmail);
        user.Should().NotBeNull();
        user!.EmailConfirmed.Should().BeTrue();
        user.DisplayName.Should().Be(UserName);
        (await harness.UserManager.GetRolesAsync(user))
            .Should().Contain("User");

        await using var verifyContext = harness.CreateContext();
        (await verifyContext.Set<PendingRegisteration>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(0);

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.OtpVerified,
            LogLevel.Information);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.OtpVerified);
        entry.State["UserId"].Should().Be(user.Id);
        entry.State["MaskedEmail"].Should().Be("n***@example.com");

        harness.Logger.Entries.ShouldNotContainSecret(ValidCode);
        harness.Logger.Entries.ShouldNotContainSecret(Password);
        harness.Logger.Entries.ShouldNotContainSecret(UserEmail);
    }

    [Fact]
    public async Task VerifyEmailAsync_WrongCode_IncrementsAttempts()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedPendingAsync(harness, ValidCode);

        var result = await harness.Service.VerifyEmailAsync(
            new VerifyEmailOtpRequestDto
            {
                Email = UserEmail,
                Otp = "000000"
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Invalid verification code");

        await using var verifyContext = harness.CreateContext();
        var pending = await verifyContext.Set<PendingRegisteration>()
            .SingleAsync(TestContext.Current.CancellationToken);
        pending.OtpAttempts.Should().Be(1);
        pending.OtpExpiresAtUtc.Should().BeAfter(DateTime.UtcNow);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.OtpRejected);
        entry.State["Reason"].Should().Be("InvalidCode");
        entry.State["Attempts"].Should().Be(1);
        harness.Logger.Entries.ShouldNotContainSecret("000000");
    }

    [Fact]
    public async Task VerifyEmailAsync_WrongCodeAtMaxAttempts_ExpiresOtp()
    {
        await using var harness = await TestHarness.CreateAsync(
            settings: new PendingRegistrationSettings
            {
                OtpHashSecret = Convert.ToBase64String(new byte[32]),
                MaxOtpAttempts = 2
            });
        await SeedPendingAsync(harness, ValidCode, otpAttempts: 1);

        var result = await harness.Service.VerifyEmailAsync(
            new VerifyEmailOtpRequestDto
            {
                Email = UserEmail,
                Otp = "000000"
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();

        await using var verifyContext = harness.CreateContext();
        var pending = await verifyContext.Set<PendingRegisteration>()
            .SingleAsync(TestContext.Current.CancellationToken);
        pending.OtpAttempts.Should().Be(2);
        pending.OtpExpiresAtUtc.Should().BeOnOrBefore(DateTime.UtcNow);
    }

    [Fact]
    public async Task VerifyEmailAsync_MaxAttemptsReached_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedPendingAsync(harness, ValidCode, otpAttempts: 5);

        var result = await harness.Service.VerifyEmailAsync(
            new VerifyEmailOtpRequestDto
            {
                Email = UserEmail,
                Otp = ValidCode
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Maximum verification attempts");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.OtpRejected);
        entry.State["Reason"].Should().Be("MaxAttempts");
    }

    [Fact]
    public async Task VerifyEmailAsync_ExpiredRegistration_RemovesPending()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedPendingAsync(
            harness,
            ValidCode,
            expiresAtUtc: DateTime.UtcNow.AddMinutes(-1));

        var result = await harness.Service.VerifyEmailAsync(
            new VerifyEmailOtpRequestDto
            {
                Email = UserEmail,
                Otp = ValidCode
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Expired");

        await using var verifyContext = harness.CreateContext();
        (await verifyContext.Set<PendingRegisteration>().CountAsync(
            TestContext.Current.CancellationToken)).Should().Be(0);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.OtpRejected);
        entry.State["Reason"].Should().Be("Expired");
    }

    [Fact]
    public async Task VerifyEmailAsync_ExpiredOtp_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedPendingAsync(
            harness,
            ValidCode,
            otpExpiresAtUtc: DateTime.UtcNow.AddMinutes(-1));

        var result = await harness.Service.VerifyEmailAsync(
            new VerifyEmailOtpRequestDto
            {
                Email = UserEmail,
                Otp = ValidCode
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Verification code has expired");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.OtpRejected);
        entry.State["Reason"].Should().Be("OtpExpired");
    }

    [Fact]
    public async Task VerifyEmailAsync_ExistingUser_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Users.Add(
            TestData.User(id: "existing-user", email: UserEmail));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);
        await SeedPendingAsync(harness, ValidCode);

        var result = await harness.Service.VerifyEmailAsync(
            new VerifyEmailOtpRequestDto
            {
                Email = UserEmail,
                Otp = ValidCode
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Aleady Exist");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RegistrationRejected);
        entry.State["Reason"].Should().Be("DuplicateEmail");
    }

    [Fact]
    public async Task ResendOtpAsync_DuringCooldown_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedPendingAsync(
            harness,
            ValidCode,
            lastOtpSentAtUtc: DateTime.UtcNow.AddSeconds(-10));

        var result = await harness.Service.ResendOtpAsync(
            new ResendEmailOtpRequestDto { Email = UserEmail },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Please Wait");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.OtpResendRejected);
        entry.State["Reason"].Should().Be("Cooldown");
        harness.Email.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task ResendOtpAsync_MaxResendsReached_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedPendingAsync(
            harness,
            ValidCode,
            resendCount: 5,
            lastOtpSentAtUtc: DateTime.UtcNow.AddMinutes(-10));

        var result = await harness.Service.ResendOtpAsync(
            new ResendEmailOtpRequestDto { Email = UserEmail },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Max resend attempts");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.OtpResendRejected);
        entry.State["Reason"].Should().Be("MaxResends");
    }

    [Fact]
    public async Task ResendOtpAsync_ValidRequest_SendsNewOtpAndIncrementsCount()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedPendingAsync(
            harness,
            "654321",
            resendCount: 1,
            lastOtpSentAtUtc: DateTime.UtcNow.AddMinutes(-10));

        var result = await harness.Service.ResendOtpAsync(
            new ResendEmailOtpRequestDto { Email = UserEmail },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        var sent = harness.Email.Sent.Should().ContainSingle().Subject;
        var newCode = ExtractCode(sent.Body);

        await using var verifyContext = harness.CreateContext();
        var pending = await verifyContext.Set<PendingRegisteration>()
            .SingleAsync(TestContext.Current.CancellationToken);

        pending.ResendCount.Should().Be(2);
        pending.OtpAttempts.Should().Be(0);
        pending.OtpHash.Should().Be(harness.Otp.HashOtp(newCode));
        pending.LastOtpSentAtUtc.Should().NotBeNull();

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.OtpSent,
            LogLevel.Information);

        harness.Logger.Entries.ShouldNotContainSecret(newCode);
        harness.Logger.Entries.ShouldNotContainSecret(UserEmail);
        harness.Logger.Entries.ShouldNotContainSecret(sent.Body);
    }

    [Fact]
    public async Task ResendOtpAsync_NotFound_ReturnsFailure()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.ResendOtpAsync(
            new ResendEmailOtpRequestDto { Email = UserEmail },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("not Found or expired");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.OtpResendRejected);
        entry.State["Reason"].Should().Be("NotFoundOrExpired");
    }

    [Fact]
    public async Task ResendOtpAsync_EmailFailure_ReturnsFailureAndLogsError()
    {
        await using var harness = await TestHarness.CreateAsync();
        var exception = new InvalidOperationException("smtp down");
        harness.Email.ExceptionToThrow = exception;
        await SeedPendingAsync(
            harness,
            ValidCode,
            lastOtpSentAtUtc: DateTime.UtcNow.AddMinutes(-10));

        var result = await harness.Service.ResendOtpAsync(
            new ResendEmailOtpRequestDto { Email = UserEmail },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Could not be sent");

        harness.Logger.Entries.ShouldContainEvent(
            LogEvents.RegistrationEmailFailed,
            LogLevel.Error);

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.RegistrationEmailFailed);
        entry.Exception.Should().BeSameAs(exception);
    }

    private static RegisterRequestDto CreateRegisterRequest()
    {
        return new RegisterRequestDto
        {
            Email = UserEmail,
            UserName = UserName,
            Password = Password,
            ConfirmPassword = Password
        };
    }

    private static string ExtractCode(string body)
    {
        var firstLine = body.Split('\n')[0];
        return firstLine[(firstLine.LastIndexOf(':') + 1)..].Trim();
    }

    private static async Task SeedPendingAsync(
        TestHarness harness,
        string code,
        DateTime? expiresAtUtc = null,
        DateTime? otpExpiresAtUtc = null,
        int otpAttempts = 0,
        int resendCount = 0,
        DateTime? lastOtpSentAtUtc = null)
    {
        var now = DateTime.UtcNow;
        harness.Context.Set<PendingRegisteration>().Add(
            TestData.PendingRegistration(
                fullName: UserName,
                email: UserEmail,
                normalizedEmail: UserEmail.ToUpperInvariant(),
                passwordHash: harness.PasswordHasher.HashPassword(
                    new User(),
                    Password),
                otpHash: harness.Otp.HashOtp(code),
                createdAtUtc: now.AddHours(-1),
                expiresAtUtc: expiresAtUtc ?? now.AddHours(1),
                otpExpiresAtUtc: otpExpiresAtUtc ?? now.AddMinutes(5),
                otpAttempts: otpAttempts,
                resendCount: resendCount,
                lastOtpSentAtUtc: lastOtpSentAtUtc ?? now.AddMinutes(-10)));
        await harness.Context.SaveChangesAsync(
            TestContext.Current.CancellationToken);
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            UserManager<User> userManager,
            IPasswordHasher<User> passwordHasher,
            OtpService otp,
            RecordingEmailService email,
            TestLogger<PendingRegistrationService> logger,
            PendingRegistrationService service)
        {
            _factory = factory;
            Context = context;
            UserManager = userManager;
            PasswordHasher = passwordHasher;
            Otp = otp;
            Email = email;
            Logger = logger;
            Service = service;
        }

        public ApplicationDbContext Context { get; }

        public UserManager<User> UserManager { get; }

        public IPasswordHasher<User> PasswordHasher { get; }

        public OtpService Otp { get; }

        public RecordingEmailService Email { get; }

        public TestLogger<PendingRegistrationService> Logger { get; }

        public PendingRegistrationService Service { get; }

        public static async Task<TestHarness> CreateAsync(
            PendingRegistrationSettings? settings = null)
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();
            context.Roles.Add(new IdentityRole("User")
            {
                NormalizedName = "USER"
            });
            await context.SaveChangesAsync();

            var userManager = TestUserManagerFactory.Create(context);
            var passwordHasher = new PasswordHasher<User>();
            var resolvedSettings = settings ?? new PendingRegistrationSettings
            {
                OtpHashSecret = Convert.ToBase64String(new byte[32])
            };
            var otp = new OtpService(resolvedSettings);
            var email = new RecordingEmailService();
            var logger = new TestLogger<PendingRegistrationService>();
            var service = new PendingRegistrationService(
                context,
                userManager,
                passwordHasher,
                otp,
                email,
                resolvedSettings,
                logger);

            return new TestHarness(
                factory,
                context,
                userManager,
                passwordHasher,
                otp,
                email,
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
