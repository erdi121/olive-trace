using System.Globalization;

namespace OliveTrace.Web.Diagrams;

/// <summary>One end of a flow. Weight is its share of the whole, from 0 to 1.</summary>
public sealed record FlowNode(string Name, string Amount, double Weight, string Kind);

/// <summary>A node with its place in the drawing and the shape of its flow to the middle.</summary>
public sealed record FlowBand(FlowNode Node, double Top, double Height, double LabelY, string Path);

/// <summary>
/// Works out the drawing on a lot page: oil flows from the groves on the left into the lot in the
/// middle, and bottles flow out to customers on the right. The thickness shows the amount.
/// </summary>
public sealed class FlowDiagram
{
    public const double Width = 1080;
    public const double BarWidth = 12;
    public const double LeftBar = 212;
    public const double MiddleBar = 524;
    public const double RightBar = 836;

    private const double FlowHeight = 300;
    private const double SmallestSlot = 25; // room for one line of text
    private const double Gap = 6;
    private const double Margin = 34; // room for the name of the lot above the middle

    private FlowDiagram(double height, double middleTop, IReadOnlyList<FlowBand> sources, IReadOnlyList<FlowBand> targets)
    {
        Height = height;
        MiddleTop = middleTop;
        Sources = sources;
        Targets = targets;
    }

    public double Height { get; }

    public double MiddleTop { get; }

    public double MiddleHeight => FlowHeight;

    public IReadOnlyList<FlowBand> Sources { get; }

    public IReadOnlyList<FlowBand> Targets { get; }

    public static FlowDiagram Create(IReadOnlyList<FlowNode> sources, IReadOnlyList<FlowNode> targets)
    {
        var content = Math.Max(FlowHeight, Math.Max(SideHeight(sources), SideHeight(targets)));
        var middleTop = Margin + ((content - FlowHeight) / 2);
        return new FlowDiagram(
            content + Margin + 8,
            middleTop,
            Place(sources, content, middleTop, LeftBar + BarWidth, MiddleBar),
            Place(targets, content, middleTop, RightBar, MiddleBar + BarWidth));
    }

    /// <summary>A number for an SVG attribute, always with a decimal point.</summary>
    public static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static double Slot(FlowNode node) => Math.Max(node.Weight * FlowHeight, SmallestSlot);

    private static double SideHeight(IReadOnlyList<FlowNode> nodes) =>
        nodes.Sum(Slot) + (Gap * Math.Max(0, nodes.Count - 1));

    private static List<FlowBand> Place(
        IReadOnlyList<FlowNode> nodes, double content, double middleTop, double outerX, double innerX)
    {
        var bands = new List<FlowBand>(nodes.Count);
        var slotTop = Margin + ((content - SideHeight(nodes)) / 2);
        var middle = middleTop;
        foreach (var node in nodes)
        {
            var slot = Slot(node);
            var height = Math.Max(node.Weight * FlowHeight, 1.2);
            var top = slotTop + ((slot - height) / 2);
            bands.Add(new FlowBand(node, top, height, slotTop + (slot / 2), Ribbon(outerX, top, innerX, middle, height)));
            slotTop += slot + Gap;
            middle += node.Weight * FlowHeight;
        }

        return bands;
    }

    private static string Ribbon(double x1, double y1, double x2, double y2, double height)
    {
        var half = (x1 + x2) / 2;
        return $"M{N(x1)} {N(y1)}C{N(half)} {N(y1)} {N(half)} {N(y2)} {N(x2)} {N(y2)}V{N(y2 + height)}"
            + $"C{N(half)} {N(y2 + height)} {N(half)} {N(y1 + height)} {N(x1)} {N(y1 + height)}Z";
    }
}
