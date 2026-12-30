using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OliveTrace.Core;
using OliveTrace.Core.Operations;
using OliveTrace.Web.Security;

namespace OliveTrace.Web.Pages;

public sealed class RecallModel(Ledger ledger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Delivery { get; set; }

    [BindProperty]
    public string? Reason { get; set; }

    public RecallReport? Report { get; private set; }

    public string? Message { get; private set; }

    public IReadOnlyList<Problem> Problems { get; private set; } = [];

    /// <summary>Deliveries that are worth a look: their oil is in lots with stock left.</summary>
    public IReadOnlyList<string> Suggestions { get; private set; } = [];

    public void OnGet() => Find();

    public IActionResult OnGetCustomers()
    {
        Find();
        if (Report is null)
        {
            return NotFound();
        }

        var csv = Csv.Write(
            "customer_code,customer,country,units,lots",
            Report.Notices.Select(notice => new object?[]
            {
                notice.Customer.Code, notice.Customer.Name, notice.Customer.Country, notice.Units, string.Join(' ', notice.Lots),
            }));
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", $"recall-{Report.Delivery.Number}.csv");
    }

    public async Task<IActionResult> OnPostBlockAsync(CancellationToken cancellation)
    {
        if (!User.IsInRole(Roles.Quality))
        {
            return Forbid();
        }

        var decision = await ledger.RecordAsync(
            User.Identity!.Name!,
            estate => estate.Block(
                [
                    .. (estate.Recall(Delivery ?? "")?.Lots ?? [])
                        .Where(affected => affected.Lot is { UnitsInStock: > 0, IsBlocked: false })
                        .Select(affected => affected.Lot.Code),
                ],
                string.IsNullOrWhiteSpace(Reason) ? "" : $"Recall of {Delivery}. {Reason.Trim()}"),
            cancellation);
        if (decision.IsAccepted)
        {
            return RedirectToPage(new { delivery = Delivery });
        }

        Find();
        Problems = decision.Problems;
        return Page();
    }

    private void Find()
    {
        var estate = ledger.Estate;
        Suggestions =
        [
            .. estate.Lots.Values
                .Where(lot => lot.UnitsInStock > 0 && lot.UnitsShipped > 0)
                .OrderByDescending(lot => lot.BottledAt)
                .Select(lot => lot.Blend.LitresByBatch.MaxBy(part => part.Value).Key)
                .Select(batch => estate.Batches[batch].Deliveries[0])
                .Distinct()
                .Take(3),
        ];

        Delivery = Delivery?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(Delivery))
        {
            Report = estate.Recall(Delivery);
            Message = Report is null ? $"There is no delivery {Delivery}. The number looks like D26-0123." : null;
        }
    }
}
