using System.Globalization;
using FilamentWorkshop.Core;
using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Catalog;
using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Infrastructure;
using FilamentWorkshop.Web;
using FilamentWorkshop.Web.Components;
using Microsoft.AspNetCore.Authorization;

// Numbers and dates are German, whatever the host or the browser prefers.
var german = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentCulture = german;
CultureInfo.DefaultThreadCurrentUICulture = german;

// A command for the operator runs on the same data and services as the instance, then ends.
var command = OperatorCommands.From(args);
if (command is not null && !command.IsValid(Console.Out))
{
    return 1;
}

var builder = WebApplication.CreateBuilder(command is null ? args : []);

// Logs go to stdout only.
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole();
if (command is not null)
{
    // The command's own output is what the operator reads.
    builder.Logging.SetMinimumLevel(LogLevel.Warning);
}

var dataDirectory = Path.GetFullPath(
    builder.Configuration["DataDirectory"] ?? "data",
    builder.Environment.ContentRootPath);

// One time zone per instance; an unknown id stops the start.
var timeZone = TimeZoneInfo.FindSystemTimeZoneById(builder.Configuration["TimeZone"] ?? "Europe/Berlin");

// The address friends reach the instance at; links the instance hands out are built from it.
if (!Uri.TryCreate(builder.Configuration["PublicUrl"], UriKind.Absolute, out var publicUrl)
    || publicUrl.Scheme is not ("http" or "https"))
{
    throw new InvalidOperationException(
        "Set PublicUrl to the public address of the instance, for example https://filament.example.org.");
}

builder.Services.AddSingleton(new PublicAddress(publicUrl));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(services => new InstanceClock(services.GetRequiredService<TimeProvider>(), timeZone));
// The catalogue ships with the application and is never fetched from third parties.
var catalogSnapshot = Path.GetFullPath(
    builder.Configuration["CatalogSnapshot"] ?? Path.Combine("Catalog", "open-filament-database.json.gz"),
    AppContext.BaseDirectory);

builder.Services.AddInfrastructure(dataDirectory, signInPath: "/login", catalogSnapshot);
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<CatalogService>();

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
builder.Services.AddCascadingAuthenticationState();
// Static server rendering throughout; only the search with suggestions is interactive (ADR 0003).
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();

await app.Services.MigrateDatabaseAsync();

if (command is not null)
{
    return await command.RunAsync(app.Services, Console.Out);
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
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

await app.RunAsync();
return 0;

public partial class Program;
