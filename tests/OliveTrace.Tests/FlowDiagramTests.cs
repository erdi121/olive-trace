using OliveTrace.Core;
using OliveTrace.Web.Diagrams;

namespace OliveTrace.Tests;

/// <summary>The drawing must stay readable for every lot, however many groves and customers it has.</summary>
public sealed class FlowDiagramTests(SampleDataTests.LoadedLedger loaded) : IClassFixture<SampleDataTests.LoadedLedger>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Names_never_overlap(bool showCustomers) => Assert.All(Diagrams(showCustomers), diagram =>
    {
        foreach (var side in new[] { diagram.Sources, diagram.Targets })
        {
            Assert.All(side.Zip(side.Skip(1)), pair => Assert.InRange(pair.Second.LabelY - pair.First.LabelY, 25, 400));
            Assert.All(side, band => Assert.InRange(band.LabelY, 0, diagram.Height));
        }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Both_sides_add_up_to_the_whole_lot(bool showCustomers) => Assert.All(Diagrams(showCustomers), diagram =>
    {
        Assert.Equal(1.0, diagram.Sources.Sum(band => band.Node.Weight), 1e-9);
        Assert.Equal(1.0, diagram.Targets.Sum(band => band.Node.Weight), 1e-9);
    });

    [Fact]
    public void Many_customers_are_drawn_as_one_stream() =>
        Assert.All(Diagrams(showCustomers: true), diagram => Assert.InRange(diagram.Targets.Count, 1, 10));

    private IEnumerable<FlowDiagram> Diagrams(bool showCustomers) => loaded.Ledger.Estate.Lots.Keys
        .Select(code => LotFlow.Of(loaded.Ledger.Estate.TraceLot(code)!, showCustomers));
}
