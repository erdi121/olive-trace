using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OliveTrace.Core;
using OliveTrace.Core.Operations;
using OliveTrace.Web.Security;

namespace OliveTrace.Web.Pages;

public sealed class DeliveriesModel(Ledger ledger, TimeProvider clock) : PageModel
{
    private const int Shown = 25;

    [BindProperty]
    public string? Grove { get; set; }

    [BindProperty]
    public DateTime? HarvestedAt { get; set; }

    [BindProperty]
    public int? NetKg { get; set; }

    [BindProperty]
    public string[] Chosen { get; set; } = [];

    [BindProperty]
    public DateTime? StartedAt { get; set; }

    [BindProperty]
    public DateTime? FinishedAt { get; set; }

    [BindProperty]
    public decimal? TemperatureC { get; set; }

    [BindProperty]
    public int? OilLitres { get; set; }

    [BindProperty]
    public string? Tank { get; set; }

    [TempData]
    public string? Recorded { get; set; }

    public IReadOnlyList<Problem> Problems { get; private set; } = [];

    /// <summary>To the minute, like the times in the form.</summary>
    public DateTime Now
    {
        get
        {
            var now = clock.GetLocalNow().DateTime;
            return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMinute));
        }
    }

    public IReadOnlyList<Delivery> Waiting =>
        [.. ledger.Estate.Deliveries.Values.Where(delivery => delivery.Batch is null).OrderBy(d => d.HarvestedAt)];

    public IReadOnlyList<Delivery> Latest =>
        [.. ledger.Estate.Deliveries.Values.OrderByDescending(delivery => delivery.ReceivedAt).Take(Shown)];

    public IEnumerable<Grove> Groves => ledger.Estate.Groves.Values;

    public IEnumerable<Tank> Tanks => ledger.Estate.Tanks.Values.Where(tank => tank.Room >= 1);

    public Grove GroveOf(Delivery delivery) => ledger.Estate.Groves[delivery.Grove];

    /// <summary>From the tree to the press, or until now.</summary>
    public double HoursWaited(Delivery delivery)
    {
        var until = delivery.Batch is null ? Now : ledger.Estate.Batches[delivery.Batch].StartedAt;
        return (until - delivery.HarvestedAt).TotalHours;
    }

    public void OnGet()
    {
    }

    public Task<IActionResult> OnPostReceiveAsync(CancellationToken cancellation) => RecordAsync(
        estate => estate.Receive(new(Grove ?? "", HarvestedAt ?? default, Now, NetKg ?? 0)),
        cancellation);

    public Task<IActionResult> OnPostPressAsync(CancellationToken cancellation) => RecordAsync(
        estate => estate.Press(new(
            [.. Chosen],
            StartedAt ?? default,
            FinishedAt ?? default,
            TemperatureC ?? 0,
            OilLitres ?? 0,
            Tank ?? "")),
        cancellation);

    private async Task<IActionResult> RecordAsync(Func<Estate, Decision> operation, CancellationToken cancellation)
    {
        if (!User.IsInRole(Roles.Operator))
        {
            return Forbid();
        }

        var decision = await ledger.RecordAsync(User.Identity!.Name!, operation, cancellation);
        if (decision.IsAccepted)
        {
            Recorded = $"{Words.Describe(decision.Events[0], ledger.Estate)}.";
            return RedirectToPage();
        }

        Problems = decision.Problems;
        return Page();
    }
}
