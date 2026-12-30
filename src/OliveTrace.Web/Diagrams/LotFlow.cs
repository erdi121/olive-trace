using OliveTrace.Core;

namespace OliveTrace.Web.Diagrams;

/// <summary>Turns a trace into the ends of the flow diagram.</summary>
public static class LotFlow
{
    private const int MostTargets = 9;

    /// <summary>Visitors see countries. Only staff see the names of customers.</summary>
    public static FlowDiagram Of(LotTrace trace, bool showCustomers)
    {
        // Groves below one percent are drawn as one stream, or they would only be a row of hairlines.
        var small = trace.Groves.Where(share => share.Share < 0.01m).ToArray();
        var sources = trace.Groves
            .Except(small.Length > 1 ? small : [])
            .Select(share => Source(share.Grove.Name, share.Share))
            .ToList();
        if (small.Length > 1)
        {
            sources.Add(Source($"{small.Length} other groves", small.Sum(share => share.Share)));
        }

        static FlowNode Source(string name, decimal share) => new(name, Percent(share), (double)share, "oil");

        var destinations = trace.Destinations
            .GroupBy(d => showCustomers ? d.Customer.Name : d.Customer.Country)
            .Select(group => (Name: group.Key, Units: group.Sum(d => d.Units)))
            .OrderByDescending(d => d.Units)
            .ToArray();

        double units = trace.Lot.Units;
        FlowNode Target(string name, int count, string kind) => new(name, $"{count:#,0}", count / units, kind);

        var shown = destinations.Length > MostTargets ? MostTargets - 1 : destinations.Length;
        var targets = destinations.Take(shown).Select(d => Target(d.Name, d.Units, "sold")).ToList();
        if (shown < destinations.Length)
        {
            var rest = destinations.Skip(shown).ToArray();
            var word = showCustomers ? "other customers" : "other countries";
            targets.Add(Target($"{rest.Length} {word}", rest.Sum(d => d.Units), "sold"));
        }

        if (trace.Lot.UnitsInStock > 0)
        {
            targets.Add(Target("In stock", trace.Lot.UnitsInStock, "stock"));
        }

        return FlowDiagram.Create(sources, targets);
    }

    public static string Percent(decimal share) => share < 0.01m ? "<1%" : $"{100 * share:0}%";
}
