using Clips.IntegrationTests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Clips.IntegrationTests.Persistence;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MigrationTests : IntegrationTest
{
    public MigrationTests(PostgresFixture database) : base(database)
    {
    }

    [Fact]
    public async Task Database_AppliesAllMigrations()
    {
        await using var context = CreateContext();

        var applied = await context.Database.GetAppliedMigrationsAsync(
            TestContext.Current.CancellationToken);
        var pending = await context.Database.GetPendingMigrationsAsync(
            TestContext.Current.CancellationToken);

        applied.Should().Contain("20261202103558_AddGameCatalog");
        pending.Should().BeEmpty();
    }

    [Fact]
    public async Task Schema_CreatesCatalogTablesAndPostgresConstraints()
    {
        var tables = await QueryStringsAsync(
            """
            SELECT table_name
            FROM information_schema.tables
            WHERE table_schema = 'public'
            """);

        tables.Should().Contain(
        [
            "AspNetUsers",
            "Games",
            "RefreshTokens",
            "Tags",
            "VideoTags",
            "Videos",
            "__EFMigrationsHistory"
        ]);

        var indexes = await QueryStringsAsync(
            """
            SELECT indexname
            FROM pg_indexes
            WHERE schemaname = 'public'
            """);

        indexes.Should().Contain(
        [
            "IX_Games_NormalizedName",
            "IX_Videos_PublicId",
            "IX_Videos_StorageKey"
        ]);

        var constraints = await QueryStringsAsync(
            """
            SELECT constraint_name
            FROM information_schema.table_constraints
            WHERE constraint_schema = 'public'
            """);

        constraints.Should().Contain("FK_Videos_AspNetUsers_UserId");
    }

    private async Task<List<string>> QueryStringsAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(
            TestContext.Current.CancellationToken);

        var values = new List<string>();

        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }
}
