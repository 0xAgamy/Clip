using Clips.Application.DTOs.Game;
using Clips.Application.Interfaces;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Clips.Infrastructure.Services;
using Clips.IntegrationTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Clips.IntegrationTests.Services;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class GameServiceSearchTests : IntegrationTest
{
    public GameServiceSearchTests(PostgresFixture database) : base(database)
    {
    }

    [Fact]
    public async Task GetGamesAsync_Search_IsCaseInsensitiveAndTrimmed()
    {
        await using var context = CreateContext();
        context.Set<Game>().AddRange(
            IntegrationTestData.Game("Halo Infinite"),
            IntegrationTestData.Game("HALO 2"),
            IntegrationTestData.Game("Destiny 2"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await CreateService(context).GetGamesAsync(
            new GameQuery { Search = "  halo  " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.TotalCount.Should().Be(2);
        result.Data.Items.Select(game => game.Name)
            .Should().BeEquivalentTo(["Halo Infinite", "HALO 2"]);
    }

    [Fact]
    public async Task GetGamesAsync_SearchPercent_MatchesLiteralPercentOnly()
    {
        await using var context = CreateContext();
        context.Set<Game>().AddRange(
            IntegrationTestData.Game("100% Complete"),
            IntegrationTestData.Game("1000 Complete"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await CreateService(context).GetGamesAsync(
            new GameQuery { Search = "%" },
            TestContext.Current.CancellationToken);

        result.Data.Should().NotBeNull();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.Single().Name.Should().Be("100% Complete");
    }

    [Fact]
    public async Task GetGamesAsync_SearchUnderscore_MatchesLiteralUnderscoreOnly()
    {
        await using var context = CreateContext();
        context.Set<Game>().AddRange(
            IntegrationTestData.Game("Half_Life"),
            IntegrationTestData.Game("Half Life"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await CreateService(context).GetGamesAsync(
            new GameQuery { Search = "_" },
            TestContext.Current.CancellationToken);

        result.Data.Should().NotBeNull();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.Single().Name.Should().Be("Half_Life");
    }

    [Fact]
    public async Task GetGamesAsync_SearchBackslash_MatchesLiteralBackslashOnly()
    {
        await using var context = CreateContext();
        context.Set<Game>().AddRange(
            IntegrationTestData.Game(@"Path\Game"),
            IntegrationTestData.Game("PathGame"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await CreateService(context).GetGamesAsync(
            new GameQuery { Search = @"\" },
            TestContext.Current.CancellationToken);

        result.Data.Should().NotBeNull();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.Single().Name.Should().Be(@"Path\Game");
    }

    private static GameService CreateService(ApplicationDbContext context)
    {
        var storage = Substitute.For<IFileStorageService>();
        storage
            .GetPresignedUrlAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(
                $"https://storage.test/{call.Arg<string>()}"));

        return new GameService(
            context,
            storage,
            NullLogger<GameService>.Instance,
            Options.Create(new ImageSettings()));
    }
}
