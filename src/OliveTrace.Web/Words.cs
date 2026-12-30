using System.Globalization;
using OliveTrace.Core;

namespace OliveTrace.Web;

/// <summary>Texts that several pages share.</summary>
public static class Words
{
    public static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-GB");

    public static string Day(DateTime time) => time.ToString("d MMMM yyyy", English);

    public static string Day(DateOnly day) => day.ToString("d MMMM yyyy", English);

    public static string Moment(DateTime time) => time.ToString("d MMM yyyy, HH:mm", English);

    /// <summary>"1 lot", "2 lots".</summary>
    public static string Count(int number, string one, string many) => $"{number:#,0} {(number == 1 ? one : many)}";

    public static string Status(Lot lot) => lot switch
    {
        { IsBlocked: true } => "Blocked",
        { UnitsInStock: 0 } => "Sold out",
        _ => "In stock",
    };

    /// <summary>What happened, as a sentence for the activity page.</summary>
    public static string Describe(EstateEvent happened, Estate estate) => happened switch
    {
        GroveAdded e => $"Added the grove {e.Name} in {e.Area}",
        TankAdded e => $"Added tank {e.Code} for {e.CapacityLitres:#,0} litres",
        ProductAdded e => $"Added the product {e.Name}",
        CustomerAdded e => $"Added the customer {e.Name}",
        DeliveryReceived e => $"Received {e.NetKg:#,0} kg of olives from {estate.Groves[e.Grove].Name} as {e.Number}",
        BatchPressed e => $"Pressed {string.Join(" and ", e.Deliveries)} into {e.OilLitres:#,0} litres, batch {e.Number}",
        BatchTested e => $"Tested batch {e.Batch}: acidity {e.AcidityPct:0.00}%",
        TankFilled e => $"Pumped {e.Litres:#,0} litres of batch {e.Batch} into tank {e.Tank}",
        OilMoved e => $"Moved {e.Litres:#,0} litres from tank {e.FromTank} to {e.ToTank}",
        OilLost e => $"Wrote off {e.Litres:#,0} litres in tank {e.Tank}: {e.Reason.ToLowerInvariant()}",
        LotBottled e => $"Filled {e.Units:#,0} units of {estate.Products[e.Sku].Name} from tank {e.Tank}, lot {e.Lot}",
        LotShipped e => $"Shipped {e.Units:#,0} units of lot {e.Lot} to {estate.Customers[e.Customer].Name}",
        LotBlocked e => $"Blocked lot {e.Lot}: {e.Reason}",
        LotReleased e => $"Released lot {e.Lot}: {e.Reason}",
        _ => happened.GetType().Name,
    };
}
