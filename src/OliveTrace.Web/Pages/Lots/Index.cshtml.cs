using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OliveTrace.Core;

namespace OliveTrace.Web.Pages.Lots;

public sealed class IndexModel(Ledger ledger) : PageModel
{
    private const int Shown = 60;

    [BindProperty(SupportsGet = true)]
    public string? Product { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; }

    public IReadOnlyList<Lot> Lots { get; private set; } = [];

    public int Total { get; private set; }

    public IEnumerable<Product> Products => ledger.Estate.Products.Values;

    public string NameOf(Lot lot) => ledger.Estate.Products[lot.Sku].Name;

    public void OnGet()
    {
        var found = ledger.Estate.Lots.Values
            .Where(lot => string.IsNullOrEmpty(Product) || lot.Sku == Product)
            .Where(lot => string.IsNullOrEmpty(Status) || Words.Status(lot) == Status)
            .OrderByDescending(lot => lot.BottledAt)
            .ThenByDescending(lot => lot.Code, StringComparer.Ordinal)
            .ToArray();
        Total = found.Length;
        Lots = [.. found.Take(Shown)];
    }
}
