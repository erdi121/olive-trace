namespace OliveTrace.Core;

/// <summary>Keeps events in order. Events can be added and read, but not changed or removed.</summary>
public interface IEventStore
{
    /// <summary>Reads the events after a sequence number, in order.</summary>
    IAsyncEnumerable<StoredEvent> ReadAsync(
        long afterSequence, int limit = int.MaxValue, CancellationToken cancellation = default);

    /// <summary>
    /// Adds events, all or none. Returns false when another instance of the app has already used
    /// one of the sequence numbers.
    /// </summary>
    Task<bool> TryAppendAsync(IReadOnlyList<StoredEvent> added, CancellationToken cancellation = default);
}
