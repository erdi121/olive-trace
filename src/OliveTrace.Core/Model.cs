using System.Collections.Immutable;

namespace OliveTrace.Core;

public sealed record Grove(
    string Code, string Name, string Area, string Variety, decimal Hectares, int DistanceKm);

public sealed record Product(string Sku, string Name, OilKind Holds, decimal LitresPerUnit, int UnitsPerCarton);

public sealed record Customer(string Code, string Name, string Country);

/// <summary>One truck of olives from one grove.</summary>
public sealed record Delivery(
    string Number, string Grove, DateTime HarvestedAt, DateTime ReceivedAt, int NetKg, string? Batch = null);

public sealed record LabResult(DateOnly TestedOn, decimal AcidityPct, decimal PeroxideMeq, int PolyphenolsMgKg)
{
    public OilKind Grade => OilKinds.Grade(AcidityPct, PeroxideMeq);
}

/// <summary>Olives from one or more deliveries, pressed together.</summary>
public sealed record Batch(
    string Number,
    ImmutableArray<string> Deliveries,
    DateTime StartedAt,
    DateTime FinishedAt,
    decimal TemperatureC,
    int OilLitres,
    LabResult? Lab = null);

public sealed record Tank(string Code, int CapacityLitres, OilKind Holds, Blend Blend, DateTime? LastMovementAt = null)
{
    public decimal Room => CapacityLitres - Blend.Total;
}

/// <summary>Bottles or tins filled in one go from one tank. The code is printed on every unit.</summary>
public sealed record Lot(
    string Code,
    string Sku,
    string Tank,
    DateTime BottledAt,
    int Units,
    Blend Blend,
    int UnitsShipped = 0,
    string? BlockedBecause = null)
{
    public int UnitsInStock => Units - UnitsShipped;

    public bool IsBlocked => BlockedBecause is not null;
}

public sealed record Shipment(
    string Number, string? Invoice, string Lot, string Customer, int Units, DateOnly On);
