using System.Globalization;

namespace OliveTrace.Core.Operations;

public sealed record NewTransfer(string FromTank, string ToTank, decimal Litres, DateTime At);

public sealed record NewLot(string Tank, string Sku, int Units, DateTime At);

/// <summary>From the tank to the bottle.</summary>
public static class CellarOperations
{
    public static Decision Move(this Estate estate, NewTransfer input)
    {
        var from = estate.Tanks.GetValueOrDefault(input.FromTank);
        var to = estate.Tanks.GetValueOrDefault(input.ToTank);
        var kind = to?.Holds.Name().ToLowerInvariant();
        return new Checks()
            .CanGive(from, input.Litres, input.At, nameof(input.FromTank))
            .CanReceive(to, input.Litres, input.At, nameof(input.ToTank))
            .That(
                input.FromTank != input.ToTank,
                nameof(input.ToTank),
                "Choose two different tanks.")
            .That(
                from is null || to is null || from.Holds == to.Holds,
                nameof(input.ToTank),
                $"{input.ToTank} holds {kind} oil. Different kinds are never mixed.")
            .Then(() =>
            [
                new OilMoved(input.FromTank, input.ToTank, input.Litres, input.At),
            ]);
    }

    public static Decision Bottle(this Estate estate, NewLot input)
    {
        var tank = estate.Tanks.GetValueOrDefault(input.Tank);
        var product = estate.Products.GetValueOrDefault(input.Sku);
        var litres = input.Units * (product?.LitresPerUnit ?? 0);
        var untested = tank is null ? [] : estate.UntestedIn(tank.Blend);
        var acidity = tank is null ? null : estate.QualityOf(tank.Blend)?.AcidityPct;
        var limit = product?.Holds.AcidityLimit();

        return new Checks()
            .That(product is not null, nameof(input.Sku), "Choose a product from the list.")
            .That(input.Units is > 0 and <= 20_000, nameof(input.Units), "Enter a number between 1 and 20,000.")
            .That(
                tank is null || product is null || tank.Holds == product.Holds,
                nameof(input.Tank),
                $"{input.Tank} holds {tank?.Holds.Name().ToLowerInvariant()} oil, but the product needs {product?.Holds.Name().ToLowerInvariant()}.")
            .That(
                untested.Length == 0,
                nameof(input.Tank),
                $"{input.Tank} holds oil that is not tested yet. Waiting for the lab: {string.Join(", ", untested)}.")
            .That(
                acidity is null || limit is null || acidity <= limit,
                nameof(input.Tank),
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The oil in {input.Tank} has an acidity of {acidity:0.00}%. The limit for this product is {limit}%."))
            .CanGive(tank, litres, input.At, litres > 0 ? nameof(input.Units) : nameof(input.Tank))
            .Then(() =>
            [
                new LotBottled(
                    Numbers.Next(estate.Lots.Keys, $"L{Numbers.CalendarYear(input.At)}-"),
                    input.Sku,
                    input.Tank,
                    input.Units,
                    litres,
                    input.At),
            ]);
    }

    internal static Checks CanReceive(this Checks checks, Tank? tank, decimal litres, DateTime at, string field) => checks
        .That(tank is not null, field, "Choose a tank from the list.")
        .That(
            tank is null || litres <= tank.Room,
            field,
            string.Create(CultureInfo.InvariantCulture, $"{tank?.Code} has room for {tank?.Room:#,0} litres only."))
        .That(tank is null || InOrder(tank, at), field, OutOfOrder(tank));

    private static Checks CanGive(this Checks checks, Tank? tank, decimal litres, DateTime at, string field) => checks
        .That(tank is not null, field, "Choose a tank from the list.")
        .That(litres > 0, field, "Enter an amount above zero.")
        .That(
            tank is null || litres <= tank.Blend.Total,
            field,
            string.Create(
                CultureInfo.InvariantCulture,
                $"{tank?.Code} holds {tank?.Blend.Total:#,0.##} litres. This needs {litres:#,0.##}."))
        .That(tank is null || InOrder(tank, at), field, OutOfOrder(tank));

    /// <summary>
    /// The blend of a tank depends on the order of the movements, so a movement cannot be slipped
    /// in before one that is already recorded.
    /// </summary>
    private static bool InOrder(Tank tank, DateTime at) => tank.LastMovementAt is null || at >= tank.LastMovementAt;

    private static string OutOfOrder(Tank? tank) => string.Create(
        CultureInfo.InvariantCulture,
        $"{tank?.Code} already has a movement on {tank?.LastMovementAt:d MMMM yyyy, HH:mm}. Enter a later time.");
}
