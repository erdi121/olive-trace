namespace OliveTrace.Core;

/// <summary>The result of checking the event chain.</summary>
public sealed record ChainCheck(long Checked, long? FirstBrokenEvent)
{
    public bool IsIntact => FirstBrokenEvent is null;
}

/// <summary>
/// Holds the current state of the estate and records what happens. Every change goes through here:
/// a rule check, then the event store, then the new state.
/// </summary>
public sealed class Ledger(IEventStore store, TimeProvider clock) : IDisposable
{
    private const int Attempts = 3;

    private readonly SemaphoreSlim gate = new(1, 1);
    private volatile Position current = new(Estate.Empty, 0, StoredEvent.Start, DateTimeOffset.MinValue);

    /// <summary>The state after the last event. Safe to read from any thread, because it never changes.</summary>
    public Estate Estate => current.Estate;

    public long LastSequence => current.Sequence;

    public DateTimeOffset LastRecordedAt => current.RecordedAt;

    /// <summary>Reads events that this instance has not seen yet.</summary>
    public async Task CatchUpAsync(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await ReadNewEventsAsync(cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Runs an operation against the current state and records its events. When another instance
    /// was faster, the operation is checked again against the newer state.
    /// </summary>
    public async Task<Decision> RecordAsync(
        string user, Func<Estate, Decision> operation, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            for (var attempt = 1; attempt <= Attempts; attempt++)
            {
                var decision = operation(current.Estate);
                if (!decision.IsAccepted || decision.Events.IsEmpty)
                {
                    return decision;
                }

                var next = current;
                var added = new List<StoredEvent>(decision.Events.Length);
                foreach (var happened in decision.Events)
                {
                    var stored = StoredEvent.Create(next.Sequence + 1, clock.GetUtcNow(), user, happened, next.Hash);
                    next = new Position(next.Estate.Apply(happened), stored.Sequence, stored.Hash, stored.RecordedAt);
                    added.Add(stored);
                }

                if (await store.TryAppendAsync(added, cancellation))
                {
                    current = next;
                    return decision;
                }

                await ReadNewEventsAsync(cancellation);
            }

            return Decision.Reject(new Problem("", "Someone else is recording at the same moment. Please try again."));
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Recalculates every hash and reports the first event that does not fit.</summary>
    public async Task<ChainCheck> CheckChainAsync(CancellationToken cancellation = default)
    {
        var previous = StoredEvent.Start;
        long count = 0;
        await foreach (var stored in store.ReadAsync(0, cancellation: cancellation))
        {
            count++;
            if (stored.Sequence != count || !stored.IsIntact(previous))
            {
                return new ChainCheck(count, stored.Sequence);
            }

            previous = stored.Hash;
        }

        return new ChainCheck(count, null);
    }

    public void Dispose() => gate.Dispose();

    private async Task ReadNewEventsAsync(CancellationToken cancellation)
    {
        var next = current;
        await foreach (var stored in store.ReadAsync(next.Sequence, cancellation: cancellation))
        {
            next = new Position(next.Estate.Apply(stored.Read()), stored.Sequence, stored.Hash, stored.RecordedAt);
        }

        current = next;
    }

    private sealed record Position(Estate Estate, long Sequence, string Hash, DateTimeOffset RecordedAt);
}
