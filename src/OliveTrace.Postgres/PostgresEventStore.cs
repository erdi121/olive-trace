using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OliveTrace.Core;

namespace OliveTrace.Postgres;

/// <summary>Keeps events in PostgreSQL. Several instances of the app can share one database.</summary>
public sealed class PostgresEventStore(IDbContextFactory<EventsDbContext> contexts) : IEventStore
{
    public async IAsyncEnumerable<StoredEvent> ReadAsync(
        long afterSequence,
        int limit = int.MaxValue,
        [EnumeratorCancellation] CancellationToken cancellation = default)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellation);
        var events = db.Events
            .AsNoTracking()
            .Where(stored => stored.Sequence > afterSequence)
            .OrderBy(stored => stored.Sequence)
            .Take(limit)
            .AsAsyncEnumerable();
        await foreach (var stored in events.WithCancellation(cancellation))
        {
            yield return stored;
        }
    }

    public async Task<bool> TryAppendAsync(IReadOnlyList<StoredEvent> added, CancellationToken cancellation = default)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellation);
        db.Events.AddRange(added);
        try
        {
            // One call is one transaction, so either all events are kept or none.
            await db.SaveChangesAsync(cancellation);
            return true;
        }
        catch (DbUpdateException problem)
            when (problem.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another instance used this sequence number first.
            return false;
        }
    }
}
