using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OliveTrace.Core;
using OliveTrace.Web.Security;

namespace OliveTrace.Web.Pages;

public sealed class IndexModel(Ledger ledger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Code { get; set; }

    public string? Message { get; private set; }

    public required LotTrace Example { get; set; }

    public required IReadOnlyList<string> Suggestions { get; set; }

    public bool ShowCustomers { get; private set; }

    public IActionResult OnGet()
    {
        var estate = ledger.Estate;
        var code = Code?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(code))
        {
            if (estate.Lots.ContainsKey(code))
            {
                return RedirectToPage("/Lots/Details", new { code });
            }

            Message = $"There is no lot {code}. The code looks like L26-0123: the letter L, the year, and a number.";
        }

        ShowCustomers = User.IsInRole(Roles.Operator) || User.IsInRole(Roles.Quality);
        var bottled = estate.Lots.Values.Where(lot => estate.Products[lot.Sku].LitresPerUnit < 1).ToArray();
        Example = bottled
            .Where(lot => lot.UnitsShipped > lot.Units / 2)
            .TakeLast(20)
            .Select(lot => estate.TraceLot(lot.Code)!)
            .MaxBy(trace => trace.Groves.Length)!;
        Suggestions = [bottled[^12].Code, bottled[bottled.Length / 2].Code, bottled[9].Code];
        return Page();
    }
}
