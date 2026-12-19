using Clips.Application.DTOs.Video;
using Clips.Application.Interfaces;
using Clips.Application.Settings;
using Clips.Domain.Enums;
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
public sealed class VideoServiceSearchTests : IntegrationTest
{
    public VideoServiceSearchTests(PostgresFixture database) : base(database)
    {
    }

    [Fact]
    public async Task GetFeedAsync_SearchTitle_IsCaseInsensitive()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());
        context.Set<Video>().AddRange(
            IntegrationTestData.Video(
                title: "Sunset Drive",
                createdAt: DateTime.UtcNow.AddMinutes(-2)),
            IntegrationTestData.Video(
                title: "SUNSET Boulevard",
                createdAt: DateTime.UtcNow.AddMinutes(-1)),
            IntegrationTestData.Video(title: "Night Drive"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await CreateService(context).GetFeedAsync(
            new VideoQuery { Search = "sunset" },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.TotalCount.Should().Be(2);
        result.Data.Items.Select(video => video.Title)
            .Should().BeEquivalentTo(["Sunset Drive", "SUNSET Boulevard"]);
    }

    [Fact]
    public async Task GetFeedAsync_FilterByTag_IsCaseInsensitiveExactMatch()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());
        context.Set<Video>().AddRange(
            IntegrationTestData.Video(
                title: "Travel Vlog",
                tags: ["Travel"]),
            IntegrationTestData.Video(
                title: "Travel Shorts",
                tags: ["Travel Vlogs"]),
            IntegrationTestData.Video(
                title: "Music Video",
                tags: ["Music"]));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await CreateService(context).GetFeedAsync(
            new VideoQuery { Tag = "tRaVeL" },
            TestContext.Current.CancellationToken);

        result.Data.Should().NotBeNull();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.Single().Title.Should().Be("Travel Vlog");
    }

    [Fact]
    public async Task GetFeedAsync_Search_ExcludesPrivateDeletedAndNonReadyVideos()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());
        context.Set<Video>().AddRange(
            IntegrationTestData.Video(title: "Sunset Public"),
            IntegrationTestData.Video(
                title: "Sunset Private",
                visibility: VideoVisibility.Private),
            IntegrationTestData.Video(
                title: "Sunset Deleted",
                deletedAt: DateTime.UtcNow),
            IntegrationTestData.Video(
                title: "Sunset Pending",
                status: VideoStatus.PendingUpload));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await CreateService(context).GetFeedAsync(
            new VideoQuery { Search = "Sunset" },
            TestContext.Current.CancellationToken);

        result.Data.Should().NotBeNull();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.Single().Title.Should().Be("Sunset Public");
    }

    private static VideoService CreateService(ApplicationDbContext context)
    {
        var storage = Substitute.For<IFileStorageService>();
        storage
            .GetPresignedUrlAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(
                $"https://storage.test/{call.Arg<string>()}"));

        return new VideoService(
            context,
            storage,
            Substitute.For<Clips.Application.Interfaces.INotificationService>(),
            NullLogger<VideoService>.Instance,
            Options.Create(new VideoSettings()));
    }
}
