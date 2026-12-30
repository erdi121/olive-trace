using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OliveTrace.Core;

namespace OliveTrace.Postgres;

/// <summary>Creates the table on the first start.</summary>
public sealed class PostgresDatabase(IDbContextFactory<EventsDbContext> contexts)
{
    public async Task PrepareAsync(CancellationToken cancellation = default)
    {
        await using var file = typeof(PostgresDatabase).Assembly.GetManifestResourceStream("schema.sql")
            ?? throw new InvalidOperationException("The database schema is missing from the app.");
        using var reader = new StreamReader(file);
        var schema = await reader.ReadToEndAsync(cancellation);

        await using var db = await contexts.CreateDbContextAsync(cancellation);
        await db.Database.ExecuteSqlRawAsync(schema, cancellation);
    }
}

public static class PostgresServices
{
    public static IServiceCollection AddPostgresEventStore(this IServiceCollection services, string connection) => services
        .AddDbContextFactory<EventsDbContext>(options => options.UseNpgsql(connection))
        .AddSingleton<PostgresDatabase>()
        .AddSingleton<IEventStore, PostgresEventStore>();
}
