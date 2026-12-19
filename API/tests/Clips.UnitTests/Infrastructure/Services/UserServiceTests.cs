using Clips.Application.DTOs.Users;
using Clips.Application.Settings;
using Clips.Application.models;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services;
using Clips.Infrastructure.Services.Authentication;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.UnitTests.Infrastructure.Services;

public class UserServiceTests
{
    private const string UserId = "user-1";
    private const string CurrentPassword = "Current1!";
    private const string NewPassword = "NewPass1!";
    private const string PresignedUrl = "https://signed.example/avatar";
    private static readonly DateTime T0 = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GetProfileAsync_WithAvatar_ReturnsProfileWithImageUrl()
    {
        await using var harness = await TestHarness.CreateAsync(avatarKey: "avatars/old.png");

        var result = await harness.Service.GetProfileAsync(
            UserId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.UserId.Should().Be(UserId);
        result.Data.Email.Should().Be("user@example.com");
        result.Data.Bio.Should().Be("Old bio");
        result.Data.ProfileImageUrl.Should().Be(PresignedUrl);
    }

    [Fact]
    public async Task GetProfileAsync_WithoutAvatar_ProfileImageUrlIsNull()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.GetProfileAsync(
            UserId,
            TestContext.Current.CancellationToken);

        result.Data!.ProfileImageUrl.Should().BeNull();
    }

    [Fact]
    public async Task GetProfileAsync_IncludesFollowerAndFollowingCounts()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Users.Add(
            TestData.User(id: "user-2", email: "other@example.com"));
        harness.Context.Set<Follow>().AddRange(
            TestData.Follow(followerId: "user-2", followingId: UserId),
            TestData.Follow(followerId: UserId, followingId: "user-2"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetProfileAsync(
            UserId,
            TestContext.Current.CancellationToken);

        result.Data!.FollowerCount.Should().Be(1);
        result.Data.FollowingCount.Should().Be(1);
    }

    [Fact]
    public async Task GetProfileAsync_UnknownUser_ReturnsNotFound()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.GetProfileAsync(
            "missing-user",
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.NotFound);
    }

    [Fact]
    public async Task UpdateProfileAsync_TrimsAndPersists()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.UpdateProfileAsync(
            UserId,
            new UpdateUserProfileDto
            {
                DisplayName = "  Ada Lovelace  ",
                Bio = "  Computing pioneer  "
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.DisplayName.Should().Be("Ada Lovelace");
        result.Data.Bio.Should().Be("Computing pioneer");

        var persisted = await ReloadUserAsync(harness);
        persisted.DisplayName.Should().Be("Ada Lovelace");
        persisted.Bio.Should().Be("Computing pioneer");
    }

    [Fact]
    public async Task UpdateProfileAsync_EmptyBio_StoredAsNull()
    {
        await using var harness = await TestHarness.CreateAsync(avatarKey: "avatars/old.png");

        var result = await harness.Service.UpdateProfileAsync(
            UserId,
            new UpdateUserProfileDto { DisplayName = "Ada", Bio = "   " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Bio.Should().BeNull();
        (await ReloadUserAsync(harness)).Bio.Should().BeNull();
    }

    [Theory]
    [InlineData("   ", "bio")]
    [InlineData("", "bio")]
    public async Task UpdateProfileAsync_InvalidDisplayName_ReturnsValidation(
        string displayName, string bio)
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.UpdateProfileAsync(
            UserId,
            new UpdateUserProfileDto { DisplayName = displayName, Bio = bio },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Validation);
    }

    [Fact]
    public async Task UpdateProfileAsync_TooLongDisplayName_ReturnsValidation()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.UpdateProfileAsync(
            UserId,
            new UpdateUserProfileDto { DisplayName = new string('a', 51) },
            TestContext.Current.CancellationToken);

        result.ErrorType.Should().Be(ApiErrorType.Validation);
    }

    [Fact]
    public async Task UpdateProfileAsync_TooLongBio_ReturnsValidation()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.UpdateProfileAsync(
            UserId,
            new UpdateUserProfileDto
            {
                DisplayName = "Ada",
                Bio = new string('b', 501)
            },
            TestContext.Current.CancellationToken);

        result.ErrorType.Should().Be(ApiErrorType.Validation);
    }

    [Fact]
    public async Task UploadAvatarAsync_Success_ReturnsRefreshedProfile()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.SimulateAvatarUpload();

        await using var stream = new MemoryStream([1, 2, 3]);
        var result = await harness.Service.UploadAvatarAsync(
            UserId,
            stream,
            "avatar.png",
            "image/png",
            stream.Length,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.ProfileImageUrl.Should().Be(PresignedUrl);
        (await ReloadUserAsync(harness)).AvatarKey.Should().Be("avatars/new.png");
    }

