using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OliveTrace.Core;
using OliveTrace.Core.Operations;
using OliveTrace.Web.Security;

namespace OliveTrace.Web.Pages;

public sealed class CellarModel(Ledger ledger, TimeProvider clock) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Tank { get; set; }

    [BindProperty]
    public string? Sku { get; set; }

    [BindProperty]
    public int? Units { get; set; }

    [BindProperty]
    public string? ToTank { get; set; }

    [BindProperty]
    public decimal? Litres { get; set; }

    public IReadOnlyList<Problem> Problems { get; private set; } = [];

    public IEnumerable<Tank> Tanks => ledger.Estate.Tanks.Values;

    public Tank? Selected => Tank is null ? null : ledger.Estate.Tanks.GetValueOrDefault(Tank);

    public decimal TotalLitres => Tanks.Sum(tank => tank.Blend.Total);

    private DateTime Now => clock.GetLocalNow().DateTime;

    public BlendQuality? QualityOf(Tank tank) => ledger.Estate.QualityOf(tank.Blend);

    public string[] UntestedIn(Tank tank) => ledger.Estate.UntestedIn(tank.Blend);

    public IEnumerable<GroveShare> GrovesOf(Tank tank) => ledger.Estate.GrovesOf(tank.Blend);

    public IEnumerable<Product> ProductsFor(Tank tank) =>
        ledger.Estate.Products.Values.Where(product => product.Holds == tank.Holds);

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostBottleAsync(CancellationToken cancellation)
    {
        if (!User.IsInRole(Roles.Operator))
        {
            return Forbid();
        }

        var decision = await ledger.RecordAsync(
            User.Identity!.Name!, estate => estate.Bottle(new(Tank ?? "", Sku ?? "", Units ?? 0, Now)), cancellation);
        if (decision.IsAccepted && decision.Events[0] is LotBottled bottled)
        {
            return RedirectToPage("/Lots/Details", new { code = bottled.Lot });
        }

        Problems = decision.Problems;
        return Page();
    }

    public async Task<IActionResult> OnPostMoveAsync(CancellationToken cancellation)
    {
        if (!User.IsInRole(Roles.Operator))
        {
            return Forbid();
        }

        var decision = await ledger.RecordAsync(
            User.Identity!.Name!,
            estate => estate.Move(new(Tank ?? "", ToTank ?? "", Litres ?? 0, Now)),
            cancellation);
        if (decision.IsAccepted)
        {
            return RedirectToPage(new { tank = ToTank });
        }

        Problems = decision.Problems;
        return Page();
    }
}
