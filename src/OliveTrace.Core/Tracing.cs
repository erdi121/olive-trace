using System.Collections.Immutable;

namespace OliveTrace.Core;

/// <summary>Average lab values of a blend, weighted by litres.</summary>
public sealed record BlendQuality(decimal AcidityPct, decimal PeroxideMeq, decimal PolyphenolsMgKg);

public sealed record BatchShare(Batch Batch, string Variety, decimal Litres, decimal Share, double HoursToPress);

public sealed record GroveShare(Grove Grove, decimal Litres, decimal Share, DateTime FirstHarvest, DateTime LastHarvest);

public sealed record Destination(Customer Customer, int Units, DateOnly LastShippedOn);

/// <summary>One step back and one step forward for a lot: where the oil came from, where the bottles went.</summary>
public sealed record LotTrace(
    Lot Lot,
    Product Product,
    BlendQuality? Quality,
    double AverageHoursToPress,
    ImmutableArray<BatchShare> Batches,
    ImmutableArray<GroveShare> Groves,
    ImmutableArray<Destination> Destinations);

public sealed record AffectedLot(Lot Lot, Product Product, decimal SuspectLitres, decimal SuspectShare);

public sealed record AffectedTank(Tank Tank, decimal SuspectLitres);

public sealed record CustomerNotice(Customer Customer, int Units, ImmutableArray<string> Lots);

/// <summary>Everything that holds oil from one delivery of olives.</summary>
public sealed record RecallReport(
    Delivery Delivery,
    Grove Grove,
    Batch? Batch,
    ImmutableArray<AffectedLot> Lots,
    ImmutableArray<AffectedTank> Tanks,
    ImmutableArray<CustomerNotice> Notices)
{
    public int UnitsInStock => Lots.Sum(affected => affected.Lot.UnitsInStock);

    public int UnitsShipped => Lots.Sum(affected => affected.Lot.UnitsShipped);
}

public static class Tracing
{
    public static LotTrace? TraceLot(this Estate estate, string lotCode)
    {
        if (!estate.Lots.TryGetValue(lotCode, out var lot))
        {
            return null;
        }

        var batches = lot.Blend.LitresByBatch
            .Select(part =>
            {
                var batch = estate.Batches[part.Key];
                return new BatchShare(
                    batch,
                    estate.VarietyOf(batch),
                    part.Value,
                    part.Value / lot.Blend.Total,
                    estate.HoursToPress(batch));
            })
            .OrderByDescending(part => part.Litres)
            .ToImmutableArray();

        return new LotTrace(
            lot,
            estate.Products[lot.Sku],
            estate.QualityOf(lot.Blend),
            batches.Sum(part => (double)part.Share * part.HoursToPress),
            batches,
            estate.GrovesOf(lot.Blend),
            estate.DestinationsOf(lot.Code));
    }

    /// <summary>
    /// Splits a blend over the groves. A batch can hold olives from several groves; its oil is
    /// divided by the weight of the deliveries.
    /// </summary>
    public static ImmutableArray<GroveShare> GrovesOf(this Estate estate, Blend blend) =>
    [
        .. blend.LitresByBatch
            .SelectMany(part =>
            {
                var deliveries = estate.DeliveriesOf(estate.Batches[part.Key]);
                var kilograms = deliveries.Sum(delivery => delivery.NetKg);
                return deliveries.Select(delivery =>
                    (Delivery: delivery, Litres: part.Value * delivery.NetKg / kilograms));
            })
            .GroupBy(part => part.Delivery.Grove)
            .Select(group => new GroveShare(
                estate.Groves[group.Key],
                group.Sum(part => part.Litres),
                group.Sum(part => part.Litres) / blend.Total,
                group.Min(part => part.Delivery.HarvestedAt),
                group.Max(part => part.Delivery.HarvestedAt)))
            .OrderByDescending(share => share.Litres),
    ];

    /// <summary>The batches in a blend that the lab has not tested yet.</summary>
    public static string[] UntestedIn(this Estate estate, Blend blend) =>
        [.. blend.LitresByBatch.Keys.Where(batch => estate.Batches[batch].Lab is null)];

