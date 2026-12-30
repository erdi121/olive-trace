using OliveTrace.Core.Operations;

namespace OliveTrace.Tests;

/// <summary>Every rule of the mill, and what the user reads when it is broken.</summary>
public sealed class OperationTests
{
    private static readonly DateTime Now = SmallEstate.Morning.AddDays(3);

    [Fact]
    public void Deliveries_are_numbered_per_crop_year()
    {
        var estate = SmallEstate.Empty
            .Do(e => e.Receive(new("G1", new(2026, 9, 30, 8, 0, 0), new(2026, 9, 30, 9, 0, 0), 500)))
            .Do(e => e.Receive(new("G1", new(2026, 10, 1, 8, 0, 0), new(2026, 10, 1, 9, 0, 0), 500)))
            .Do(e => e.Receive(new("G1", new(2027, 1, 5, 8, 0, 0), new(2027, 1, 5, 9, 0, 0), 500)));

        Assert.Equal(["D25-0001", "D26-0001", "D26-0002"], estate.Deliveries.Keys);
    }

    [Theory]
    [InlineData("G9", 1, 2000, "Choose a grove")]
    [InlineData("G1", -1, 2000, "cannot arrive before")]
    [InlineData("G1", 200, 2000, "more than 5 days ago")]
    [InlineData("G1", 1, 3, "in kilograms")] // 3 tonnes, typed in the wrong unit
    [InlineData("G1", 1, 40000, "in kilograms")]
    public void A_delivery_must_make_sense(string grove, int hoursAgo, int kilograms, string message) =>
        Assert.Contains(message, SmallEstate.Empty.Refusal(e =>
            e.Receive(new(grove, Now.AddHours(-hoursAgo), Now, kilograms))));

    [Fact]
    public void All_problems_are_reported_at_once()
    {
        var decision = SmallEstate.Empty.Receive(new("", Now.AddDays(1), Now, 0));

        Assert.Equal(["Grove", "HarvestedAt", "NetKg"], decision.Problems.Select(problem => problem.Field));
    }

    [Fact]
    public void Olives_are_pressed_only_once() =>
        Assert.Contains("D26-0001 in B26-0001", SmallEstate.WithOil.Refusal(e =>
            e.Press(new(["D26-0001"], Now, Now.AddHours(2), 27, 500, "T2"))));

    [Fact]
    public void A_batch_holds_one_variety()
    {
        var estate = SmallEstate.Empty
            .Do(e => e.Receive(new("G1", Now, Now, 2_000)))
            .Do(e => e.Receive(new("G3", Now, Now, 2_000)));

        Assert.Contains("one olive variety", estate.Refusal(e =>
            e.Press(new(["D26-0001", "D26-0002"], Now.AddHours(1), Now.AddHours(3), 27, 700, "T1"))));
    }

    [Theory]
    [InlineData(-1, 2, 27, 380, "T1", "before the olives arrive")]
    [InlineData(2, 1, 27, 380, "T1", "end must be after the start")]
    [InlineData(1, 2, 72, 380, "T1", "between 15 and 45")]
    [InlineData(1, 2, 27, 3800, "T1", "does not fit the weight")]
    [InlineData(1, 2, 27, 380, "T9", "Choose a tank")]
    public void Pressing_must_make_sense(int start, int end, int degrees, int litres, string tank, string message)
    {
        var estate = SmallEstate.Empty.Do(e => e.Receive(new("G1", Now, Now, 2_000)));

        Assert.Contains(message, estate.Refusal(e =>
            e.Press(new(["D26-0001"], Now.AddHours(start), Now.AddHours(end), degrees, litres, tank))));
    }

    [Fact]
    public void A_tank_cannot_overflow()
    {
        var estate = SmallEstate.WithOil.Do(e => e.Receive(new("G1", Now, Now, 2_000)));

        Assert.Contains("T1 has room for 0 litres", estate.Refusal(e =>
            e.Press(new(["D26-0004"], Now.AddHours(1), Now.AddHours(2), 27, 380, "T1"))));
    }

    [Fact]
    public void Different_kinds_of_oil_are_never_mixed()
    {
        Assert.Contains("T3 holds virgin oil", SmallEstate.WithOil.Refusal(e => e.Move(new("T1", "T3", 10, Now))));
        Assert.Contains("the product needs virgin", SmallEstate.WithOil.Refusal(e =>
            e.Bottle(new("T1", "V-5000", 4, Now))));
    }

