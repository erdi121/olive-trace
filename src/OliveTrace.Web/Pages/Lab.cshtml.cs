using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OliveTrace.Core;
using OliveTrace.Core.Operations;
using OliveTrace.Web.Security;

namespace OliveTrace.Web.Pages;

public sealed class LabModel(Ledger ledger, TimeProvider clock) : PageModel
{
    private const int Shown = 25;

    [BindProperty]
    public string? Batch { get; set; }

    [BindProperty]
    public decimal? AcidityPct { get; set; }

    [BindProperty]
    public decimal? PeroxideMeq { get; set; }

    [BindProperty]
    public int? PolyphenolsMgKg { get; set; }

    [TempData]
    public string? Recorded { get; set; }

    public IReadOnlyList<Problem> Problems { get; private set; } = [];

    public IReadOnlyList<Batch> Waiting =>
        [.. ledger.Estate.Batches.Values.Where(batch => batch.Lab is null).OrderBy(batch => batch.FinishedAt)];

    public IReadOnlyList<Batch> Latest =>
        [.. ledger.Estate.Batches.Values.Where(b => b.Lab is not null).OrderByDescending(b => b.FinishedAt).Take(Shown)];

    public string VarietyOf(Batch batch) => ledger.Estate.VarietyOf(batch);

    public string TanksWith(Batch batch) => string.Join(
        ", ", ledger.Estate.Tanks.Values.Where(tank => tank.Blend.Contains(batch.Number)).Select(tank => tank.Code));

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellation)
    {
        if (!User.IsInRole(Roles.Quality))
        {
            return Forbid();
        }

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var decision = await ledger.RecordAsync(
            User.Identity!.Name!,
            estate => estate.Test(new(Batch ?? "", today, AcidityPct ?? 0, PeroxideMeq ?? 0, PolyphenolsMgKg ?? -1)),
            cancellation);
        if (decision.IsAccepted)
        {
            Recorded = $"{Words.Describe(decision.Events[0], ledger.Estate)}.";
            return RedirectToPage();
        }

        Problems = decision.Problems;
        return Page();
    }
}
