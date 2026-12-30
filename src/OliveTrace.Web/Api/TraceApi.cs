using Microsoft.AspNetCore.Http.HttpResults;
using OliveTrace.Core;
using OliveTrace.Core.Operations;
using OliveTrace.Web.Security;

namespace OliveTrace.Web.Api;

/// <summary>The API for other programs. Tracing a bottle is public; everything else needs a key.</summary>
public static class TraceApi
{
    public static void MapTraceApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/lots/{code}", TraceLot);

        var machine = api.MapGroup("").RequireAuthorization(Policies.Machine);
        machine.MapGet("/recalls/{delivery}", Recall);
        machine.MapPost("/deliveries", ReceiveDelivery);
        machine.MapPost("/shipments", ShipLot);
        machine.MapGet("/export/{table}.csv", Export);
    }

    private static Results<Ok<LotOrigin>, NotFound> TraceLot(string code, Ledger ledger) =>
        ledger.Estate.TraceLot(code.ToUpperInvariant()) is { } trace
            ? TypedResults.Ok(LotOrigin.From(trace))
            : TypedResults.NotFound();

    private static Results<Ok<RecallAnswer>, NotFound> Recall(string delivery, Ledger ledger) =>
        ledger.Estate.Recall(delivery.ToUpperInvariant()) is { } report
            ? TypedResults.Ok(RecallAnswer.From(report))
            : TypedResults.NotFound();

    private static async Task<Results<Created<DeliveryReceived>, ValidationProblem>> ReceiveDelivery(
        NewDelivery input, Ledger ledger, CancellationToken cancellation)
    {
        var decision = await ledger.RecordAsync("API", estate => estate.Receive(input), cancellation);
        return decision.IsAccepted && decision.Events[0] is DeliveryReceived received
            ? TypedResults.Created($"/api/recalls/{received.Number}", received)
            : TypedResults.ValidationProblem(decision.ToErrors());
    }

    private static async Task<Results<Created<LotShipped>, ValidationProblem>> ShipLot(
        NewShipment input, Ledger ledger, CancellationToken cancellation)
    {
        var decision = await ledger.RecordAsync("API", estate => estate.Ship(input), cancellation);
        return decision.IsAccepted && decision.Events[0] is LotShipped shipped
            ? TypedResults.Created($"/api/lots/{shipped.Lot}", shipped)
            : TypedResults.ValidationProblem(decision.ToErrors());
    }

    private static Results<ContentHttpResult, NotFound> Export(string table, Ledger ledger) =>
        CsvExport.Tables.TryGetValue(table, out var write)
            ? TypedResults.Content(write(ledger.Estate), "text/csv; charset=utf-8")
            : TypedResults.NotFound();

    private static Dictionary<string, string[]> ToErrors(this Decision decision) => decision.Problems
        .GroupBy(problem => problem.Field)
        .ToDictionary(group => group.Key, group => group.Select(problem => problem.Message).ToArray());
}

/// <summary>What everyone may know about a bottle: where the oil comes from, not who bought it.</summary>
public sealed record LotOrigin(
    string Lot,
    string Product,
    DateOnly BottledOn,
    bool IsBlocked,
    decimal? AcidityPct,
    int? PolyphenolsMgKg,
    double AverageHoursToPress,
    IReadOnlyList<OriginGrove> Groves)
{
    public static LotOrigin From(LotTrace trace) => new(
        trace.Lot.Code,
        trace.Product.Name,
        DateOnly.FromDateTime(trace.Lot.BottledAt),
        trace.Lot.IsBlocked,
        trace.Quality is null ? null : Math.Round(trace.Quality.AcidityPct, 2),
        trace.Quality is null ? null : (int)Math.Round(trace.Quality.PolyphenolsMgKg),
        Math.Round(trace.AverageHoursToPress, 1),
        [.. trace.Groves.Select(share => new OriginGrove(
            share.Grove.Name, share.Grove.Area, share.Grove.Variety, Math.Round(100 * share.Share, 1)))]);
}

public sealed record OriginGrove(string Name, string Area, string Variety, decimal SharePct);

public sealed record RecallAnswer(
    string Delivery,
    string Grove,
    int UnitsInStock,
    int UnitsShipped,
    IReadOnlyList<RecallLot> Lots,
    IReadOnlyList<RecallCustomer> Customers)
{
    public static RecallAnswer From(RecallReport report) => new(
        report.Delivery.Number,
        report.Grove.Name,
        report.UnitsInStock,
        report.UnitsShipped,
        [.. report.Lots.Select(affected => new RecallLot(
            affected.Lot.Code,
            affected.Product.Name,
            affected.Lot.UnitsInStock,
            affected.Lot.UnitsShipped,
            affected.Lot.IsBlocked,
            Math.Round(100 * affected.SuspectShare, 2)))],
        [.. report.Notices.Select(notice => new RecallCustomer(
            notice.Customer.Code, notice.Customer.Name, notice.Units, notice.Lots))]);
}

public sealed record RecallLot(
    string Lot, string Product, int UnitsInStock, int UnitsShipped, bool IsBlocked, decimal SuspectSharePct);

public sealed record RecallCustomer(string Code, string Name, int Units, IReadOnlyList<string> Lots);
