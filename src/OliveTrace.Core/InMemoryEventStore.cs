using System.Runtime.CompilerServices;

namespace OliveTrace.Core;

/// <summary>Keeps events until the app stops. For the demo and for tests.</summary>
public sealed class InMemoryEventStore : IEventStore
{
    private readonly Lock gate = new();
    private readonly List<StoredEvent> events = [];

    public async IAsyncEnumerable<StoredEvent> ReadAsync(
        long afterSequence,
        int limit = int.MaxValue,
        [EnumeratorCancellation] CancellationToken cancellation = default)
    {
        StoredEvent[] found;
        lock (gate)
        {
            found = [.. events.Skip((int)afterSequence).Take(limit)];
        }

        foreach (var stored in found)
        {
            cancellation.ThrowIfCancellationRequested();
            yield return stored;
        }

        await Task.CompletedTask;
    }

    public Task<bool> TryAppendAsync(IReadOnlyList<StoredEvent> added, CancellationToken cancellation = default)
    {
        lock (gate)
        {
            if (added.Count > 0 && added[0].Sequence != events.Count + 1)
            {
                return Task.FromResult(false);
            }

            events.AddRange(added);
            return Task.FromResult(true);
        }
    }
}
