using System.Text.Json.Serialization;

namespace OliveTrace.Core;

/// <summary>What a tank holds and a product is filled with. Different kinds are never mixed.</summary>
public enum OilKind
{
    [JsonStringEnumMemberName("EV")]
    ExtraVirgin,

    [JsonStringEnumMemberName("EH")]
    EarlyHarvest,

    [JsonStringEnumMemberName("V")]
    Virgin,

    [JsonStringEnumMemberName("L")]
    Lampante,
}

public static class OilKinds
{
    /// <summary>EU limit for the free acidity of extra virgin oil, in percent.</summary>
    public const decimal ExtraVirginAcidity = 0.8m;

    /// <summary>EU limit for the free acidity of virgin oil, in percent.</summary>
    public const decimal VirginAcidity = 2.0m;

    /// <summary>EU limit for the peroxide value of virgin and extra virgin oil.</summary>
    public const decimal Peroxide = 20m;

    public static string Name(this OilKind kind) => kind switch
    {
        OilKind.ExtraVirgin => "Extra virgin",
        OilKind.EarlyHarvest => "Early harvest",
        OilKind.Virgin => "Virgin",
        OilKind.Lampante => "Lampante",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>The highest acidity that oil of this kind may have.</summary>
    public static decimal? AcidityLimit(this OilKind kind) => kind switch
    {
        OilKind.ExtraVirgin or OilKind.EarlyHarvest => ExtraVirginAcidity,
        OilKind.Virgin => VirginAcidity,
        _ => null,
    };

    /// <summary>
    /// Grades oil by its chemical values. The official grade also needs a taste panel, which this
    /// app does not cover.
    /// </summary>
    public static OilKind Grade(decimal acidityPct, decimal peroxideMeq) => (acidityPct, peroxideMeq) switch
    {
        ( <= ExtraVirginAcidity, <= Peroxide) => OilKind.ExtraVirgin,
        ( <= VirginAcidity, <= Peroxide) => OilKind.Virgin,
        _ => OilKind.Lampante,
    };
}
