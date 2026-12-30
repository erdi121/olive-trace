using System.Collections.Immutable;

namespace OliveTrace.Core.Operations;

public sealed record NewDelivery(string Grove, DateTime HarvestedAt, DateTime ReceivedAt, int NetKg);

public sealed record NewBatch(
    ImmutableArray<string> Deliveries,
    DateTime StartedAt,
    DateTime FinishedAt,
    decimal TemperatureC,
    int OilLitres,
    string Tank);

public sealed record NewLabResult(
    string Batch, DateOnly TestedOn, decimal AcidityPct, decimal PeroxideMeq, int PolyphenolsMgKg);

/// <summary>From the truck to the tank.</summary>
public static class HarvestOperations
{
    private const decimal KilogramsPerLitre = 0.916m;

    public static Decision Receive(this Estate estate, NewDelivery input) => new Checks()
        .That(estate.Groves.ContainsKey(input.Grove), nameof(input.Grove), "Choose a grove from the list.")
        .That(
            input.HarvestedAt <= input.ReceivedAt,
            nameof(input.HarvestedAt),
            "Olives cannot arrive before they are picked. Check both times.")
        .That(
            input.ReceivedAt - input.HarvestedAt <= TimeSpan.FromDays(5),
            nameof(input.HarvestedAt),
            "The picking time is more than 5 days ago. Check the date.")
        .That(
            input.NetKg is >= 100 and <= 30_000,
            nameof(input.NetKg),
            "Enter the weight in kilograms, between 100 and 30,000.")
        .Then(() =>
        [
            new DeliveryReceived(
                Numbers.Next(estate.Deliveries.Keys, $"D{Numbers.CropYear(input.ReceivedAt)}-"),
                input.Grove,
                input.HarvestedAt,
                input.ReceivedAt,
                input.NetKg),
        ]);

    public static Decision Press(this Estate estate, NewBatch input)
    {
        var known = input.Deliveries.Where(estate.Deliveries.ContainsKey).Select(n => estate.Deliveries[n]).ToArray();
        var kilograms = known.Sum(delivery => delivery.NetKg);
        var varieties = known.Select(delivery => estate.Groves[delivery.Grove].Variety).Distinct().Count();
        var tank = estate.Tanks.GetValueOrDefault(input.Tank);

        return new Checks()
            .That(known.Length > 0, nameof(input.Deliveries), "Choose at least one delivery.")
            .That(
                known.Length == input.Deliveries.Length && input.Deliveries.Distinct().Count() == known.Length,
                nameof(input.Deliveries),
                "One of the deliveries does not exist or is chosen twice.")
            .That(
                known.All(delivery => delivery.Batch is null),
                nameof(input.Deliveries),
                $"Already pressed: {string.Join(", ", known.Where(d => d.Batch is not null).Select(d => $"{d.Number} in {d.Batch}"))}.")
            .That(varieties <= 1, nameof(input.Deliveries), "A batch holds one olive variety only.")
            .That(
                known.All(delivery => delivery.ReceivedAt <= input.StartedAt),
                nameof(input.StartedAt),
                "Pressing cannot start before the olives arrive.")
            .That(input.StartedAt < input.FinishedAt, nameof(input.FinishedAt), "The end must be after the start.")
            .That(
                input.TemperatureC is >= 15 and <= 45,
                nameof(input.TemperatureC),
                "Enter a paste temperature between 15 and 45 °C.")
            .That(
                kilograms == 0 || YieldPct(input.OilLitres, kilograms) is >= 5 and <= 35,
                nameof(input.OilLitres),
                "This much oil does not fit the weight of the olives. A normal yield is 10 to 27%.")
            .CanReceive(tank, input.OilLitres, input.FinishedAt, nameof(input.Tank))
            .Then(() =>
            {
                var number = Numbers.Next(estate.Batches.Keys, $"B{Numbers.CropYear(input.StartedAt)}-");
                return
                [
                    new BatchPressed(
                        number, input.Deliveries, input.StartedAt, input.FinishedAt, input.TemperatureC, input.OilLitres),
                    new TankFilled(input.Tank, number, input.OilLitres, input.FinishedAt),
                ];
            });
    }

    public static Decision Test(this Estate estate, NewLabResult input)
    {
        var batch = estate.Batches.GetValueOrDefault(input.Batch);
        return new Checks()
            .That(batch is not null, nameof(input.Batch), "There is no batch with this number.")
            .That(batch?.Lab is null, nameof(input.Batch), "This batch already has a lab result.")
            .That(
                batch is null || input.TestedOn >= DateOnly.FromDateTime(batch.StartedAt),
                nameof(input.TestedOn),
                "The test cannot be older than the oil.")
            .That(
                input.AcidityPct is > 0 and <= 10,
                nameof(input.AcidityPct),
                "Enter the acidity in percent, for example 0.38.")
            .That(input.PeroxideMeq is > 0 and <= 100, nameof(input.PeroxideMeq), "Enter a peroxide value up to 100.")
            .That(
                input.PolyphenolsMgKg is >= 0 and <= 1500,
                nameof(input.PolyphenolsMgKg),
                "Enter the polyphenols in mg per kg, up to 1,500.")
            .Then(() =>
            [
                new BatchTested(input.Batch, input.TestedOn, input.AcidityPct, input.PeroxideMeq, input.PolyphenolsMgKg),
            ]);
    }

    private static decimal YieldPct(int litres, int kilograms) => 100 * litres * KilogramsPerLitre / kilograms;
}