    [Fact]
    public void Oil_above_the_acidity_limit_is_not_sold_as_extra_virgin()
    {
        var estate = SmallEstate.Empty
            .Do(e => e.Receive(new("G1", Now, Now, 2_000)))
            .Do(e => e.Press(new(["D26-0001"], Now.AddHours(1), Now.AddHours(2), 27, 400, "T1")))
            .Do(e => e.Test(new("B26-0001", DateOnly.FromDateTime(Now), 0.95m, 9, 150)));

        Assert.Contains("acidity of 0.95%", estate.Refusal(e => e.Bottle(new("T1", "EV-500", 10, Now.AddHours(3)))));
    }

    [Fact]
    public void Oil_is_bottled_only_after_the_lab_has_tested_it()
    {
        var estate = SmallEstate.Empty
            .Do(e => e.Receive(new("G1", Now, Now, 2_000)))
            .Do(e => e.Press(new(["D26-0001"], Now.AddHours(1), Now.AddHours(2), 27, 400, "T1")));
        var lot = new NewLot("T1", "EV-500", 10, Now.AddHours(3));

        Assert.Contains("Waiting for the lab: B26-0001", estate.Refusal(e => e.Bottle(lot)));

        var tested = estate.Do(e => e.Test(new("B26-0001", DateOnly.FromDateTime(Now), 0.35m, 6, 300)));
        Assert.Equal(10, tested.Do(e => e.Bottle(lot)).Lots["L26-0001"].Units);
    }

    [Fact]
    public void A_tank_gives_only_what_it_holds() =>
        Assert.Contains("T1 holds 1,000 litres. This needs 1,000.5.", SmallEstate.WithOil.Refusal(e =>
            e.Bottle(new("T1", "EV-500", 2_001, Now))));

    [Fact]
    public void A_movement_cannot_be_slipped_in_before_an_older_one() =>
        Assert.Contains("already has a movement on 2 November 2026, 14:00", SmallEstate.WithOil.Refusal(e =>
            e.Bottle(new("T1", "EV-500", 10, SmallEstate.Morning.AddHours(5)))));

    [Fact]
    public void A_batch_is_tested_once() =>
        Assert.Contains("already has a lab result", SmallEstate.WithOil.Refusal(e =>
            e.Test(new("B26-0001", new(2026, 11, 4), 0.2m, 5, 300))));

    [Theory]
    [InlineData("C1", 81, 0, "Only 80 units are left")]
    [InlineData("C1", 0, 0, "above zero")]
    [InlineData("C9", 1, 0, "Choose a customer")]
    [InlineData("C1", 1, -30, "not bottled yet")]
    public void A_shipment_must_make_sense(string customer, int units, int days, string message) =>
        Assert.Contains(message, SmallEstate.WithLot.Refusal(e =>
            e.Ship(new("L26-0001", customer, units, DateOnly.FromDateTime(Now.AddDays(days))))));

    [Fact]
    public void A_blocked_lot_cannot_be_shipped_until_it_is_released()
    {
        var shipment = new NewShipment("L26-0001", "C2", 10, DateOnly.FromDateTime(Now));

        var blocked = SmallEstate.WithLot.Do(e => e.Block(["L26-0001"], "Bottles leak"));
        Assert.Contains("This lot is blocked: Bottles leak", blocked.Refusal(e => e.Ship(shipment)));
        Assert.Contains("already blocked", blocked.Refusal(e => e.Block(["L26-0001"], "Again")));

        var released = blocked.Do(e => e.Release("L26-0001", "Caps replaced")).Do(e => e.Ship(shipment));
        Assert.Equal(70, released.Lots["L26-0001"].UnitsInStock);
    }

    [Fact]
    public void Several_lots_are_blocked_at_once()
    {
        var estate = SmallEstate.WithLot.Do(e => e.Bottle(new("T1", "EV-500", 100, Now)));

        var blocked = estate.Do(e => e.Block(["L26-0001", "L26-0002"], "Pesticide found"));

        Assert.All(blocked.Lots.Values, lot => Assert.Equal("Pesticide found", lot.BlockedBecause));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blocking_needs_a_reason(string reason) =>
        Assert.Contains("Write down why", SmallEstate.WithLot.Refusal(e => e.Block(["L26-0001"], reason)));
}
