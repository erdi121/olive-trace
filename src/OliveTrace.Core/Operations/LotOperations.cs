using System.Collections.Immutable;
using System.Globalization;

namespace OliveTrace.Core.Operations;

public sealed record NewShipment(string Lot, string Customer, int Units, DateOnly On);

/// <summary>From the shelf to the customer, and back again when something is wrong.</summary>
public static class LotOperations
{
    public static Decision Ship(this Estate estate, NewShipment input)
    {
        var lot = estate.Lots.GetValueOrDefault(input.Lot);
        return new Checks()
            .That(lot is not null, nameof(input.Lot), "There is no lot with this code.")
            .That(lot is not { IsBlocked: true }, nameof(input.Lot), $"This lot is blocked: {lot?.BlockedBecause}")
            .That(estate.Customers.ContainsKey(input.Customer), nameof(input.Customer), "Choose a customer from the list.")
            .That(input.Units > 0, nameof(input.Units), "Enter a number above zero.")
            .That(
                lot is null || input.Units <= lot.UnitsInStock,
                nameof(input.Units),
                string.Create(CultureInfo.InvariantCulture, $"Only {lot?.UnitsInStock:#,0} units are left in this lot."))
            .That(
                lot is null || input.On >= DateOnly.FromDateTime(lot.BottledAt),
                nameof(input.On),
                "The lot was not bottled yet on this day.")
            .Then(() =>
            [
                new LotShipped(
                    Numbers.NextShipment(estate.LastShipment), null, input.Lot, input.Customer, input.Units, input.On),
            ]);
    }

    /// <summary>Stops lots from being shipped. Lots that are already blocked keep their first reason.</summary>
    public static Decision Block(this Estate estate, ImmutableArray<string> lots, string reason)
    {
        var open = lots.Where(code => estate.Lots.TryGetValue(code, out var lot) && !lot.IsBlocked).ToArray();
        return new Checks()
            .That(!string.IsNullOrWhiteSpace(reason), "Reason", "Write down why, so others understand it later.")
            .That(lots.All(estate.Lots.ContainsKey), "Lot", "There is no lot with this code.")
            .That(open.Length > 0, "Lot", "These lots are already blocked.")
            .Then(() => [.. open.Select(code => new LotBlocked(code, reason.Trim()))]);
    }

    public static Decision Release(this Estate estate, string code, string reason)
    {
        var lot = estate.Lots.GetValueOrDefault(code);
        return new Checks()
            .That(!string.IsNullOrWhiteSpace(reason), "Reason", "Write down why, so others understand it later.")
            .That(lot is not null, "Lot", "There is no lot with this code.")
            .That(lot is null or { IsBlocked: true }, "Lot", "This lot is not blocked.")
            .Then(() => [new LotReleased(code, reason.Trim())]);
    }
}
