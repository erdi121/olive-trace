using OliveTrace.Core;
using OliveTrace.Core.Operations;

namespace OliveTrace.Tests;

public sealed class TracingTests
{
    [Fact]
    public void A_lot_is_traced_back_to_its_groves()
    {
        var trace = SmallEstate.WithLot.TraceLot("L26-0001")!;

        // 100 litres: 60 from the first batch, of which 3 parts in 4 are from Kodra, and 40 from Lugina.
        Assert.Equal(["Kodra", "Lugina", "Gurra"], trace.Groves.Select(share => share.Grove.Name));
        Assert.Equal([45m, 40m, 15m], trace.Groves.Select(share => share.Litres));
        Assert.Equal([0.45m, 0.40m, 0.15m], trace.Groves.Select(share => share.Share));
    }

    [Fact]
    public void Lab_values_are_averaged_by_litres()
    {
        var quality = SmallEstate.WithLot.TraceLot("L26-0001")!.Quality!;

        Assert.Equal(0.38m, quality.AcidityPct); // 0.6 × 0.30 + 0.4 × 0.50
        Assert.Equal(320m, quality.PolyphenolsMgKg); // 0.6 × 400 + 0.4 × 200
    }

    [Fact]
    public void Waiting_time_is_averaged_by_weight()
    {
        var estate = SmallEstate.WithLot;

        // 3,000 kg waited 12 hours and 1,000 kg waited 8 hours.
        Assert.Equal(11, estate.HoursToPress(estate.Batches["B26-0001"]), 0.001);
    }

    [Fact]
    public void A_recall_finds_lots_tanks_and_customers()
    {
        var report = SmallEstate.WithLot.Recall("D26-0002")!;

        // The delivery is a quarter of a batch that makes up 60 of the 100 litres.
        var affected = Assert.Single(report.Lots);
        Assert.Equal("L26-0001", affected.Lot.Code);
        Assert.Equal(15m, affected.SuspectLitres);
        Assert.Equal(0.15m, affected.SuspectShare);

        var tank = Assert.Single(report.Tanks);
        Assert.Equal("T1", tank.Tank.Code);
        Assert.Equal(135m, tank.SuspectLitres);

        var notice = Assert.Single(report.Notices);
        Assert.Equal("Hotel One", notice.Customer.Name);
        Assert.Equal(120, notice.Units);
        Assert.Equal((80, 120), (report.UnitsInStock, report.UnitsShipped));
    }

    [Fact]
    public void Oil_that_was_moved_to_another_tank_keeps_its_origin()
    {
        var estate = SmallEstate.WithOil
            .Do(e => e.Move(new("T1", "T2", 500, SmallEstate.Morning.AddDays(1))))
            .Do(e => e.Bottle(new("T2", "EV-500", 100, SmallEstate.Morning.AddDays(2))));

        var trace = estate.TraceLot("L26-0001")!;

        Assert.Equal(30m, trace.Lot.Blend.LitresOf("B26-0001"));
        Assert.Equal(20m, trace.Lot.Blend.LitresOf("B26-0002"));
        Assert.Equal(["T1", "T2"], estate.Recall("D26-0003")!.Tanks.Select(affected => affected.Tank.Code));
    }

    [Fact]
    public void A_delivery_that_was_not_pressed_yet_is_in_no_lot()
    {
        var estate = SmallEstate.Empty.Do(e => e.Receive(new("G1", SmallEstate.Morning, SmallEstate.Morning, 2_000)));

        var report = estate.Recall("D26-0001")!;

        Assert.Null(report.Batch);
        Assert.Empty(report.Lots);
    }

    [Fact]
    public void Unknown_codes_find_nothing()
    {
        Assert.Null(SmallEstate.WithLot.TraceLot("L99-0001"));
        Assert.Null(SmallEstate.WithLot.Recall("D99-0001"));
    }
}
