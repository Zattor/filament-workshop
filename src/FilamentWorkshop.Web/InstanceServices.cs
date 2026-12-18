using FilamentWorkshop.Core;
using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Catalog;
using FilamentWorkshop.Core.Circle;
using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Infrastructure;

namespace FilamentWorkshop.Web;

/// <summary>
/// The services of an instance, registered the same way for the running instance and for the operator's commands.
/// Together with <see cref="InstanceConfiguration"/> and the start in <c>Program</c>, the only place where Web knows Infrastructure.
/// </summary>
public static class InstanceServices
{
    /// <summary>The page a request without a session is sent to.</summary>
    public const string SignInPath = "/login";

    public static IServiceCollection AddInstance(this IServiceCollection services, IConfiguration configuration, string dataDirectory)
    {
        var timeZone = InstanceConfiguration.TimeZone(configuration);
        // Read when first needed, so that a command which hands out no links runs without the setting.
        services.AddSingleton(_ => InstanceConfiguration.PublicAddress(configuration));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new InstanceClock(provider.GetRequiredService<TimeProvider>(), timeZone));

        services.AddInfrastructure(
            dataDirectory,
            SignInPath,
            InstanceConfiguration.CatalogSnapshot(configuration),
            InstanceConfiguration.Backups(configuration, dataDirectory));
        services.AddScoped<AccountService>();
        services.AddScoped<AccountDeletionService>();
        services.AddScoped<InventoryService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<CircleService>();
        services.AddScoped<RequestService>();
        return services;
    }
}
