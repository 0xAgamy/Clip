using Clips.Application.DTOs.Game;
using Clips.Application.Interfaces;
using Clips.Application.Logging;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services;
using Clips.UnitTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.UnitTests.Infrastructure.Services;

public class GameServiceTests
{
    [Fact]
    public async Task GetGamesAsync_PaginationAndSorting_ReturnsRequestedPage()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.AddRange(
            TestData.Game(id: 1, name: "Gamma"),
            TestData.Game(id: 2, name: "Alpha"),
            TestData.Game(id: 3, name: "Beta"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetGamesAsync(
            new GameQuery { Page = 1, PageSize = 2 },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.TotalCount.Should().Be(3);
        result.Data.Page.Should().Be(1);
        result.Data.PageSize.Should().Be(2);
        result.Data.Items.Select(game => game.Name).Should().Equal("Alpha", "Beta");
    }

    [Fact]
    public async Task CreateAsync_NewName_CreatesGameAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();

        var result = await harness.Service.CreateAsync(
            new CreateGameDto { Name = "  Halo  " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Name.Should().Be("Halo");

        var game = await harness.Context.Set<Game>()
            .SingleAsync(TestContext.Current.CancellationToken);
        game.NormalizedName.Should().Be("HALO");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameCreated);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["GameId"].Should().Be(game.Id);
        entry.State["GameName"].Should().Be("Halo");
    }

    [Fact]
    public async Task CreateAsync_DuplicateNormalizedName_ReturnsConflictAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(TestData.Game(id: 1, name: "Test Game"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.CreateAsync(
            new CreateGameDto { Name = " test game " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("already exists");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameChangeRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["Reason"].Should().Be("DuplicateName");
    }

    [Fact]
    public async Task UpdateAsync_DuplicateNormalizedName_ReturnsConflictAndKeepsGame()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.AddRange(
            TestData.Game(id: 1, name: "Alpha"),
            TestData.Game(id: 2, name: "Beta"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UpdateAsync(
            1,
            new UpdateGameDto { Name = " beta " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("already exists");

        var game = await harness.Context.Set<Game>()
            .AsNoTracking()
            .SingleAsync(item => item.Id == 1, TestContext.Current.CancellationToken);
        game.Name.Should().Be("Alpha");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameChangeRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["GameId"].Should().Be(1);
        entry.State["Reason"].Should().Be("DuplicateName");
    }

    [Fact]
    public async Task UpdateAsync_NewName_UpdatesGameAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(TestData.Game(id: 1, name: "Alpha"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UpdateAsync(
            1,
            new UpdateGameDto { Name = "Delta" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Name.Should().Be("Delta");

        var game = await harness.Context.Set<Game>()
            .AsNoTracking()
            .SingleAsync(item => item.Id == 1, TestContext.Current.CancellationToken);
        game.NormalizedName.Should().Be("DELTA");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameUpdated);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["GameId"].Should().Be(1);
        entry.State["GameName"].Should().Be("Delta");
    }

    [Fact]
    public async Task UpdateCoverAsync_NewCover_UploadsAndUpdatesCoverKey()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(TestData.Game(id: 1, name: "Alpha"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        harness.Storage
            .UploadAsync(
                Arg.Any<Stream>(),
                "cover.png",
                "image/png",
                "games",
                Arg.Any<CancellationToken>())
            .Returns("games/new-cover.png");

        var result = await harness.Service.UpdateCoverAsync(
            1,
            new MemoryStream([1, 2, 3]),
            "cover.png",
            "image/png",
            3,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.CoverUrl.Should().Be("https://storage.test/games/new-cover.png");

        var game = await harness.Context.Set<Game>()
            .AsNoTracking()
            .SingleAsync(item => item.Id == 1, TestContext.Current.CancellationToken);
        game.CoverKey.Should().Be("games/new-cover.png");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameCoverUpdated);
        entry.State["GameId"].Should().Be(1);
        entry.State["GameName"].Should().Be("Alpha");
    }

    [Fact]
    public async Task UpdateCoverAsync_ReplacingCover_DeletesPreviousObject()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Game(id: 1, name: "Alpha", coverKey: "games/old-cover.png"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        harness.Storage
            .UploadAsync(
                Arg.Any<Stream>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns("games/new-cover.png");

        var result = await harness.Service.UpdateCoverAsync(
            1,
            new MemoryStream([1, 2, 3]),
            "cover.png",
            "image/png",
            3,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        await harness.Storage.Received(1).DeleteAsync(
            "games/old-cover.png",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCoverAsync_CleanupFailure_StillSucceedsAndLogsWarning()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Game(id: 1, name: "Alpha", coverKey: "games/old-cover.png"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        harness.Storage
            .UploadAsync(
                Arg.Any<Stream>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns("games/new-cover.png");
        harness.Storage
            .DeleteAsync("games/old-cover.png", Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Storage down.")));

        var result = await harness.Service.UpdateCoverAsync(
            1,
            new MemoryStream([1, 2, 3]),
            "cover.png",
            "image/png",
            3,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        var game = await harness.Context.Set<Game>()
            .AsNoTracking()
            .SingleAsync(item => item.Id == 1, TestContext.Current.CancellationToken);
        game.CoverKey.Should().Be("games/new-cover.png");

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameCoverCleanupFailed);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["CoverKey"].Should().Be("games/old-cover.png");
        entry.State["GameId"].Should().Be(1);
    }

    [Fact]
    public async Task UpdateCoverAsync_InvalidCover_ReturnsValidationFailureAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(TestData.Game(id: 1, name: "Alpha"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.UpdateCoverAsync(
            1,
            new MemoryStream([1, 2, 3]),
            "cover.gif",
            "image/gif",
            3,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Validation);
        await harness.Storage.DidNotReceive().UploadAsync(
            Arg.Any<Stream>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameChangeRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["GameId"].Should().Be(1);
        entry.State["Reason"].Should().Be("InvalidCover");
    }

    [Fact]
    public async Task DeleteCoverAsync_ExistingCover_RemovesCoverAndDeletesObject()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Game(id: 1, name: "Alpha", coverKey: "games/cover.png"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.DeleteCoverAsync(
            1,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        var game = await harness.Context.Set<Game>()
            .AsNoTracking()
            .SingleAsync(item => item.Id == 1, TestContext.Current.CancellationToken);
        game.CoverKey.Should().BeNull();
        await harness.Storage.Received(1).DeleteAsync(
            "games/cover.png",
            Arg.Any<CancellationToken>());

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameCoverRemoved);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["GameId"].Should().Be(1);
    }

    [Fact]
    public async Task DeleteAsync_GameHasVideos_ReturnsConflictAndLogs()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Users.Add(TestData.User(id: "user-1"));
        harness.Context.AddRange(
            TestData.Game(id: 1, name: "Alpha"),
            TestData.Video(id: 1, userId: "user-1", gameId: 1));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.DeleteAsync(
            1,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Conflict);

        var game = await harness.Context.Set<Game>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == 1, TestContext.Current.CancellationToken);
        game.Should().NotBeNull();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameChangeRejected);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["GameId"].Should().Be(1);
        entry.State["Reason"].Should().Be("HasVideos");
    }

    [Fact]
    public async Task DeleteAsync_GameWithoutVideos_DeletesGameAndCover()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Game(id: 1, name: "Alpha", coverKey: "games/cover.png"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.DeleteAsync(
            1,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        var game = await harness.Context.Set<Game>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == 1, TestContext.Current.CancellationToken);
        game.Should().BeNull();
        await harness.Storage.Received(1).DeleteAsync(
            "games/cover.png",
            Arg.Any<CancellationToken>());

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameDeleted);
        entry.Level.Should().Be(LogLevel.Information);
        entry.State["GameId"].Should().Be(1);
        entry.State["GameName"].Should().Be("Alpha");
    }

    [Fact]
    public async Task DeleteAsync_CleanupFailure_StillDeletesGameAndLogsWarning()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Game(id: 1, name: "Alpha", coverKey: "games/cover.png"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        harness.Storage
            .DeleteAsync("games/cover.png", Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Storage down.")));

        var result = await harness.Service.DeleteAsync(
            1,
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();

        var game = await harness.Context.Set<Game>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == 1, TestContext.Current.CancellationToken);
        game.Should().BeNull();

        var entry = harness.Logger.Entries.Single(
            log => log.EventId.Id == LogEvents.GameCoverCleanupFailed);
        entry.Level.Should().Be(LogLevel.Warning);
        entry.State["CoverKey"].Should().Be("games/cover.png");
    }

    [Fact]
    public async Task GetGamesAsync_WithCovers_DoesNotLogPresignedUrls()
    {
        await using var harness = await TestHarness.CreateAsync();
        harness.Context.Add(
            TestData.Game(id: 1, name: "Alpha", coverKey: "games/cover.png"));
        await harness.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await harness.Service.GetGamesAsync(
            new GameQuery(),
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data!.Items.Single().CoverUrl.Should().Be(
            "https://storage.test/games/cover.png");
        harness.Logger.Entries.ShouldNotContainSecret("https://storage.test/");
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly TestDbContextFactory _factory;

        private TestHarness(
            TestDbContextFactory factory,
            ApplicationDbContext context,
            IFileStorageService storage,
            TestLogger<GameService> logger)
        {
            _factory = factory;
            Context = context;
            Storage = storage;
            Logger = logger;
            Service = new GameService(
                context,
                storage,
                logger,
                Options.Create(new ImageSettings()));
        }

        public ApplicationDbContext Context { get; }

        public IFileStorageService Storage { get; }

        public TestLogger<GameService> Logger { get; }

        public GameService Service { get; }

        public static Task<TestHarness> CreateAsync()
        {
            var factory = new TestDbContextFactory();
            var context = factory.CreateContext();
            var storage = Substitute.For<IFileStorageService>();
            storage
                .GetPresignedUrlAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => Task.FromResult(
                    $"https://storage.test/{call.Arg<string>()}"));

            return Task.FromResult(
                new TestHarness(factory, context, storage, new TestLogger<GameService>()));
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            _factory.Dispose();
        }
    }
}
