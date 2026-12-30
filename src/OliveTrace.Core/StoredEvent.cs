using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OliveTrace.Core;

/// <summary>
/// An event as it is stored: numbered, signed with the name of the person, and chained to the one
/// before it. The hash covers all of that, so a later change breaks the chain from there on. The
/// payload is the event as JSON. It is kept as text, because the hash covers every character of it.
/// </summary>
public sealed record StoredEvent(
    long Sequence,
    DateTimeOffset RecordedAt,
    string RecordedBy,
    string Payload,
    string PreviousHash,
    string Hash)
{
    /// <summary>The hash "before" the first event.</summary>
    public const string Start = "0000000000000000000000000000000000000000000000000000000000000000";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keeps ë and ç readable
    };

    public static StoredEvent Create(
        long sequence, DateTimeOffset recordedAt, string recordedBy, EstateEvent happened, string previousHash)
    {
        // PostgreSQL keeps microseconds. Without this, the hash would not match after a restart.
        recordedAt = new DateTimeOffset(recordedAt.UtcTicks / 10 * 10, TimeSpan.Zero);
        var payload = JsonSerializer.Serialize(happened, Json);
        var hash = ComputeHash(sequence, recordedAt, recordedBy, payload, previousHash);
        return new StoredEvent(sequence, recordedAt, recordedBy, payload, previousHash, hash);
    }

    public static EstateEvent Parse(string payload) =>
        JsonSerializer.Deserialize<EstateEvent>(payload, Json)
        ?? throw new JsonException("The event is empty.");

    public EstateEvent Read() => Parse(Payload);

    /// <summary>True when nothing in this event was changed after it was recorded.</summary>
    public bool IsIntact(string previousHash) =>
        PreviousHash == previousHash
        && Hash == ComputeHash(Sequence, RecordedAt, RecordedBy, Payload, PreviousHash);

    private static string ComputeHash(
        long sequence, DateTimeOffset recordedAt, string recordedBy, string payload, string previousHash)
    {
        var text = $"{sequence}\n{recordedAt.UtcDateTime:O}\n{recordedBy}\n{payload}\n{previousHash}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