    /// <summary>
    /// The average lab values, or null when no batch in the blend has been tested. Batches without
    /// a result are left out of the average.
    /// </summary>
    public static BlendQuality? QualityOf(this Estate estate, Blend blend)
    {
        var tested = blend.LitresByBatch
            .Select(part => (Litres: part.Value, estate.Batches[part.Key].Lab))
            .Where(part => part.Lab is not null)
            .ToArray();
        var litres = tested.Sum(part => part.Litres);
        return litres == 0
            ? null
            : new BlendQuality(
                tested.Sum(part => part.Litres * part.Lab!.AcidityPct) / litres,
                tested.Sum(part => part.Litres * part.Lab!.PeroxideMeq) / litres,
                tested.Sum(part => part.Litres * part.Lab!.PolyphenolsMgKg) / litres);
    }

    /// <summary>Finds every lot, tank and customer that got oil from a delivery.</summary>
    public static RecallReport? Recall(this Estate estate, string deliveryNumber)
    {
        if (!estate.Deliveries.TryGetValue(deliveryNumber, out var delivery))
        {
            return null;
        }

        var grove = estate.Groves[delivery.Grove];
        if (delivery.Batch is null)
        {
            return new RecallReport(delivery, grove, null, [], [], []);
        }

        var batch = estate.Batches[delivery.Batch];
        var shareOfBatch = (decimal)delivery.NetKg / estate.DeliveriesOf(batch).Sum(other => other.NetKg);

        ImmutableArray<AffectedLot> lots =
        [
            .. (estate.LotsByBatch.GetValueOrDefault(batch.Number) ?? [])
                .Select(code => estate.Lots[code])
                .Select(lot => new AffectedLot(
                    lot,
                    estate.Products[lot.Sku],
                    lot.Blend.LitresOf(batch.Number) * shareOfBatch,
                    lot.Blend.ShareOf(batch.Number) * shareOfBatch))
                .OrderByDescending(affected => affected.SuspectShare),
        ];

        ImmutableArray<AffectedTank> tanks =
        [
            .. estate.Tanks.Values
                .Where(tank => tank.Blend.Contains(batch.Number))
                .Select(tank => new AffectedTank(tank, tank.Blend.LitresOf(batch.Number) * shareOfBatch)),
        ];

        ImmutableArray<CustomerNotice> notices =
        [
            .. lots
                .SelectMany(affected => estate.ShipmentsOf(affected.Lot.Code))
                .GroupBy(shipment => shipment.Customer)
                .Select(group => new CustomerNotice(
                    estate.Customers[group.Key],
                    group.Sum(shipment => shipment.Units),
                    [.. group.Select(shipment => shipment.Lot).Distinct().Order(StringComparer.Ordinal)]))
                .OrderByDescending(notice => notice.Units)
                .ThenBy(notice => notice.Customer.Code, StringComparer.Ordinal),
        ];

        return new RecallReport(delivery, grove, batch, lots, tanks, notices);
    }

    /// <summary>Hours from picking to pressing, weighted by the weight of the deliveries.</summary>
    public static double HoursToPress(this Estate estate, Batch batch)
    {
        var deliveries = estate.DeliveriesOf(batch);
        var weighted = deliveries.Sum(d => d.NetKg * (batch.StartedAt - d.HarvestedAt).TotalHours);
        return weighted / deliveries.Sum(d => d.NetKg);
    }

    public static string VarietyOf(this Estate estate, Batch batch) =>
        estate.Groves[estate.Deliveries[batch.Deliveries[0]].Grove].Variety;

    public static Delivery[] DeliveriesOf(this Estate estate, Batch batch) =>
        [.. batch.Deliveries.Select(number => estate.Deliveries[number])];

    private static ImmutableArray<Destination> DestinationsOf(this Estate estate, string lot) =>
    [
        .. estate.ShipmentsOf(lot)
            .GroupBy(shipment => shipment.Customer)
            .Select(group => new Destination(
                estate.Customers[group.Key],
                group.Sum(shipment => shipment.Units),
                group.Max(shipment => shipment.On)))
            .OrderByDescending(destination => destination.Units)
            .ThenBy(destination => destination.Customer.Code, StringComparer.Ordinal),
    ];
}
