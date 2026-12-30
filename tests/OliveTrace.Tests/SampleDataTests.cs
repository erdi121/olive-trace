using System.Globalization;
using System.IO.Compression;
using OliveTrace.Core;
using OliveTrace.Web;

namespace OliveTrace.Tests;

/// <summary>
/// Three harvests with 22,922 events. The answer key comes from the simulation that made them. It
/// is written in Python and shares no code with this app.
/// </summary>
public sealed class SampleDataTests(SampleDataTests.LoadedLedger loaded) : IClassFixture<SampleDataTests.LoadedLedger>
{
    private readonly Estate estate = loaded.Ledger.Estate;

    [Fact]
    public void Every_lot_has_the_blend_from_the_answer_key()
    {
        var expected = ReadAnswerKey();
        Assert.Equal(376, expected.Count);
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), estate.Lots.Keys);

        foreach (var (code, blend) in expected)
        {
            var actual = estate.Lots[code].Blend;
            foreach (var batch in blend.Keys.Union(actual.LitresByBatch.Keys))
            {
                var difference = Math.Abs(blend.GetValueOrDefault(batch) - actual.LitresOf(batch));
                Assert.True(difference < 0.05m, $"{code}, {batch}: {difference} litres apart");
            }
        }
    }

    [Fact]
    public void Tracing_back_and_recalling_forward_agree()
    {
        foreach (var delivery in estate.Deliveries.Values.Where(delivery => delivery.Batch is not null))
        {
            var recalled = estate.Recall(delivery.Number)!.Lots.Select(affected => affected.Lot.Code).Order(StringComparer.Ordinal);
            var traced = estate.Lots.Values.Where(lot => lot.Blend.Contains(delivery.Batch!)).Select(lot => lot.Code);
            Assert.Equal(traced, recalled);
        }
    }

    [Fact]
    public void Every_litre_is_accounted_for()
    {
        var pressed = estate.Batches.Values.Sum(batch => (decimal)batch.OilLitres);
        var bottled = estate.Lots.Values.Sum(lot => lot.Blend.Total);
        var inTanks = estate.Tanks.Values.Sum(tank => tank.Blend.Total);

        Assert.Equal(pressed, bottled + inTanks + loaded.LitresLost);
    }

    [Fact]
    public void Nothing_is_impossible()
    {
        Assert.All(estate.Tanks.Values, tank => Assert.InRange(tank.Room, 0, tank.CapacityLitres));
        Assert.All(estate.Lots.Values, lot => Assert.InRange(lot.UnitsShipped, 0, lot.Units));
        Assert.All(estate.Lots.Values, lot =>
            Assert.Equal(lot.UnitsShipped, estate.ShipmentsOf(lot.Code).Sum(shipment => shipment.Units)));
        Assert.All(estate.Lots.Values, lot => Assert.Equal(1.0, (double)estate.GrovesOf(lot.Blend).Sum(g => g.Share), 1e-9));
    }

    [Fact]
    public async Task The_chain_is_intact()
    {
        var check = await loaded.Ledger.CheckChainAsync();

        Assert.True(check.IsIntact);
        Assert.Equal(22_922, check.Checked);
    }

    private static Dictionary<string, Dictionary<string, decimal>> ReadAnswerKey()
    {
        using var file = typeof(SampleDataTests).Assembly.GetManifestResourceStream("lot-blends.csv.gz")!;
        using var reader = new StreamReader(new GZipStream(file, CompressionMode.Decompress));
        var blends = new Dictionary<string, Dictionary<string, decimal>>();
        reader.ReadLine();
        while (reader.ReadLine() is { } line)
        {
            var cells = line.Split(',');
            if (!blends.TryGetValue(cells[0], out var blend))
            {
                blends[cells[0]] = blend = [];
            }

            blend[cells[1]] = decimal.Parse(cells[2], CultureInfo.InvariantCulture);
        }

        return blends;
    }

    public sealed class LoadedLedger : IAsyncLifetime
    {
        private readonly InMemoryEventStore store = new();

        public LoadedLedger() => Ledger = new Ledger(store, TimeProvider.System);

        public Ledger Ledger { get; }

        public decimal LitresLost { get; private set; }

        public async Task InitializeAsync()
        {
            await SampleData.ImportAsync(store);
            await Ledger.CatchUpAsync();
            await foreach (var stored in store.ReadAsync(0))
            {
                LitresLost += stored.Read() is OilLost lost ? lost.Litres : 0;
            }
        }

        public Task DisposeAsync() => Task.CompletedTask;
    }
}
