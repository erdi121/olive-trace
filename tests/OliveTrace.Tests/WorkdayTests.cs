using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using OliveTrace.Core;

namespace OliveTrace.Tests;

/// <summary>From the truck to the recall, through the same forms that people use.</summary>
public sealed class WorkdayTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Fact]
    public async Task From_the_truck_to_the_recall()
    {
        using var operatorAtWork = await app.OperatorAsync();
        using var qualityManager = await app.QualityManagerAsync();

        // Olives arrive and are pressed.
        var received = await operatorAtWork.SubmitAsync(
            "/deliveries", "Record delivery",
            ("Grove", "G01"), ("HarvestedAt", "2026-12-01T06:30"), ("NetKg", "2000"));
        Assert.Contains("Received 2,000 kg of olives from Kodra e Madhe as D26-0145", received.Text);

        var pressed = await operatorAtWork.SubmitAsync(
            "/deliveries", "Record batch",
            ("Chosen", "D26-0145"), ("StartedAt", "2026-12-01T08:00"), ("FinishedAt", "2026-12-01T09:30"),
            ("TemperatureC", "26.5"), ("OilLitres", "400"), ("Tank", "T05"));
        Assert.Contains("Pressed D26-0145 into 400 litres, batch B26-0126", pressed.Text);

        // No bottle is filled before the lab result is in.
        var tooEarly = await operatorAtWork.OpenAsync("/cellar?tank=T05");
        Assert.Contains("Batch B26-0126 is not tested yet", tooEarly.Text);
        Assert.DoesNotContain("Fill lot", tooEarly.Text);

        var tested = await qualityManager.SubmitAsync(
            "/lab", "Record result",
            ("Batch", "B26-0126"), ("AcidityPct", "0.31"), ("PeroxideMeq", "5.5"), ("PolyphenolsMgKg", "412"));
        Assert.Contains("Tested batch B26-0126: acidity 0.31%", tested.Text);

        MoveClockTo("2026-12-01T10:00");
        var filled = await operatorAtWork.SubmitAsync(
            "/cellar?tank=T05", "Fill lot", ("Sku", "EV-500"), ("Units", "240"));
        Assert.Equal("/lots/L26-0125", filled.Address);
        Assert.Contains("0.31%", filled.Text);
        Assert.Contains("Kodra e Madhe", filled.Text);

        var moved = await operatorAtWork.SubmitAsync("/cellar?tank=T05", "Move oil", ("ToTank", "T06"), ("Litres", "100.5"));
        Assert.Equal("/cellar?tank=T06", moved.Address);
        Assert.Contains("from 1 pressing batch, with an average acidity of 0.31%", moved.Text);

        // Some bottles are sold.
        var shipped = await operatorAtWork.SubmitAsync(
            "/lots/l26-0125", "Record shipment", ("Customer", "C001"), ("Units", "60")); // small letters work too
        Assert.Contains("180 units are left", shipped.Text);
        var tooMany = await operatorAtWork.SubmitAsync(
            "/lots/L26-0125", "Record shipment", ("Customer", "C002"), ("Units", "181"));
        Assert.Contains("Only 180 units are left", tooMany.Text);

        // The olives turn out to be bad: block what is left and call the customer.
        var recall = await qualityManager.SubmitAsync(
            "/recall?delivery=D26-0145", "Block 1 lot", ("Reason", "Pesticide found"));
        Assert.Contains("Delivery D26-0145 is in 1 lot", recall.Text);
        Assert.Contains(app.Estate.Customers["C001"].Name, recall.Text);
        Assert.Contains("Nothing from this delivery can be shipped any more", recall.Text);

        var refused = await operatorAtWork.ForgeAsync(
            "/lots/L26-0125?handler=ship", ("Customer", "C002"), ("Units", "10"));
        Assert.Contains("This lot is blocked: Recall of D26-0145. Pesticide found", refused.Text);

        // Visitors learn what to do, but not why.
        using var visitor = app.Visitor();
        var seen = await visitor.OpenAsync("/lots/L26-0125");
        Assert.Contains("must not be sold", seen.Text);
        Assert.DoesNotContain("Pesticide", seen.Text);

        // A second test finds nothing, so the rest can be sold after all.
        var released = await qualityManager.SubmitAsync(
            "/lots/L26-0125", "Release lot", ("Reason", "Second test found nothing"));
        Assert.Contains("In stock", released.Text);
        var sold = await operatorAtWork.SubmitAsync(
            "/lots/L26-0125", "Record shipment", ("Customer", "C002"), ("Units", "180"));
        Assert.Contains("Sold out", sold.Text);

        // The history shows who did what, and the chain still fits.
        var activity = await qualityManager.SubmitAsync("/activity", $"Check all {Count(app)} entries");
        Assert.Contains("Blocked lot L26-0125: Recall of D26-0145. Pesticide found", activity.Text);
        Assert.Contains("Mill operator", activity.Text);
        Assert.Contains($"All {Count(app)} entries are intact", activity.Text);

        var goodbye = await operatorAtWork.SubmitAsync("/cellar", "Sign out");
        Assert.Equal("/", goodbye.Address);
        Assert.StartsWith("/signin", (await operatorAtWork.OpenAsync("/cellar")).Address);
    }

    private static string Count(RunningApp app) =>
        app.App.Services.GetRequiredService<Ledger>().LastSequence.ToString("#,0", CultureInfo.InvariantCulture);

    private void MoveClockTo(string moment) =>
        app.Clock.StartAt(new DateTimeOffset(DateTime.Parse(moment, CultureInfo.InvariantCulture), TimeSpan.Zero));
}
