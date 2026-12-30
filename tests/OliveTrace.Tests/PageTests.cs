using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using OliveTrace.Core;

namespace OliveTrace.Tests;

/// <summary>What visitors and staff see, asked over HTTP like a browser does.</summary>
public sealed partial class PageTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task A_visitor_finds_a_bottle_by_its_code()
    {
        using var visitor = app.Visitor();

        var answer = await visitor.OpenAsync("/?code=%20l26-0110%20"); // typed carelessly

        Assert.Equal("/lots/L26-0110", answer.Address);
        Assert.Contains("Extra Virgin 500 ml", answer.Text);
        Assert.Contains("Gurra", answer.Text);
    }

    [Fact]
    public async Task An_unknown_code_is_explained()
    {
        using var visitor = app.Visitor();

        var answer = await visitor.OpenAsync("/?code=L99-0001");

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Contains("There is no lot L99-0001", answer.Text);
    }

    [Fact]
    public async Task Customers_are_shown_to_staff_only()
    {
        var lot = app.Estate.Lots["L26-0094"];
        var customers = app.Estate.ShipmentsOf(lot.Code).Select(s => app.Estate.Customers[s.Customer].Name).ToArray();
        Assert.NotEmpty(customers);

        using var visitor = app.Visitor();
        foreach (var page in new[] { "/", $"/lots/{lot.Code}", $"/api/lots/{lot.Code}" })
        {
            var html = (await visitor.OpenAsync(page)).Html;
            Assert.All(customers, customer => Assert.DoesNotContain(customer, html));
        }

        using var staff = await app.OperatorAsync();
        var seen = await staff.OpenAsync($"/lots/{lot.Code}");
        Assert.All(customers, customer => Assert.Contains(customer, seen.Html));
    }

    [Fact]
    public async Task Every_link_works()
    {
        using var staff = await app.QualityManagerAsync();
        var seen = new HashSet<string> { "/" };
        var open = new Queue<string>(seen);
        while (open.TryDequeue(out var page) && seen.Count < 400)
        {
            var answer = await staff.OpenAsync(page);
            Assert.True(answer.Status == HttpStatusCode.OK, $"{page} answers {(int)answer.Status}");
            foreach (Match link in Link().Matches(answer.Html))
            {
                var target = WebUtility.HtmlDecode(link.Groups[1].Value).Split('#')[0];
                if (target.StartsWith('/') && seen.Add(target))
                {
                    open.Enqueue(target);
                }
            }
        }

        Assert.Contains("/lab", seen);
        Assert.Contains("/activity", seen);
        Assert.True(seen.Count > 100, $"Only {seen.Count} links were found.");
    }

    [Theory]
    [InlineData("/activity", 22_922, 22_883)]
    [InlineData("/activity?to=100", 100, 61)]
    [InlineData("/activity?to=10", 10, 1)]
    [InlineData("/activity?to=-5", 1, 1)]
    public async Task The_history_can_be_read_page_by_page(string page, int newest, int oldest)
    {
        using var staff = await app.OperatorAsync();

        var numbers = Entry().Matches((await staff.OpenAsync(page)).Html)
            .Select(match => int.Parse(match.Groups[1].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture))
            .ToArray();

        Assert.Equal(Enumerable.Range(oldest, newest - oldest + 1).Reverse(), numbers);
    }

    [Fact]
    public async Task A_wrong_address_gets_a_page_that_helps()
    {
        using var visitor = app.Visitor();

        var answer = await visitor.OpenAsync("/no-such-page");

        Assert.Equal(HttpStatusCode.NotFound, answer.Status);
        Assert.Contains("This page does not exist", answer.Text);
    }

    [Fact]
    public async Task The_demo_goes_on_the_morning_after_the_last_event()
    {
        using var visitor = app.Visitor();

        Assert.Contains("today is 1 December 2026", (await visitor.OpenAsync("/")).Text);
    }

    [Fact]
    public async Task The_recall_list_opens_as_a_table()
    {
        using var staff = await app.QualityManagerAsync();
        var report = app.Estate.Recall("D26-0035")!;

        var answer = await staff.OpenAsync("/recall?handler=customers&delivery=D26-0035");

        var lines = answer.Html.TrimEnd().Split('\n');
        Assert.Equal("text/csv", answer.Raw.Content.Headers.ContentType?.MediaType);
        Assert.Equal("customer_code,customer,country,units,lots", lines[0]);
        Assert.Equal(report.Notices.Length, lines.Length - 1);
        Assert.Equal(report.UnitsShipped, lines.Skip(1).Sum(line => int.Parse(line.Split(',')[3], CultureInfo.InvariantCulture)));
    }

    [GeneratedRegex("<tr>\\s*<td class=\"n\">([0-9,]+)</td>")]
    private static partial Regex Entry();

    [GeneratedRegex("<a [^>]*href=\"([^\"]+)\"")]
    private static partial Regex Link();
}
