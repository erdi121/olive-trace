using OliveTrace.Core;

namespace OliveTrace.Tests;

/// <summary>What every event store must do, whether it keeps events in memory or in PostgreSQL.</summary>
public abstract class EventStoreTests
{
    protected abstract Task<IEventStore> CreateStoreAsync();

    protected async Task Events_come_back_unchanged_and_in_order()
    {
        var store = await CreateStoreAsync();
        var events = Chain(3);

        Assert.True(await store.TryAppendAsync(events[..2]));
        Assert.True(await store.TryAppendAsync(events[2..]));

        Assert.Equal(events, await ReadAsync(store, 0));
        Assert.Equal(events[1..], await ReadAsync(store, 1));
        Assert.Equal(events[1..2], await ReadAsync(store, 1, limit: 1));
        Assert.Empty(await ReadAsync(store, 3));
    }

    protected async Task A_number_is_used_only_once()
    {
        var store = await CreateStoreAsync();
        var events = Chain(3);
        await store.TryAppendAsync(events[..2]);

        // Another instance has not seen the second event yet and adds its own second and third.
        var late = Chain(3, "Ben");

        Assert.False(await store.TryAppendAsync(late[1..]));
        Assert.Equal(events[..2], await ReadAsync(store, 0));
    }

    protected static StoredEvent[] Chain(int length, string user = "Ana")
    {
        var events = new StoredEvent[length];
        var previous = StoredEvent.Start;
        for (var i = 0; i < length; i++)
        {
            // More digits than PostgreSQL keeps, and letters that must survive.
            var at = new DateTimeOffset(2026, 11, 2, 8, 0, i, TimeSpan.Zero).AddTicks(1_234_567);
            events[i] = StoredEvent.Create(
                i + 1, at, user, new GroveAdded($"G{i}", "Shkëmbi i Çelur", "Vlorë", "Kalinjot", 1.50m, 8), previous);
            previous = events[i].Hash;
        }

        return events;
    }

    protected static async Task<List<StoredEvent>> ReadAsync(IEventStore store, long after, int limit = int.MaxValue)
    {
        var events = new List<StoredEvent>();
        await foreach (var stored in store.ReadAsync(after, limit))
        {
            events.Add(stored);
        }

        return events;
    }
}

public sealed class InMemoryEventStoreTests : EventStoreTests
{
    protected override Task<IEventStore> CreateStoreAsync() => Task.FromResult<IEventStore>(new InMemoryEventStore());

    [Fact]
    public Task Keeps_events_unchanged_and_in_order() => Events_come_back_unchanged_and_in_order();

    [Fact]
    public Task Uses_a_number_only_once() => A_number_is_used_only_once();
}

public sealed class PostgresEventStoreTests : EventStoreTests, IAsyncLifetime
{
    private TestDatabase? database;

    public async Task InitializeAsync() => database = TestDatabase.Server is null ? null : await TestDatabase.CreateAsync();

    public async Task DisposeAsync() => await (database?.DisposeAsync() ?? ValueTask.CompletedTask);

    protected override Task<IEventStore> CreateStoreAsync() => database!.CreateStoreAsync();

    [PostgresFact]
    public Task Keeps_events_unchanged_and_in_order() => Events_come_back_unchanged_and_in_order();

    [PostgresFact]
    public Task Uses_a_number_only_once() => A_number_is_used_only_once();

    [PostgresFact]
    public async Task The_database_refuses_changes()
    {
        var store = await CreateStoreAsync();
        await store.TryAppendAsync(Chain(3));

        foreach (var sql in new[]
        {
            "update events set recorded_by = 'Ben' where sequence = 2",
            "delete from events where sequence = 3",
            "truncate events",
        })
        {
            var problem = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => database!.RunAsync(sql));
            Assert.Contains("Events are final", problem.MessageText);
        }

        Assert.Equal(Chain(3), await ReadAsync(store, 0));
    }

    [PostgresFact]
    public async Task Two_instances_of_the_app_can_share_a_database()
    {
        using var first = new Ledger(await CreateStoreAsync(), TimeProvider.System);
        using var second = new Ledger(await CreateStoreAsync(), TimeProvider.System);
        await first.RecordAsync("Ana", _ => Decision.Accept(new GroveAdded("G1", "Kodra", "Vlorë", "Kalinjot", 10, 8)));

        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => (i % 2 == 0 ? first : second).RecordAsync(
            "Ana",
            estate => Core.Operations.HarvestOperations.Receive(
                estate, new("G1", SmallEstate.Morning, SmallEstate.Morning, 1_000)))));

        await first.CatchUpAsync();
        Assert.True((await first.CheckChainAsync()).IsIntact);
        Assert.Equal(first.LastSequence - 1, first.Estate.Deliveries.Count);
    }

    [PostgresFact]
    public async Task The_app_keeps_its_data_after_a_restart()
    {
        string[] settings =
        [
            "--urls", "http://127.0.0.1:0", "--environment", "Development",
            "--ConnectionStrings:OliveTrace", database!.Connection,
        ];

        await using (var before = await Web.OliveTraceApp.CreateAsync(settings))
        {
            await before.StartAsync();
            using var browser = new Browser(new Uri(before.Urls.First()));
            await browser.SubmitAsync("/signin", "Continue as quality manager");
            await browser.SubmitAsync("/lots/L26-0110", "Block lot", ("Reason", "Labels fall off"));
        }

        await using var after = await Web.OliveTraceApp.CreateAsync(settings);
        await after.StartAsync();
        using var visitor = new Browser(new Uri(after.Urls.First()));
        Assert.Contains("must not be sold", (await visitor.OpenAsync("/lots/L26-0110")).Text);
    }
}
