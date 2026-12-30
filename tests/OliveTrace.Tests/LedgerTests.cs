using OliveTrace.Core;
using OliveTrace.Core.Operations;

namespace OliveTrace.Tests;

public sealed class LedgerTests
{
    private static readonly GroveAdded Grove = new("G1", "Kodra", "Vlorë", "Kalinjot", 10, 8);

    [Fact]
    public async Task A_restart_gives_the_same_estate()
    {
        var store = new InMemoryEventStore();
        var before = await StartAsync(store);
        await before.RecordAsync("Ana", _ => Decision.Accept(Grove));
        await before.RecordAsync("Ana", estate => estate.Receive(Delivery(1_200)));

        var after = await StartAsync(store);

        Assert.Equal(before.LastSequence, after.LastSequence);
        Assert.Equal(1_200, after.Estate.Deliveries["D26-0001"].NetKg);
    }

    [Fact]
    public async Task A_refused_operation_records_nothing()
    {
        var ledger = await StartAsync(new InMemoryEventStore());

        var decision = await ledger.RecordAsync("Ana", estate => estate.Receive(Delivery(1_200)));

        Assert.False(decision.IsAccepted);
        Assert.Equal(0, ledger.LastSequence);
    }

    [Fact]
    public async Task Two_instances_never_use_the_same_number()
    {
        var store = new InMemoryEventStore();
        var first = await StartAsync(store);
        await first.RecordAsync("Ana", _ => Decision.Accept(Grove));
        var second = await StartAsync(store);

        // The second instance does not know yet what the first one records.
        for (var i = 0; i < 20; i++)
        {
            Assert.True((await first.RecordAsync("Ana", estate => estate.Receive(Delivery(1_000)))).IsAccepted);
            Assert.True((await second.RecordAsync("Ben", estate => estate.Receive(Delivery(2_000)))).IsAccepted);
        }

        await first.CatchUpAsync();
        Assert.Equal(40, first.Estate.Deliveries.Count);
        Assert.Equal(20 * 3_000, first.Estate.Deliveries.Values.Sum(delivery => delivery.NetKg));
        Assert.True((await first.CheckChainAsync()).IsIntact);
    }

    [Fact]
    public async Task Many_people_can_record_at_the_same_time()
    {
        var ledger = await StartAsync(new InMemoryEventStore());
        await ledger.RecordAsync("Ana", _ => Decision.Accept(Grove));

        await Task.WhenAll(Enumerable.Range(0, 200).Select(_ => Task.Run(() =>
            ledger.RecordAsync("Ana", estate => estate.Receive(Delivery(1_000))))));

        Assert.Equal(200, ledger.Estate.Deliveries.Count);
        Assert.Equal("D26-0200", ledger.Estate.Deliveries.Keys.Last());
        Assert.True((await ledger.CheckChainAsync()).IsIntact);
    }

    [Theory]
    [InlineData("payload")]
    [InlineData("person")]
    [InlineData("time")]
    [InlineData("order")]
    [InlineData("removal")]
    [InlineData("own hash")]
    public async Task Tampering_is_noticed(string trick)
    {
        var original = new InMemoryEventStore();
        var ledger = await StartAsync(original);
        await ledger.RecordAsync("Ana", _ => Decision.Accept(Grove));
        for (var i = 1; i <= 5; i++)
        {
            await ledger.RecordAsync("Ana", estate => estate.Receive(Delivery(1_000 * i)));
        }

        var events = new List<StoredEvent>();
        await foreach (var stored in original.ReadAsync(0))
        {
            events.Add(stored);
        }

        var victim = events[2];
        var forged = victim with { Payload = victim.Payload.Replace("2000", "9000") };
        switch (trick)
        {
            case "payload": events[2] = forged; break;
            case "person": events[2] = victim with { RecordedBy = "Ben" }; break;
            case "time": events[2] = victim with { RecordedAt = victim.RecordedAt.AddMinutes(1) }; break;
            case "order": (events[2], events[3]) = (events[3], events[2]); break;
            case "removal": events.RemoveAt(2); break;
            case "own hash": // The forger also recalculates the hash of the changed event.
                events[2] = StoredEvent.Create(
                    victim.Sequence, victim.RecordedAt, victim.RecordedBy, forged.Read(), victim.PreviousHash);
                break;
        }

        var check = await new Ledger(new FixedStore(events), TimeProvider.System).CheckChainAsync();

        Assert.False(check.IsIntact);
    }

    [Fact]
    public void Albanian_letters_stay_readable_in_the_payload()
    {
        var stored = StoredEvent.Create(
            1, DateTimeOffset.UnixEpoch, "Ana", Grove with { Name = "Shkëmbi i Çelur" }, StoredEvent.Start);

        Assert.Contains("Shkëmbi i Çelur", stored.Payload);
        Assert.Equal(Grove with { Name = "Shkëmbi i Çelur" }, stored.Read());
    }

    private static NewDelivery Delivery(int kilograms) =>
        new("G1", SmallEstate.Morning.AddHours(-2), SmallEstate.Morning, kilograms);

    private static async Task<Ledger> StartAsync(IEventStore store)
    {
        var ledger = new Ledger(store, TimeProvider.System);
        await ledger.CatchUpAsync();
        return ledger;
    }

    /// <summary>A store whose content was changed behind the back of the app.</summary>
    private sealed class FixedStore(List<StoredEvent> events) : IEventStore
    {
        public async IAsyncEnumerable<StoredEvent> ReadAsync(
            long afterSequence,
            int limit = int.MaxValue,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation = default)
        {
            await Task.CompletedTask;
            foreach (var stored in events)
            {
                yield return stored;
            }
        }

        public Task<bool> TryAppendAsync(IReadOnlyList<StoredEvent> added, CancellationToken cancellation = default) =>
            throw new NotSupportedException();
    }
}
