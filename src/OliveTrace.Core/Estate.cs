using System.Collections.Immutable;

namespace OliveTrace.Core;

/// <summary>
/// The estate as it is after a number of events. It never changes: applying an event gives a new
/// estate, so a page can read one consistent state while someone else records a delivery.
/// </summary>
public sealed record Estate
{
    public static readonly Estate Empty = new();

    public ImmutableSortedDictionary<string, Grove> Groves { get; private init; } = Map<Grove>();

    public ImmutableSortedDictionary<string, Product> Products { get; private init; } = Map<Product>();

    public ImmutableSortedDictionary<string, Customer> Customers { get; private init; } = Map<Customer>();

    public ImmutableSortedDictionary<string, Delivery> Deliveries { get; private init; } = Map<Delivery>();

    public ImmutableSortedDictionary<string, Batch> Batches { get; private init; } = Map<Batch>();

    public ImmutableSortedDictionary<string, Tank> Tanks { get; private init; } = Map<Tank>();

    public ImmutableSortedDictionary<string, Lot> Lots { get; private init; } = Map<Lot>();

    /// <summary>Every shipment, by lot code.</summary>
    public ImmutableSortedDictionary<string, ImmutableList<Shipment>> Shipments { get; private init; } =
        Map<ImmutableList<Shipment>>();

    /// <summary>Which lots hold oil of a batch. A recall starts here.</summary>
    public ImmutableSortedDictionary<string, ImmutableSortedSet<string>> LotsByBatch { get; private init; } =
        Map<ImmutableSortedSet<string>>();

    public string? LastShipment { get; private init; }

    public Estate Apply(EstateEvent happened) => happened switch
    {
        GroveAdded e => this with
        {
            Groves = Groves.Add(e.Code, new(e.Code, e.Name, e.Area, e.Variety, e.Hectares, e.DistanceKm)),
        },
        TankAdded e => this with
        {
            Tanks = Tanks.Add(e.Code, new(e.Code, e.CapacityLitres, e.Holds, Blend.Empty)),
        },
        ProductAdded e => this with
        {
            Products = Products.Add(e.Sku, new(e.Sku, e.Name, e.Holds, e.LitresPerUnit, e.UnitsPerCarton)),
        },
        CustomerAdded e => this with { Customers = Customers.Add(e.Code, new(e.Code, e.Name, e.Country)) },
        DeliveryReceived e => this with
        {
            Deliveries = Deliveries.Add(e.Number, new(e.Number, e.Grove, e.HarvestedAt, e.ReceivedAt, e.NetKg)),
        },
        BatchPressed e => Press(e),
        BatchTested e => this with
        {
            Batches = Batches.SetItem(e.Batch, Batches[e.Batch] with
            {
                Lab = new(e.TestedOn, e.AcidityPct, e.PeroxideMeq, e.PolyphenolsMgKg),
            }),
        },
        TankFilled e => Change(Tanks[e.Tank], tank => tank.Blend.Add(e.Batch, e.Litres), e.At),
        OilMoved e => Move(e),
        OilLost e => Change(Tanks[e.Tank], tank => tank.Blend.Take(e.Litres).Left, e.At),
        LotBottled e => Bottle(e),
        LotShipped e => Ship(e),
        LotBlocked e => this with { Lots = Lots.SetItem(e.Lot, Lots[e.Lot] with { BlockedBecause = e.Reason }) },
        LotReleased e => this with { Lots = Lots.SetItem(e.Lot, Lots[e.Lot] with { BlockedBecause = null }) },
        _ => throw new NotSupportedException($"Unknown event {happened.GetType().Name}."),
    };

    private Estate Press(BatchPressed e) => this with
    {
        Batches = Batches.Add(
            e.Number,
            new(e.Number, e.Deliveries, e.StartedAt, e.FinishedAt, e.TemperatureC, e.OilLitres)),
        Deliveries = Deliveries.SetItems(e.Deliveries.Select(number =>
            KeyValuePair.Create(number, Deliveries[number] with { Batch = e.Number }))),
    };

    private Estate Move(OilMoved e)
    {
        var (taken, left) = Tanks[e.FromTank].Blend.Take(e.Litres);
        return Change(Tanks[e.FromTank], _ => left, e.At).Change(Tanks[e.ToTank], tank => tank.Blend.Add(taken), e.At);
    }

    private Estate Bottle(LotBottled e)
    {
        var (taken, left) = Tanks[e.Tank].Blend.Take(e.Litres);
        var lotsByBatch = LotsByBatch.ToBuilder();
        foreach (var batch in taken.LitresByBatch.Keys)
        {
            lotsByBatch[batch] = lotsByBatch.TryGetValue(batch, out var lots) ? lots.Add(e.Lot) : [e.Lot];
        }

        return Change(Tanks[e.Tank], _ => left, e.At) with
        {
            Lots = Lots.Add(e.Lot, new(e.Lot, e.Sku, e.Tank, e.At, e.Units, taken)),
            LotsByBatch = lotsByBatch.ToImmutable(),
        };
    }

    private Estate Ship(LotShipped e)
    {
        var lot = Lots[e.Lot];
        var shipment = new Shipment(e.Shipment, e.Invoice, e.Lot, e.Customer, e.Units, e.On);
        return this with
        {
            Lots = Lots.SetItem(e.Lot, lot with { UnitsShipped = lot.UnitsShipped + e.Units }),
            Shipments = Shipments.SetItem(e.Lot, ShipmentsOf(e.Lot).Add(shipment)),
            LastShipment = e.Shipment,
        };
    }

    public ImmutableList<Shipment> ShipmentsOf(string lot) => Shipments.GetValueOrDefault(lot) ?? [];

    private Estate Change(Tank tank, Func<Tank, Blend> change, DateTime at) => this with
    {
        Tanks = Tanks.SetItem(tank.Code, tank with { Blend = change(tank), LastMovementAt = at }),
    };

    private static ImmutableSortedDictionary<string, T> Map<T>() =>
        ImmutableSortedDictionary.Create<string, T>(StringComparer.Ordinal);
}
