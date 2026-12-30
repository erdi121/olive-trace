using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OliveTrace.Web.Api;

namespace OliveTrace.Tests;

public sealed class ApiTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task Everyone_can_trace_a_bottle()
    {
        using var anyone = app.Program(key: null);

        var origin = await anyone.GetFromJsonAsync<LotOrigin>("/api/lots/l26-0110");

        Assert.Equal("L26-0110", origin!.Lot);
        Assert.Equal("Gurra", origin.Groves[0].Name);
        Assert.InRange(origin.Groves.Sum(grove => grove.SharePct), 99.8m, 100.2m); // each share is rounded
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("wrong")]
    public async Task Everything_else_needs_the_key(string? key)
    {
        using var stranger = app.Program(key);

        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/api/recalls/D26-0035")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/api/export/shipments.csv")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.PostAsJsonAsync("/api/deliveries", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.PostAsJsonAsync("/api/shipments", new { })).StatusCode);
    }

    [Fact]
    public async Task A_recall_lists_lots_and_customers()
    {
        using var program = app.Program();

        var answer = await program.GetFromJsonAsync<RecallAnswer>("/api/recalls/D26-0035");

        Assert.Equal(9, answer!.Lots.Count);
        Assert.Equal(answer.UnitsShipped, answer.Customers.Sum(customer => customer.Units));
    }

    [Fact]
    public async Task The_weighbridge_records_a_delivery()
    {
        using var program = app.Program();

        var response = await program.PostAsJsonAsync("/api/deliveries", new
        {
            grove = "G01",
            harvestedAt = "2026-12-01T06:00:00",
            receivedAt = "2026-12-01T07:15:00",
            netKg = 3_200,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var number = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("number").GetString();
        Assert.Equal(3_200, app.Estate.Deliveries[number!].NetKg);
        Assert.Equal(HttpStatusCode.OK, (await program.GetAsync(response.Headers.Location)).StatusCode);
    }

    [Fact]
    public async Task Broken_rules_are_reported_by_field()
    {
        using var program = app.Program();

        var response = await program.PostAsJsonAsync(
            "/api/shipments", new { lot = "L26-0110", customer = "C999", units = 0, on = "2026-12-01" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("errors");
        Assert.Equal("Choose a customer from the list.", errors.GetProperty("Customer")[0].GetString());
        Assert.Equal("Enter a number above zero.", errors.GetProperty("Units")[0].GetString());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"grove":null,"harvestedAt":"2026-12-01T06:00:00","receivedAt":"2026-12-01T07:00:00","netKg":500}""")]
    [InlineData("""{"grove":"G01","harvestedAt":"yesterday","receivedAt":"2026-12-01T07:00:00","netKg":500}""")]
    [InlineData("not json")]
    public async Task Incomplete_requests_are_refused(string body)
    {
        using var program = app.Program();

        var response = await program.PostAsync(
            "/api/deliveries", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/api/lots/L99-0001")]
    [InlineData("/api/recalls/D99-0001")]
    [InlineData("/api/export/secrets.csv")]
    public async Task Unknown_things_are_not_found(string address)
    {
        using var program = app.Program();

        var response = await program.GetAsync(address);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task The_export_holds_every_row()
    {
        using var program = app.Program();
        var estate = app.Estate;
        var expected = new Dictionary<string, int>
        {
            ["deliveries"] = estate.Deliveries.Count,
            ["batches"] = estate.Batches.Count,
            ["batch_deliveries"] = estate.Deliveries.Values.Count(delivery => delivery.Batch is not null),
            ["lab_results"] = estate.Batches.Values.Count(batch => batch.Lab is not null),
            ["lots"] = estate.Lots.Count,
            ["lot_blends"] = estate.Lots.Values.Sum(lot => lot.Blend.LitresByBatch.Count),
            ["shipments"] = estate.Shipments.Values.Sum(shipments => shipments.Count),
        };
        Assert.Equal(expected.Keys.Order(), CsvExport.Tables.Keys.Order());

        foreach (var (table, rows) in expected)
        {
            var lines = (await program.GetStringAsync($"/api/export/{table}.csv")).TrimEnd('\n').Split('\n');
            Assert.Equal(rows, lines.Length - 1);
            Assert.All(lines, line => Assert.Equal(lines[0].Count(c => c == ','), line.Count(c => c == ',')));
        }
    }
}
