using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace OliveTrace.Web.Pages;

[IgnoreAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ErrorModel : PageModel
{
    public string Heading { get; private set; } = "";

    public string Advice { get; private set; } = "";

    public void OnGet(int? status) => Explain(status);

    public void OnPost(int? status) => Explain(status);

    private void Explain(int? status) => (Heading, Advice) = status switch
    {
        404 => ("This page does not exist", "Check the address, or look the bottle up by the code on its label."),
        403 => ("Your role cannot do this", "Sign out and choose another role to continue."),
        400 => ("The form is too old", "Go back, reload the page and send it again."),
        _ => ("Something went wrong", "Nothing was recorded. Please try again."),
    };
}
