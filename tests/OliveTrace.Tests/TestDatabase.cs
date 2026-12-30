using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OliveTrace.Core;
using OliveTrace.Postgres;

namespace OliveTrace.Tests;

/// <summary>Marks tests that need PostgreSQL. They run in the GitHub workflow, or locally after setting the variable.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (TestDatabase.Server is null)
        {
            Skip = $"Set {TestDatabase.Variable} to the connection string of a PostgreSQL server to run this test.";
        }
    }
}

/// <summary>An empty database of its own for one test. It is dropped afterwards.</summary>
public sealed class TestDatabase : IAsyncDisposable
{
    public const string Variable = "OLIVETRACE_TEST_SERVER";

    private readonly string name = $"olivetrace_test_{Guid.NewGuid():N}";

    private TestDatabase() =>
        Connection = new NpgsqlConnectionStringBuilder(Server) { Database = name, Pooling = false }.ConnectionString;

    public static string? Server { get; } = Environment.GetEnvironmentVariable(Variable);

    public string Connection { get; }

    public static async Task<TestDatabase> CreateAsync()
    {
        var database = new TestDatabase();
        await RunAsync(Server!, $"create database {database.name}");
        return database;
    }

    /// <summary>A store as the app uses it, after the first start.</summary>
    public async Task<IEventStore> CreateStoreAsync()
    {
        var services = new ServiceCollection().AddPostgresEventStore(Connection).BuildServiceProvider();
        await services.GetRequiredService<PostgresDatabase>().PrepareAsync();
        return services.GetRequiredService<IEventStore>();
    }

    public Task RunAsync(string sql) => RunAsync(Connection, sql);

    public async ValueTask DisposeAsync() => await RunAsync(Server!, $"drop database {name} with (force)");

    private static async Task RunAsync(string connection, string sql)
    {
        await using var source = NpgsqlDataSource.Create(connection);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}
