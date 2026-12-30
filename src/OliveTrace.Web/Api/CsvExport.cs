using OliveTrace.Core;

namespace OliveTrace.Web.Api;

/// <summary>
/// Tables for a data warehouse. Names and columns follow the source files of the warehouse in
/// github.com/erdi121/olive-oil-analytics.
/// </summary>
public static class CsvExport
{
    public static readonly IReadOnlyDictionary<string, Func<Estate, string>> Tables =
        new Dictionary<string, Func<Estate, string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["deliveries"] = estate => Csv.Write(
                "delivery_no,grove_code,harvested_at,received_at,net_weight",
                estate.Deliveries.Values.Select(d => Row(d.Number, d.Grove, d.HarvestedAt, d.ReceivedAt, d.NetKg))),
            ["batches"] = estate => Csv.Write(
                "batch_no,started_at,finished_at,malaxing_temp_c,oil_litres",
                estate.Batches.Values.Select(b => Row(b.Number, b.StartedAt, b.FinishedAt, b.TemperatureC, b.OilLitres))),
            ["batch_deliveries"] = estate => Csv.Write(
                "batch_no,delivery_no",
                estate.Batches.Values.SelectMany(b => b.Deliveries.Select(delivery => Row(b.Number, delivery)))),
            ["lab_results"] = estate => Csv.Write(
                "batch_no,tested_on,acidity_pct,peroxide_meq,polyphenols_mg_kg",
                estate.Batches.Values.Where(b => b.Lab is not null).Select(b =>
                    Row(b.Number, b.Lab!.TestedOn, b.Lab.AcidityPct, b.Lab.PeroxideMeq, b.Lab.PolyphenolsMgKg))),
            ["lots"] = estate => Csv.Write(
                "lot_code,sku,tank_code,bottled_at,litres,units",
                estate.Lots.Values.Select(l => Row(l.Code, l.Sku, l.Tank, l.BottledAt, l.Blend.Total, l.Units))),
            ["lot_blends"] = estate => Csv.Write(
                "lot_code,batch_no,litres",
                estate.Lots.Values.SelectMany(l => l.Blend.LitresByBatch.Select(part => Row(l.Code, part.Key, part.Value)))),
            ["shipments"] = estate => Csv.Write(
                "shipment_no,invoice_no,customer_code,shipped_on,sku,lot_code,units",
                estate.Shipments.Values.SelectMany(shipments => shipments).Select(s =>
                    Row(s.Number, s.Invoice, s.Customer, s.On, estate.Lots[s.Lot].Sku, s.Lot, s.Units))),
        };

    private static object?[] Row(params object?[] cells) => cells;
}
