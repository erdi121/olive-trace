using System.Collections.Immutable;

namespace OliveTrace.Core;

/// <summary>
/// Oil from one or more pressing batches: how many litres of each. A blend never changes; adding
/// or taking oil gives a new one.
/// </summary>
/// <remarks>
/// A tank is well mixed, so whatever is taken out holds every batch in the same share as the tank.
/// Litres are kept to the millilitre, and the parts always add up to the total exactly.
/// </remarks>
public sealed class Blend
{
    private const decimal Millilitre = 0.001m;

    public static readonly Blend Empty = new(ImmutableSortedDictionary<string, decimal>.Empty);

    private Blend(ImmutableSortedDictionary<string, decimal> litresByBatch)
    {
        LitresByBatch = litresByBatch;
        Total = litresByBatch.Values.Sum();
    }

    public ImmutableSortedDictionary<string, decimal> LitresByBatch { get; }

    public decimal Total { get; }

    public bool IsEmpty => LitresByBatch.IsEmpty;

    public bool Contains(string batch) => LitresByBatch.ContainsKey(batch);

    public decimal LitresOf(string batch) => LitresByBatch.GetValueOrDefault(batch);

    /// <summary>The share of a batch in this blend, from 0 to 1.</summary>
    public decimal ShareOf(string batch) => Total == 0 ? 0 : LitresOf(batch) / Total;

    public Blend Add(string batch, decimal litres)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(litres);
        return new Blend(LitresByBatch.SetItem(batch, LitresOf(batch) + Round(litres)));
    }

    public Blend Add(Blend other)
    {
        var parts = LitresByBatch.ToBuilder();
        foreach (var (batch, litres) in other.LitresByBatch)
        {
            parts[batch] = LitresOf(batch) + litres;
        }

        return new Blend(parts.ToImmutable());
    }

    /// <summary>Takes oil out. Every batch gives the same share.</summary>
    public (Blend Taken, Blend Left) Take(decimal litres)
    {
        litres = Round(litres);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(litres);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(litres, Total);
        if (litres == Total)
        {
            return (this, Empty);
        }

        // Round every part down, then hand the missing millilitres to the parts that lost most by
        // rounding. Plain rounding could create or lose a few millilitres each time.
        var parts = LitresByBatch
            .Select(part =>
            {
                var exact = part.Value * litres / Total;
                var down = Math.Floor(exact / Millilitre) * Millilitre;
                return (Batch: part.Key, Litres: down, Lost: exact - down);
            })
            .ToArray();
        var missing = (int)((litres - parts.Sum(part => part.Litres)) / Millilitre);
        var topUp = parts
            .OrderByDescending(part => part.Lost)
            .ThenBy(part => part.Batch, StringComparer.Ordinal)
            .Take(missing)
            .Select(part => part.Batch)
            .ToHashSet();

        var taken = ImmutableSortedDictionary.CreateBuilder<string, decimal>();
        var left = LitresByBatch.ToBuilder();
        foreach (var part in parts)
        {
            var amount = part.Litres + (topUp.Contains(part.Batch) ? Millilitre : 0);
            if (amount == 0)
            {
                continue;
            }

            taken[part.Batch] = amount;
            left[part.Batch] -= amount;
            if (left[part.Batch] == 0)
            {
                left.Remove(part.Batch);
            }
        }

        return (new Blend(taken.ToImmutable()), new Blend(left.ToImmutable()));
    }

    private static decimal Round(decimal litres) => Math.Round(litres, 3, MidpointRounding.AwayFromZero);
}
