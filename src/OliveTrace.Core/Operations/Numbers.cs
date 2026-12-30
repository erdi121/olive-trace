using System.Globalization;

namespace OliveTrace.Core.Operations;

/// <summary>Gives out the next number of a series, such as D26-0412 or L26-0133.</summary>
internal static class Numbers
{
    /// <summary>Deliveries and batches are numbered per crop year, which starts in October.</summary>
    public static string CropYear(DateTime day) => ((day.Month >= 10 ? day.Year : day.Year - 1) % 100).ToString("00", CultureInfo.InvariantCulture);

    public static string CalendarYear(DateTime day) => (day.Year % 100).ToString("00", CultureInfo.InvariantCulture);

    public static string Next(IEnumerable<string> existing, string prefix)
    {
        var last = existing
            .Where(number => number.StartsWith(prefix, StringComparison.Ordinal))
            .Select(number => int.Parse(number.AsSpan(prefix.Length), CultureInfo.InvariantCulture))
            .DefaultIfEmpty()
            .Max();
        return $"{prefix}{last + 1:0000}";
    }

    public static string NextShipment(string? last) =>
        $"S-{(last is null ? 0 : int.Parse(last.AsSpan(2), CultureInfo.InvariantCulture)) + 1:000000}";
}
