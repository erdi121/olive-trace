using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace OliveTrace.Core;

/// <summary>
/// Something that happened at the estate. Events are only ever added, never changed, so the
/// history of every bottle stays complete.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(GroveAdded), "grove-added")]
[JsonDerivedType(typeof(TankAdded), "tank-added")]
[JsonDerivedType(typeof(ProductAdded), "product-added")]
[JsonDerivedType(typeof(CustomerAdded), "customer-added")]
[JsonDerivedType(typeof(DeliveryReceived), "delivery-received")]
[JsonDerivedType(typeof(BatchPressed), "batch-pressed")]
[JsonDerivedType(typeof(BatchTested), "batch-tested")]
[JsonDerivedType(typeof(TankFilled), "tank-filled")]
[JsonDerivedType(typeof(OilMoved), "oil-moved")]
[JsonDerivedType(typeof(OilLost), "oil-lost")]
[JsonDerivedType(typeof(LotBottled), "lot-bottled")]
[JsonDerivedType(typeof(LotShipped), "lot-shipped")]
[JsonDerivedType(typeof(LotBlocked), "lot-blocked")]
[JsonDerivedType(typeof(LotReleased), "lot-released")]
public abstract record EstateEvent;

public sealed record GroveAdded(
    string Code, string Name, string Area, string Variety, decimal Hectares, int DistanceKm) : EstateEvent;

public sealed record TankAdded(string Code, int CapacityLitres, OilKind Holds) : EstateEvent;

public sealed record ProductAdded(
    string Sku, string Name, OilKind Holds, decimal LitresPerUnit, int UnitsPerCarton) : EstateEvent;

public sealed record CustomerAdded(string Code, string Name, string Country) : EstateEvent;

public sealed record DeliveryReceived(
    string Number, string Grove, DateTime HarvestedAt, DateTime ReceivedAt, int NetKg) : EstateEvent;

public sealed record BatchPressed(
    string Number,
    ImmutableArray<string> Deliveries,
    DateTime StartedAt,
    DateTime FinishedAt,
    decimal TemperatureC,
    int OilLitres) : EstateEvent;

public sealed record BatchTested(
    string Batch, DateOnly TestedOn, decimal AcidityPct, decimal PeroxideMeq, int PolyphenolsMgKg) : EstateEvent;

public sealed record TankFilled(string Tank, string Batch, decimal Litres, DateTime At) : EstateEvent;

public sealed record OilMoved(string FromTank, string ToTank, decimal Litres, DateTime At) : EstateEvent;

public sealed record OilLost(string Tank, decimal Litres, string Reason, DateTime At) : EstateEvent;

public sealed record LotBottled(
    string Lot, string Sku, string Tank, int Units, decimal Litres, DateTime At) : EstateEvent;

public sealed record LotShipped(
    string Shipment, string? Invoice, string Lot, string Customer, int Units, DateOnly On) : EstateEvent;

public sealed record LotBlocked(string Lot, string Reason) : EstateEvent;

public sealed record LotReleased(string Lot, string Reason) : EstateEvent;
