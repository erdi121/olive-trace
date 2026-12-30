namespace OliveTrace.Web.Security;

public static class Roles
{
    public const string Operator = "Mill operator";
    public const string Quality = "Quality manager";
}

public static class Policies
{
    /// <summary>Everyone who works at the estate. Only they see customers.</summary>
    public const string Staff = "Staff";

    /// <summary>Records deliveries, bottling and shipments.</summary>
    public const string Operator = "Operator";

    /// <summary>Records lab results, blocks and releases lots.</summary>
    public const string Quality = "Quality";

    /// <summary>Other programs, with an API key.</summary>
    public const string Machine = "Machine";
}
