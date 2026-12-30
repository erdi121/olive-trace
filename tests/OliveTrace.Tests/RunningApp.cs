using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using OliveTrace.Core;
using OliveTrace.Web;
using OliveTrace.Web.Security;

namespace OliveTrace.Tests;

/// <summary>The whole app with the sample data, listening on a free port.</summary>
public sealed class RunningApp : IAsyncLifetime
{
    public const string ApiKey = "key-for-tests";

    public WebApplication App { get; private set; } = null!;

    public Estate Estate => App.Services.GetRequiredService<Ledger>().Estate;

    public DemoClock Clock => App.Services.GetRequiredService<DemoClock>();

    public async Task InitializeAsync()
    {
        App = await OliveTraceApp.CreateAsync(
            ["--urls", "http://127.0.0.1:0", "--environment", "Development", "--ApiKey", ApiKey]);
        await App.StartAsync();
    }

    public async Task DisposeAsync() => await App.DisposeAsync();

    /// <summary>A browser without a sign-in.</summary>
    public Browser Visitor() => new(new Uri(App.Urls.First()));

    public Task<Browser> OperatorAsync() => SignInAsync("Continue as mill operator");

    public Task<Browser> QualityManagerAsync() => SignInAsync("Continue as quality manager");

    /// <summary>Another program, which uses the API.</summary>
    public HttpClient Program(string? key = ApiKey)
    {
        var client = new HttpClient { BaseAddress = new Uri(App.Urls.First()) };
        if (key is not null)
        {
            client.DefaultRequestHeaders.Add(ApiKeyHandler.Header, key);
        }

        return client;
    }

    private async Task<Browser> SignInAsync(string button)
    {
        var browser = Visitor();
        var answer = await browser.SubmitAsync("/signin", button);
        Assert.Equal("/cellar", answer.Address);
        return browser;
    }
}

/// <summary>A page as the browser got it, with the address after redirects.</summary>
public sealed record Answer(HttpStatusCode Status, string Address, string Html, HttpResponseMessage Raw)
{
    /// <summary>The words on the page, without the markup.</summary>
    public string Text => WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(Html, "<[^>]+>", " "), @"\s+", " "));
}

/// <summary>Opens pages and sends the forms on them, like a browser with cookies.</summary>
public sealed partial class Browser(Uri address) : IDisposable
{
    private readonly HttpClient http = new() { BaseAddress = address };

    public async Task<Answer> OpenAsync(string page) => await ReadAsync(await http.GetAsync(page));

    /// <summary>Opens a page, fills in the form with this button and presses it.</summary>
    public async Task<Answer> SubmitAsync(string page, string button, params (string Name, string Value)[] fields)
    {
        var answer = await OpenAsync(page);
        var form = Form().Matches(answer.Html).Select(match => match.Value).FirstOrDefault(html => html.Contains($">{button}<"));
        Assert.True(form is not null, $"{answer.Address} has no button \"{button}\".");
        Assert.All(fields, field => Assert.Contains($"name=\"{field.Name}\"", form));

        var action = WebUtility.HtmlDecode(Action().Match(form!).Groups[1].Value);
        return await PostAsync(action.Length > 0 ? action : answer.Address, [.. fields, .. HiddenIn(form!)]);
    }

    /// <summary>Sends a form that the page does not offer. The token is a real one.</summary>
    public async Task<Answer> ForgeAsync(string action, params (string Name, string Value)[] fields) =>
        await PostAsync(action, [.. fields, .. HiddenIn((await OpenAsync("/")).Html)]);

    public async Task<Answer> PostAsync(string action, params (string Name, string Value)[] fields)
    {
        using var form = new FormUrlEncodedContent(fields.Select(field => KeyValuePair.Create(field.Name, field.Value)));
        return await ReadAsync(await http.PostAsync(action, form));
    }

    public void Dispose() => http.Dispose();

    private static IEnumerable<(string Name, string Value)> HiddenIn(string html) => Input().Matches(html)
        .Select(match => match.Value)
        .Where(input => input.Contains("type=\"hidden\""))
        .Select(input => (Name().Match(input).Groups[1].Value, WebUtility.HtmlDecode(Value().Match(input).Groups[1].Value)));

    private static async Task<Answer> ReadAsync(HttpResponseMessage response) => new(
        response.StatusCode,
        response.RequestMessage!.RequestUri!.PathAndQuery,
        await response.Content.ReadAsStringAsync(),
        response);

    [GeneratedRegex("<form.*?</form>", RegexOptions.Singleline)]
    private static partial Regex Form();

    [GeneratedRegex("<form[^>]* action=\"([^\"]*)\"")]
    private static partial Regex Action();

    [GeneratedRegex("<input[^>]*>")]
    private static partial Regex Input();

    [GeneratedRegex(" name=\"([^\"]*)\"")]
    private static partial Regex Name();

    [GeneratedRegex(" value=\"([^\"]*)\"")]
    private static partial Regex Value();
}
