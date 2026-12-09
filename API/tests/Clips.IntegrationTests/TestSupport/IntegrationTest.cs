using Clips.Infrastructure.Persistence;

namespace Clips.IntegrationTests.TestSupport;

public abstract class IntegrationTest : IAsyncLifetime
{
    protected IntegrationTest(PostgresFixture database)
    {
        Database = database;
    }

    protected PostgresFixture Database { get; }

    public async ValueTask InitializeAsync()
    {
        await Database.ResetAsync();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    protected ApplicationDbContext CreateContext()
    {
        return Database.CreateContext();
    }
}
