using System.Globalization;
using FilamentWorkshop.Core;
using FilamentWorkshop.Infrastructure;
using FilamentWorkshop.Web.Components;

// Numbers and dates are German, whatever the host or the browser prefers.
var german = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentCulture = german;
CultureInfo.DefaultThreadCurrentUICulture = german;

var builder = WebApplication.CreateBuilder(args);

// Logs go to stdout only.
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole();

var dataDirectory = Path.GetFullPath(
    builder.Configuration["DataDirectory"] ?? "data",
    builder.Environment.ContentRootPath);

// One time zone per instance; an unknown id stops the start.
var timeZone = TimeZoneInfo.FindSystemTimeZoneById(builder.Configuration["TimeZone"] ?? "Europe/Berlin");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(services => new InstanceClock(services.GetRequiredService<TimeProvider>(), timeZone));
builder.Services.AddInfrastructure(dataDirectory);
builder.Services.AddRequestLocalization(options =>
{
    options.SetDefaultCulture(german.Name);
    options.RequestCultureProviders.Clear();
});
builder.Services.AddRazorComponents();

var app = builder.Build();

await app.Services.MigrateDatabaseAsync();

app.UseRequestLocalization();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapHealthChecks("/health");
app.MapRazorComponents<App>();

await app.RunAsync();

public partial class Program;
