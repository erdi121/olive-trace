using System.IO.Compression;
using System.Text.Json;
using OliveTrace.Core;

namespace OliveTrace.Web;

/// <summary>Three harvests of Kodra Estate, an invented olive oil producer.</summary>
public static class SampleData
{
    /// <summary>Loads everything in one step, or nothing when the store already has events.</summary>
    public static async Task<bool> ImportAsync(IEventStore store, CancellationToken cancellation = default)
    {
        await using var file = typeof(SampleData).Assembly.GetManifestResourceStream("kodra-estate.jsonl.gz")
            ?? throw new InvalidOperationException("The sample data is missing from the app.");
        await using var unzipped = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(unzipped);

        var events = new List<StoredEvent>();
        var previousHash = StoredEvent.Start;
        while (await reader.ReadLineAsync(cancellation) is { } line)
        {
            using var entry = JsonDocument.Parse(line);
            var recordedAt = DateTime.SpecifyKind(entry.RootElement.GetProperty("at").GetDateTime(), DateTimeKind.Utc);
            var recordedBy = entry.RootElement.GetProperty("by").GetString()!;
            var happened = StoredEvent.Parse(entry.RootElement.GetProperty("event").GetRawText());

            var stored = StoredEvent.Create(events.Count + 1, recordedAt, recordedBy, happened, previousHash);
            previousHash = stored.Hash;
            events.Add(stored);
        }

        return await store.TryAppendAsync(events, cancellation);
    }
}
