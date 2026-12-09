using Clips.Application.DTOs.Game;
using Clips.Application.Interfaces;
using Clips.Application.models;
using Clips.Application.Settings;
using Clips.Domain.Models;
using Clips.Infrastructure.Services;
using Clips.IntegrationTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;

namespace Clips.IntegrationTests.Persistence;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PostgresConstraintTests : IntegrationTest
{
    public PostgresConstraintTests(PostgresFixture database) : base(database)
    {
    }

    [Fact]
    public async Task Game_DuplicateNormalizedName_ThrowsUniqueViolation()
    {
        await using var context = CreateContext();
        context.Set<Game>().AddRange(
            IntegrationTestData.Game("Halo"),
            IntegrationTestData.Game("HALO"));

        var act = () => context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var exception = await act.Should().ThrowAsync<DbUpdateException>();
        var postgresException = exception.Which.InnerException
            .Should().BeOfType<PostgresException>().Subject;

        postgresException.SqlState.Should().Be(
            PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.Should().Be(
            "IX_Games_NormalizedName");
    }

    [Fact]
    public async Task Video_DuplicatePublicId_ThrowsUniqueViolation()
    {
        await using var context = CreateContext();
        context.Users.Add(IntegrationTestData.User());

        var publicId = Guid.NewGuid();
        context.Set<Video>().AddRange(
            IntegrationTestData.Video(publicId: publicId),
            IntegrationTestData.Video(publicId: publicId));

        var act = () => context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var exception = await act.Should().ThrowAsync<DbUpdateException>();
        var postgresException = exception.Which.InnerException
            .Should().BeOfType<PostgresException>().Subject;

        postgresException.SqlState.Should().Be(
            PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.Should().Be(
            "IX_Videos_PublicId");
    }

    [Fact]
    public async Task Video_MissingUser_ThrowsForeignKeyViolation()
    {
        await using var context = CreateContext();
        context.Set<Video>().Add(IntegrationTestData.Video(userId: "missing-user"));

        var act = () => context.SaveChangesAsync(
            TestContext.Current.CancellationToken);

        var exception = await act.Should().ThrowAsync<DbUpdateException>();
        var postgresException = exception.Which.InnerException
            .Should().BeOfType<PostgresException>().Subject;

        postgresException.SqlState.Should().Be(
            PostgresErrorCodes.ForeignKeyViolation);
        postgresException.ConstraintName.Should().Be(
            "FK_Videos_AspNetUsers_UserId");
    }

    [Fact]
    public async Task GameService_CreateAsync_DuplicateNormalizedName_ReturnsConflict()
    {
        await using var context = CreateContext();
        context.Set<Game>().Add(IntegrationTestData.Game("Halo"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var service = new GameService(
            context,
            Substitute.For<IFileStorageService>(),
            NullLogger<GameService>.Instance,
            Options.Create(new ImageSettings()));

        var result = await service.CreateAsync(
            new CreateGameDto { Name = " halo " },
            TestContext.Current.CancellationToken);

        result.Success.Should().BeFalse();
        result.ErrorType.Should().Be(ApiErrorType.Conflict);
        result.Message.Should().Contain("already exists");
    }
}
