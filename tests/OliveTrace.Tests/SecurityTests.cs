using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;

namespace OliveTrace.Tests;

public sealed class SecurityTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public void Only_these_addresses_are_open_to_everyone()
    {
        var open = ((IEndpointRouteBuilder)app.App).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint =>
                endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
                || endpoint.Metadata.GetMetadata<IAuthorizeData>() is null)
            .Select(endpoint => endpoint.RoutePattern.RawText!.Trim('/').ToLowerInvariant())
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(["", "api/lots/{code}", "error", "health", "index", "lots/{code}", "signin"], open);
    }

    [Theory]
    [InlineData("/cellar")]
    [InlineData("/lots")]
    [InlineData("/deliveries")]
    [InlineData("/lab")]
    [InlineData("/recall?delivery=D26-0035")]
    [InlineData("/activity")]
    public async Task Visitors_are_asked_to_sign_in_and_then_get_the_page(string page)
    {
        using var visitor = app.Visitor();

        var asked = await visitor.OpenAsync(page);
        Assert.StartsWith("/signin?returnUrl=", asked.Address);

        var after = await visitor.SubmitAsync(asked.Address, "Continue as quality manager");
        Assert.Equal(page, after.Address);
    }

    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("//example.com/")]
    [InlineData("/\\example.com/")]
    public async Task Signing_in_never_leads_to_another_site(string returnUrl)
    {
        using var visitor = app.Visitor();

        var answer = await visitor.SubmitAsync(
            $"/signin?returnUrl={Uri.EscapeDataString(returnUrl)}", "Continue as mill operator");

        Assert.Equal("/cellar", answer.Address);
    }

    [Theory]
    [InlineData("/lots/L26-0110?handler=block", "Reason=Test")]
    [InlineData("/recall?handler=block&delivery=D26-0035", "Reason=Test")]
    [InlineData("/lab", "Batch=B26-0124&AcidityPct=0.3&PeroxideMeq=5&PolyphenolsMgKg=300")]
    public async Task An_operator_cannot_do_the_work_of_the_quality_manager(string action, string fields)
    {
        using var staff = await app.OperatorAsync();
        await IsRefused(staff, action, fields);
    }

    [Theory]
    [InlineData("/lots/L26-0110?handler=ship", "Customer=C001&Units=1")]
    [InlineData("/cellar?handler=bottle&tank=T01", "Sku=EV-500&Units=10")]
    [InlineData("/cellar?handler=move&tank=T01", "ToTank=T05&Litres=10")]
    [InlineData("/deliveries?handler=receive", "Grove=G01&HarvestedAt=2026-12-01T06:00&NetKg=500")]
    [InlineData("/deliveries?handler=press", "Chosen=D26-0142&StartedAt=2026-12-01T06:00&FinishedAt=2026-12-01T07:00&TemperatureC=27&OilLitres=800&Tank=T05")]
    public async Task A_quality_manager_cannot_do_the_work_of_an_operator(string action, string fields)
    {
        using var staff = await app.QualityManagerAsync();
        await IsRefused(staff, action, fields);
    }

    [Fact]
    public async Task A_form_from_another_site_is_refused()
    {
        using var staff = await app.OperatorAsync();
        var before = app.Estate.Lots["L26-0110"].UnitsInStock;

        var answer = await staff.PostAsync("/lots/L26-0110?handler=ship", ("Customer", "C001"), ("Units", "1"));

        Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
        Assert.Contains("The form is too old", answer.Text);
        Assert.Equal(before, app.Estate.Lots["L26-0110"].UnitsInStock);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/lots/L26-0110")]
    [InlineData("/cellar?tank=T01")]
    [InlineData("/recall?delivery=D26-0035")]
    [InlineData("/no-such-page")]
    public async Task Pages_load_nothing_from_elsewhere_and_run_no_scripts(string page)
    {
        using var staff = await app.OperatorAsync();

        var answer = await staff.OpenAsync(page);

        Assert.StartsWith("default-src 'self'; script-src 'none'", answer.Raw.Headers.GetValues("Content-Security-Policy").Single());
        Assert.DoesNotContain("<script", answer.Html);
        Assert.DoesNotContain(" style=", answer.Html); // the browser would ignore it because of the policy
        Assert.DoesNotContain("src=\"http", answer.Html);
    }

    [Fact]
    public async Task What_people_type_is_shown_as_text()
    {
        using var staff = await app.QualityManagerAsync();
        const string Typed = "<img src=x onerror=alert(1)>";

        var answer = await staff.SubmitAsync("/lots/L26-0111", "Block lot", ("Reason", Typed));

        Assert.True(app.Estate.Lots["L26-0111"].IsBlocked);
        Assert.DoesNotContain("<img src=x", answer.Html);
        Assert.Contains("&lt;img src=x", answer.Html);
    }

    private async Task IsRefused(Browser staff, string action, string fields)
    {
        var before = app.Estate;
        var form = fields.Split('&').Select(field => field.Split('=')).Select(pair => (pair[0], pair[1])).ToArray();

        var answer = await staff.ForgeAsync(action, form);

        Assert.Equal(HttpStatusCode.Forbidden, answer.Status);
        Assert.Contains("Your role cannot do this", answer.Text);
        Assert.Same(before, app.Estate); // nothing was recorded
    }
}
