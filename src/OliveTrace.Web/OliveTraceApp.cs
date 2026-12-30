using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using OliveTrace.Core;
using OliveTrace.Postgres;
using OliveTrace.Web.Api;
using OliveTrace.Web.Security;

namespace OliveTrace.Web;

/// <summary>Puts the app together. The tests start the same app on a free port.</summary>
public static partial class OliveTraceApp
{
    public static async Task<WebApplication> CreateAsync(
        string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        CultureInfo.DefaultThreadCurrentCulture = Words.English;

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(OliveTraceApp).Assembly.GetName().Name,
        });

        AddStore(builder);
        AddSecurity(builder);
        builder.Services.AddRazorPages(options =>
        {
            options.Conventions.AuthorizeFolder("/", Policies.Staff);
            options.Conventions.AllowAnonymousToPage("/Index");
            options.Conventions.AllowAnonymousToPage("/Lots/Details");
            options.Conventions.AllowAnonymousToPage("/SignIn");
            options.Conventions.AllowAnonymousToPage("/Error");
        });
        // A field that is missing in a request is a mistake of the sender (400), not of the app (500).
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.RespectNullableAnnotations = true;
            options.SerializerOptions.RespectRequiredConstructorParameters = true;
        });
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        builder.Services.AddProblemDetails();
        builder.Services.AddHealthChecks();
        configure?.Invoke(builder);

        var app = builder.Build();
        app.UseMiddleware<SecurityHeaders>();
        // People get a page that helps them on. Programs get a short answer in JSON.
        app.UseWhen(
            context => context.Request.Path.StartsWithSegments("/api"),
            api => api.UseExceptionHandler().UseStatusCodePages());
        app.UseWhen(
            context => !context.Request.Path.StartsWithSegments("/api"),
            pages => pages.UseExceptionHandler("/error").UseStatusCodePagesWithReExecute("/error", "?status={0}"));
        app.UseStaticFiles();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapRazorPages();
        app.MapTraceApi();
        app.MapHealthChecks("/health");

        await LoadAsync(app);
        return app;
    }

    /// <summary>With a connection string, events are kept in PostgreSQL. Without one, in memory.</summary>
    private static void AddStore(WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<DemoClock>();
        builder.Services.AddSingleton<TimeProvider>(services => services.GetRequiredService<DemoClock>());
        builder.Services.AddSingleton<Ledger>();
        var connection = builder.Configuration.GetConnectionString("OliveTrace");
        if (string.IsNullOrEmpty(connection))
        {
            builder.Services.AddSingleton<IEventStore, InMemoryEventStore>();
        }
        else
        {
            builder.Services.AddPostgresEventStore(connection);
        }
    }

    private static void AddSecurity(WebApplicationBuilder builder)
    {
        builder.Services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.LoginPath = "/signin";
                options.ReturnUrlParameter = "returnUrl";
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
                options.Cookie.Name = "olivetrace";
                options.Cookie.SameSite = SameSiteMode.Lax;
            })
            .AddScheme<ApiKeyOptions, ApiKeyHandler>(ApiKeyHandler.SchemeName, options =>
                options.Key = builder.Configuration["ApiKey"]);

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Staff, policy => policy.RequireRole(Roles.Operator, Roles.Quality))
            .AddPolicy(Policies.Operator, policy => policy.RequireRole(Roles.Operator))
            .AddPolicy(Policies.Quality, policy => policy.RequireRole(Roles.Quality))
            .AddPolicy(Policies.Machine, policy => policy
                .AddAuthenticationSchemes(ApiKeyHandler.SchemeName)
                .RequireAuthenticatedUser());
    }

    private static async Task LoadAsync(WebApplication app)
    {
        if (app.Services.GetService<PostgresDatabase>() is { } database)
        {
            await database.PrepareAsync();
        }

        var ledger = app.Services.GetRequiredService<Ledger>();
        await ledger.CatchUpAsync();
        if (ledger.LastSequence == 0)
        {
            await SampleData.ImportAsync(app.Services.GetRequiredService<IEventStore>());
            await ledger.CatchUpAsync();
        }

        app.Services.GetRequiredService<DemoClock>().ContinueAfter(ledger.LastRecordedAt);
        LogLoaded(app.Logger, ledger.LastSequence, ledger.Estate.Lots.Count);
    }

    [LoggerMessage(LogLevel.Information, "Loaded {Events} events with {Lots} lots")]
    private static partial void LogLoaded(ILogger logger, long events, int lots);
}
