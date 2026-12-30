using OliveTrace.Core;
using OliveTrace.Core.Operations;

namespace OliveTrace.Tests;

/// <summary>
/// A small estate whose numbers can be checked by hand. Two groves of the same variety and one of
/// another, one tank per kind of oil and a spare one, two products and two customers.
/// </summary>
internal static class SmallEstate
{
    public static readonly DateTime Morning = new(2026, 11, 2, 8, 0, 0);

    public static readonly Estate Empty = new EstateEvent[]
    {
        new GroveAdded("G1", "Kodra", "Vlorë", "Kalinjot", 10, 8),
        new GroveAdded("G2", "Gurra", "Vlorë", "Kalinjot", 5, 12),
        new GroveAdded("G3", "Lugina", "Fier", "Leccino", 5, 40),
        new TankAdded("T1", 1_000, OilKind.ExtraVirgin),
        new TankAdded("T2", 1_000, OilKind.ExtraVirgin),
        new TankAdded("T3", 1_000, OilKind.Virgin),
        new ProductAdded("EV-500", "Extra Virgin 500 ml", OilKind.ExtraVirgin, 0.5m, 12),
        new ProductAdded("V-5000", "Virgin 5 l", OilKind.Virgin, 5, 4),
        new CustomerAdded("C1", "Hotel One", "Albania"),
        new CustomerAdded("C2", "Importer Two", "Germany"),
    }.Aggregate(Estate.Empty, (estate, happened) => estate.Apply(happened));

    /// <summary>
    /// Batch B26-0001 holds 3,000 kg from Kodra and 1,000 kg from Gurra and gave 600 litres. Batch
    /// B26-0002 holds 2,000 kg from Lugina and gave 400 litres. Both are in tank T1.
    /// </summary>
    public static readonly Estate WithOil = Empty
        .Do(e => e.Receive(new("G1", Morning.AddHours(-10), Morning, 3_000)))
        .Do(e => e.Receive(new("G2", Morning.AddHours(-6), Morning, 1_000)))
        .Do(e => e.Receive(new("G3", Morning.AddHours(-4), Morning, 2_000)))
        .Do(e => e.Press(new(["D26-0001", "D26-0002"], Morning.AddHours(2), Morning.AddHours(4), 27, 600, "T1")))
        .Do(e => e.Press(new(["D26-0003"], Morning.AddHours(5), Morning.AddHours(6), 26, 400, "T1")))
        .Do(e => e.Test(new("B26-0001", new(2026, 11, 3), 0.30m, 6, 400)))
        .Do(e => e.Test(new("B26-0002", new(2026, 11, 3), 0.50m, 8, 200)));

    /// <summary>Lot L26-0001: 200 bottles of half a litre from T1, of which C1 got 120.</summary>
    public static readonly Estate WithLot = WithOil
        .Do(e => e.Bottle(new("T1", "EV-500", 200, Morning.AddDays(2))))
        .Do(e => e.Ship(new("L26-0001", "C1", 120, new(2026, 11, 5))));

    public static Estate Do(this Estate estate, Func<Estate, Decision> operation)
    {
        var decision = operation(estate);
        Assert.True(decision.IsAccepted, string.Join(" ", decision.Problems.Select(problem => problem.Message)));
        return decision.Events.Aggregate(estate, (current, happened) => current.Apply(happened));
    }

    public static string Refusal(this Estate estate, Func<Estate, Decision> operation)
    {
        var decision = operation(estate);
        Assert.False(decision.IsAccepted, "The operation should have been refused.");
        Assert.Empty(decision.Events);
        return string.Join(" ", decision.Problems.Select(problem => problem.Message));
    }
}