    [Fact]
    public async Task UploadAvatarAsync_InvalidFile_ReturnsValidation()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.AvatarService
            .UploadAvatarAsync(
                Arg.Any<string>(),
                Arg.Any<Stream>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<long>(),
                Arg.Any<CancellationToken>())
            .Returns<Task<string>>(_ => throw new ArgumentException(
                "The avatar file must not exceed 5 MB."));

        await using var stream = new MemoryStream([1]);
        var result = await harness.Service.UploadAvatarAsync(
            UserId,
            stream,
            "avatar.gif",
            "image/gif",
            1,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Validation);
        result.Message.Should().Contain("5 MB");
    }

    [Fact]
    public async Task UploadAvatarAsync_UnknownUser_ReturnsNotFoundWithoutCallingStorage()
    {
        await using var harness = await TestHarness.CreateAsync();

        await using var stream = new MemoryStream([1]);
        var result = await harness.Service.UploadAvatarAsync(
            "missing-user",
            stream,
            "avatar.png",
            "image/png",
            1,
            TestContext.Current.CancellationToken);

        result.ErrorType.Should().Be(ApiErrorType.NotFound);
        await harness.AvatarService
            .DidNotReceive()
            .UploadAvatarAsync(
                Arg.Any<string>(),
                Arg.Any<Stream>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<long>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteAvatarAsync_Success_ReturnsProfileWithoutImage()
    {
        await using var harness = await TestHarness.CreateAsync(avatarKey: "avatars/old.png");
        harness.SimulateAvatarDelete();

        var result = await harness.Service.DeleteAvatarAsync(
            UserId,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.ProfileImageUrl.Should().BeNull();
        (await ReloadUserAsync(harness)).AvatarKey.Should().BeNull();
    }

    [Fact]
    public async Task DeleteAvatarAsync_UnknownUser_ReturnsNotFound()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.DeleteAvatarAsync(
            "missing-user",
            TestContext.Current.CancellationToken);

        result.ErrorType.Should().Be(ApiErrorType.NotFound);
    }

    [Fact]
    public async Task ChangePasswordAsync_WrongCurrentPassword_ReturnsValidation()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.ChangePasswordAsync(
            UserId,
            "device-a",
            new ChangePasswordDto
            {
                CurrentPassword = "Wrong1!",
                NewPassword = NewPassword
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Validation);
    }

    [Fact]
    public async Task ChangePasswordAsync_WeakNewPassword_ReturnsValidation()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.ChangePasswordAsync(
            UserId,
            "device-a",
            new ChangePasswordDto
            {
                CurrentPassword = CurrentPassword,
                NewPassword = "short"
            },
            TestContext.Current.CancellationToken);

        result.ErrorType.Should().Be(ApiErrorType.Validation);
    }

    [Fact]
    public async Task ChangePasswordAsync_Success_RevokesOtherSessionsOnly()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedSessionAsync(harness, deviceId: "device-a", tokenIndex: 1, createdAt: T0);
        await SeedSessionAsync(
            harness, deviceId: "device-b", tokenIndex: 2, createdAt: T0.AddMinutes(1));

        var result = await harness.Service.ChangePasswordAsync(
            UserId,
            "device-a",
            new ChangePasswordDto
            {
                CurrentPassword = CurrentPassword,
                NewPassword = NewPassword
            },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        harness.Context.ChangeTracker.Clear();
        var tokens = await harness.Context.Set<RefreshToken>()
            .AsNoTracking()
            .OrderBy(token => token.DeviceId)
            .ToListAsync(TestContext.Current.CancellationToken);
        tokens.Single(token => token.DeviceId == "device-a")
            .RevokedAtUtc.Should().BeNull();
        tokens.Single(token => token.DeviceId == "device-b")
            .RevokedAtUtc.Should().NotBeNull();

        var user = await harness.UserManager.FindByIdAsync(UserId);
        (await harness.UserManager.CheckPasswordAsync(user!, NewPassword)).Should().BeTrue();
        (await harness.UserManager.CheckPasswordAsync(user!, CurrentPassword)).Should().BeFalse();
    }

    [Fact]
    public async Task GetSessionsAsync_ListsActiveDevicesLatestFirstWithCurrentFlag()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedSessionAsync(harness, deviceId: "device-a", tokenIndex: 1, createdAt: T0);
        await SeedSessionAsync(
            harness, deviceId: "device-b", tokenIndex: 2, createdAt: T0.AddMinutes(5));
        await SeedSessionAsync(
            harness,
            deviceId: "device-expired",
            tokenIndex: 3,
            createdAt: T0.AddMinutes(9),
            expiresAtUtc: T0.AddMinutes(10));
        await SeedSessionAsync(
            harness,
            deviceId: "device-revoked",
            tokenIndex: 4,
            createdAt: T0.AddMinutes(12),
            revokedAtUtc: T0.AddMinutes(13));

        var result = await harness.Service.GetSessionsAsync(
            UserId,
            "device-a",
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Select(session => session.DeviceId)
            .Should().Equal("device-b", "device-a");
        result.Data!.Single(session => session.DeviceId == "device-a")
            .IsCurrent.Should().BeTrue();
        result.Data.Single(session => session.DeviceId == "device-b")
            .IsCurrent.Should().BeFalse();
    }

    [Fact]
    public async Task RevokeSessionAsync_RevokesDeviceTokens()
    {
        await using var harness = await TestHarness.CreateAsync();
        await SeedSessionAsync(harness, deviceId: "device-b", tokenIndex: 5, createdAt: T0);

        var result = await harness.Service.RevokeSessionAsync(
            UserId,
            "device-b",
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        harness.Context.ChangeTracker.Clear();
        var token = await harness.Context.Set<RefreshToken>()
            .AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        token.RevokedAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task RevokeSessionAsync_UnknownDevice_StillSucceeds()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.RevokeSessionAsync(
            UserId,
            "no-such-device",
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
    }

    private static async Task SeedSessionAsync(
        TestHarness harness,
        string deviceId,
        int tokenIndex,
        DateTime createdAt,
        DateTime? expiresAtUtc = null,
        DateTime? revokedAtUtc = null)
    {
        harness.Context.Set<RefreshToken>().Add(TestData.RefreshToken(
            id: Guid.Parse($"00000000-0000-0000-0000-{tokenIndex:x12}"),
            userId: UserId,
            tokenHash: $"token-hash-{tokenIndex}",
            deviceId: deviceId,
            createdAtUtc: createdAt,
            expiresAtUtc: expiresAtUtc ?? DateTime.UtcNow.AddDays(7),
            revokedAtUtc: revokedAtUtc));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<User> ReloadUserAsync(TestHarness harness)
    {
        harness.Context.ChangeTracker.Clear();

        return await harness.Context.Users
            .AsNoTracking()
            .SingleAsync(user => user.Id == UserId, TestContext.Current.CancellationToken);
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            UserService service,
            Clips.Application.Interfaces.Storage.IAvatarService avatarService,
            Microsoft.AspNetCore.Identity.UserManager<User> userManager)
        {
            _factory = factory;
            Context = context;
            Service = service;
            AvatarService = avatarService;
            UserManager = userManager;
        }

        public ApplicationDbContext Context { get; }
        public UserService Service { get; }
        public Clips.Application.Interfaces.Storage.IAvatarService AvatarService { get; }
        public Microsoft.AspNetCore.Identity.UserManager<User> UserManager { get; }

        public static async Task<TestHarness> CreateAsync(string? avatarKey = null)
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();
            var user = TestData.User(id: UserId, password: CurrentPassword);
            user.AvatarKey = avatarKey;
            user.Bio = "Old bio";
            context.Users.Add(user);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);

            var userManager = TestUserManagerFactory.Create(context);

            var avatarService = Substitute.For<Clips.Application.Interfaces.Storage.IAvatarService>();
            avatarService
                .GetAvatarUrlAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(PresignedUrl);

            var refreshTokenService = new RefreshTokenService(
                context,
                Options.Create(new jwtSettings()),
                new AuthSettings(),
                new TestLogger<RefreshTokenService>());

            var service = new UserService(
                context,
                userManager,
                avatarService,
                refreshTokenService,
                new TestLogger<UserService>());

            return new TestHarness(factory, context, service, avatarService, userManager);
        }

        public void SimulateAvatarUpload()
        {
            AvatarService
                .UploadAvatarAsync(
                    Arg.Any<string>(),
                    Arg.Any<Stream>(),
                    Arg.Any<string>(),
                    Arg.Any<string>(),
                    Arg.Any<long>(),
                    Arg.Any<CancellationToken>())
                .Returns(async _ =>
                {
                    var user = await Context.Users.SingleAsync(
                        item => item.Id == UserId,
                        TestContext.Current.CancellationToken);
                    user.AvatarKey = "avatars/new.png";
                    await Context.SaveChangesAsync(TestContext.Current.CancellationToken);

                    return PresignedUrl;
                });
        }

        public void SimulateAvatarDelete()
        {
            AvatarService
                .DeleteAvatarAsync(
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>())
                .Returns(async _ =>
                {
                    var user = await Context.Users.SingleAsync(
                        item => item.Id == UserId,
                        TestContext.Current.CancellationToken);
                    user.AvatarKey = null;
                    await Context.SaveChangesAsync(TestContext.Current.CancellationToken);
                });
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            _factory.Dispose();
        }
    }
}
