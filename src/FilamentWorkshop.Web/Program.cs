using System.Globalization;
using FilamentWorkshop.Core;
using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Catalog;
using FilamentWorkshop.Core.Circle;
using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Infrastructure;
using FilamentWorkshop.Web;
using FilamentWorkshop.Web.Components;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;

// Numbers and dates are German, whatever the host or the browser prefers.
var german = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentCulture = german;
CultureInfo.DefaultThreadCurrentUICulture = german;

// Commands of the operator, such as an immediate backup, run instead of the instance.
if (OperatorCommands.IsCommand(args))
{
    return await OperatorCommands.RunAsync(args);
}

var builder = WebApplication.CreateBuilder(args);

// Logs go to stdout only.
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole();

var dataDirectory = InstanceConfiguration.DataDirectory(builder.Configuration, builder.Environment.ContentRootPath);

var timeZone = InstanceConfiguration.TimeZone(builder.Configuration);
builder.Services.AddSingleton(InstanceConfiguration.PublicAddress(builder.Configuration));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(services => new InstanceClock(services.GetRequiredService<TimeProvider>(), timeZone));
// The catalogue ships with the application and is never fetched from third parties.
var catalogSnapshot = Path.GetFullPath(
    builder.Configuration["CatalogSnapshot"] ?? Path.Combine("Catalog", "open-filament-database.json.gz"),
    AppContext.BaseDirectory);

builder.Services.AddInfrastructure(dataDirectory, signInPath: "/login", catalogSnapshot, InstanceConfiguration.Backups(builder.Configuration, dataDirectory));
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<AccountDeletionService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<CircleService>();
builder.Services.AddScoped<RequestService>();

// Every page asks for a sign-in unless it says otherwise.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(OperatorOnly.Policy, policy => policy.RequireAuthenticatedUser().AddRequirements(new OperatorOnly()));
builder.Services.AddScoped<IAuthorizationHandler, OperatorOnlyHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ForbiddenIsNotFound>();
builder.Services.AddRequestLocalization(options =>
{
    options.SetDefaultCulture(german.Name);
    options.RequestCultureProviders.Clear();
});
// The instance speaks plain HTTP and sits behind a proxy that ends HTTPS. Its port is reachable only from the proxy
// (Caddy in the same Compose project, or the operator's own), whose address is not known in advance.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddCascadingAuthenticationState();
// Static server rendering throughout; only the search with suggestions is interactive (ADR 0003).
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();

if (await app.Services.MigrateDatabaseAsync() is { } backupBeforeMigration)
{
    app.Logger.LogInformation("Backed up the database to {Path} before migrating it.", backupBeforeMigration);
}

await using (var scope = app.Services.CreateAsyncScope())
{
    var started = TimeProvider.System.GetTimestamp();
    if (await scope.ServiceProvider.GetRequiredService<CatalogService>().ImportAsync())
    {
        app.Logger.LogInformation(
            "Imported the catalogue snapshot {Path} in {Seconds:0.0} s.",
            catalogSnapshot,
            TimeProvider.System.GetElapsedTime(started).TotalSeconds);
    }
    else if (!File.Exists(catalogSnapshot))
    {
        app.Logger.LogWarning("No catalogue snapshot at {Path}; adding filaments offers no suggestions from the catalogue.", catalogSnapshot);
    }
}

await using (var scope = app.Services.CreateAsyncScope())
{
    var token = await scope.ServiceProvider.GetRequiredService<AccountService>().IssueFirstInvitationAsync();
    if (token is not null)
    {
        app.Logger.LogInformation(
            "No account exists yet. Whoever redeems this invitation becomes the operator: {Link}",
            app.Services.GetRequiredService<PublicAddress>().InvitationLink(token));
    }
}

app.UseForwardedHeaders();
app.UseRequestLocalization();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets().AllowAnonymous();
app.MapHealthChecks("/health").AllowAnonymous();

// The instance opens on the inventory.
app.MapGet("/", () => Results.Redirect("/inventory"));

app.MapInventoryExport();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

await app.RunAsync();
return 0;

public partial class Program;
