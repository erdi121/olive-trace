using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OliveTrace.Core;
using OliveTrace.Core.Operations;
using OliveTrace.Web.Security;

namespace OliveTrace.Web.Pages.Lots;

public sealed class DetailsModel(Ledger ledger, TimeProvider clock) : PageModel
{
    public required LotTrace Trace { get; set; }

    public bool IsStaff { get; private set; }

    public IReadOnlyList<Problem> Problems { get; private set; } = [];

    public IEnumerable<Customer> Customers => ledger.Estate.Customers.Values;

    [BindProperty]
    public string? Customer { get; set; }

    [BindProperty]
    public int? Units { get; set; }

    [BindProperty]
    public string? Reason { get; set; }

    public IActionResult OnGet(string code) => Show(code);

    public Task<IActionResult> OnPostShipAsync(string code, CancellationToken cancellation) => RecordAsync(
        code,
        Roles.Operator,
        (estate, lot) => estate.Ship(new(lot, Customer ?? "", Units ?? 0, DateOnly.FromDateTime(clock.GetLocalNow().DateTime))),
        cancellation);

    public Task<IActionResult> OnPostBlockAsync(string code, CancellationToken cancellation) =>
        RecordAsync(code, Roles.Quality, (estate, lot) => estate.Block([lot], Reason ?? ""), cancellation);

    public Task<IActionResult> OnPostReleaseAsync(string code, CancellationToken cancellation) =>
        RecordAsync(code, Roles.Quality, (estate, lot) => estate.Release(lot, Reason ?? ""), cancellation);

    private async Task<IActionResult> RecordAsync(
        string code, string role, Func<Estate, string, Decision> operation, CancellationToken cancellation)
    {
        if (!User.IsInRole(role))
        {
            return Forbid();
        }

        code = code.ToUpperInvariant();
        var decision = await ledger.RecordAsync(User.Identity!.Name!, estate => operation(estate, code), cancellation);
        if (decision.IsAccepted)
        {
            return RedirectToPage(new { code });
        }

        Problems = decision.Problems;
        return Show(code);
    }

    private IActionResult Show(string code)
    {
        if (ledger.Estate.TraceLot(code.ToUpperInvariant()) is not { } trace)
        {
            return NotFound();
        }

        Trace = trace;
        IsStaff = User.IsInRole(Roles.Operator) || User.IsInRole(Roles.Quality);
        return Page();
    }
}
