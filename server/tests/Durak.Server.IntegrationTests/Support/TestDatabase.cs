using Npgsql;
using Testcontainers.PostgreSql;

namespace Durak.Server.IntegrationTests.Support;

internal static class TestDatabase
{
    private static readonly Lazy<string> Container = new(() => Task.Run(StartAsync).GetAwaiter().GetResult());

    public static string NewConnection()
    {
        return new NpgsqlConnectionStringBuilder(Container.Value) { Database = $"test_{Guid.NewGuid():N}" }.ConnectionString;
    }

    // Testcontainers removes the container once the test process is gone.
    private static async Task<string> StartAsync()
    {
        var container = new PostgreSqlBuilder("postgres:18-alpine").WithCommand("-c", "fsync=off", "-c", "max_connections=500").Build();
        await container.StartAsync();
        return container.GetConnectionString();
    }
}
