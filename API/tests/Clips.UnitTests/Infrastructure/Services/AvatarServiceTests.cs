using Clips.Application.Interfaces;
using Clips.Application.Logging;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services.Storage;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.UnitTests.Infrastructure.Services;

public class AvatarServiceTests
{
    private const string UserId = "user-1";
    private const string NewAvatarKey = "avatars/new.png";
    private const string PreviousAvatarKey = "avatars/old.png";
    private const string PresignedUrl =
        "https://signed.example/avatar?X-Amz-Signature=secret-signature";

    [Fact]
    public async Task UploadAvatarAsync_NewAvatar_StoresAvatarWithoutLoggingSecrets()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Storage
            .UploadAsync(
                Arg.Any<Stream>(),
                "avatar.png",
                "image/png",
                "avatars",
                Arg.Any<CancellationToken>())
            .Returns(NewAvatarKey);
        harness.Storage
            .GetPresignedUrlAsync(NewAvatarKey, Arg.Any<CancellationToken>())
            .Returns(PresignedUrl);
        const string fileContents = "avatar-bytes-secret";
        await using var stream = new MemoryStream(
            System.Text.Encoding.UTF8.GetBytes(fileContents));

        var result = await harness.Service.UploadAvatarAsync(
            UserId,
            stream,
            "avatar.png",
            "image/png",
            stream.Length,
            TestContext.Current.CancellationToken);

        result.Should().Be(PresignedUrl);

        var user = await harness.Context.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == UserId, TestContext.Current.CancellationToken);
        user.AvatarKey.Should().Be(NewAvatarKey);

        harness.Logger.Entries.ShouldNotContainSecret(fileContents);
        harness.Logger.Entries.ShouldNotContainSecret(PresignedUrl);
        harness.Logger.Entries.ShouldNotContainSecret("secret-signature");
    }

    [Fact]
    public async Task UploadAvatarAsync_ReplacingAvatar_DeletesPreviousObject()
    {
        await using var harness = await TestHarness.CreateAsync(PreviousAvatarKey);
        harness.Storage
            .UploadAsync(
                Arg.Any<Stream>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(NewAvatarKey);
        harness.Storage
            .GetPresignedUrlAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(PresignedUrl);
        await using var stream = new MemoryStream([1, 2, 3]);

        var result = await harness.Service.UploadAvatarAsync(
            UserId,
            stream,
            "avatar.png",
            "image/png",
            stream.Length,
            TestContext.Current.CancellationToken);

        result.Should().Be(PresignedUrl);
        await harness.Storage.Received(1).DeleteAsync(
            PreviousAvatarKey,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteAvatarAsync_ExistingAvatar_RemovesAvatarAndObject()
    {
        await using var harness = await TestHarness.CreateAsync(PreviousAvatarKey);

        await harness.Service.DeleteAvatarAsync(
            UserId,
            TestContext.Current.CancellationToken);

        var user = await harness.Context.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == UserId, TestContext.Current.CancellationToken);
        user.AvatarKey.Should().BeNull();
        await harness.Storage.Received(1).DeleteAsync(
            PreviousAvatarKey,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteAvatarAsync_StorageFailure_StillClearsAvatarAndLogsWarning()
    {
        await using var harness = await TestHarness.CreateAsync(PreviousAvatarKey);
        harness.Storage
            .DeleteAsync(PreviousAvatarKey, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Storage down.")));

        await harness.Service.DeleteAvatarAsync(
            UserId,
            TestContext.Current.CancellationToken);

        var user = await harness.Context.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == UserId, TestContext.Current.CancellationToken);
        user.AvatarKey.Should().BeNull();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.AvatarStorageCleanupFailed);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["AvatarKey"].Should().Be(PreviousAvatarKey);
        harness.Logger.Entries.ShouldNotContainSecret(PresignedUrl);
    }

    [Fact]
    public async Task GetAvatarUrlAsync_DoesNotLogPresignedUrl()
    {
        await using var harness = await TestHarness.CreateAsync(PreviousAvatarKey);
        harness.Storage
            .GetPresignedUrlAsync(PreviousAvatarKey, Arg.Any<CancellationToken>())
            .Returns(PresignedUrl);

        var result = await harness.Service.GetAvatarUrlAsync(
            PreviousAvatarKey,
            TestContext.Current.CancellationToken);

        result.Should().Be(PresignedUrl);
        harness.Logger.Entries.Should().BeEmpty();
        harness.Logger.Entries.ShouldNotContainSecret(PresignedUrl);
        harness.Logger.Entries.ShouldNotContainSecret("secret-signature");
    }

    [Fact]
    public async Task UploadAvatarAsync_InvalidFile_RejectsBeforeStorage()
    {
        await using var harness = await TestHarness.CreateAsync();
        await using var stream = new MemoryStream([1, 2, 3]);

        Func<Task> act = () => harness.Service.UploadAvatarAsync(
            UserId,
            stream,
            "avatar.gif",
            "image/gif",
            stream.Length,
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentException>();
        await harness.Storage.DidNotReceive().UploadAsync(
            Arg.Any<Stream>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            IFileStorageService storage,
            TestLogger<AvatarService> logger,
            AvatarService service)
        {
            _factory = factory;
            Context = context;
            Storage = storage;
            Logger = logger;
            Service = service;
        }

        public ApplicationDbContext Context { get; }

        public IFileStorageService Storage { get; }

        public TestLogger<AvatarService> Logger { get; }

        public AvatarService Service { get; }

        public static async Task<TestHarness> CreateAsync(string? avatarKey = null)
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();
            UserManager<User> userManager = TestUserManagerFactory.Create(context);
            var user = TestData.User(id: UserId);
            user.AvatarKey = avatarKey;
            context.Users.Add(user);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);

            var storage = Substitute.For<IFileStorageService>();
            var logger = new TestLogger<AvatarService>();
            var service = new AvatarService(
                storage,
                userManager,
                Options.Create(new ImageSettings()),
                logger);

            return new TestHarness(factory, context, storage, logger, service);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            _factory.Dispose();
        }
    }
}
