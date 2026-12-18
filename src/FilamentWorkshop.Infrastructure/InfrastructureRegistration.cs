using FilamentWorkshop.Core;
using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Catalog;
using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Infrastructure.Accounts;
using FilamentWorkshop.Infrastructure.Catalog;
using FilamentWorkshop.Infrastructure.Inventory;
using FilamentWorkshop.Infrastructure.Persistence;
using FilamentWorkshop.Infrastructure.Requests;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilamentWorkshop.Infrastructure;

/// <summary>The only place where Web touches Infrastructure: registration and startup.</summary>
public static class InfrastructureRegistration
{
    public const string DatabaseFileName = "filament.db";

    /// <summary>A device stays signed in this long without being used; every use starts the time anew.</summary>
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(90);

    /// <param name="dataDirectory">Absolute path of the directory that holds the SQLite file.</param>
    /// <param name="signInPath">The page a request without a session is sent to.</param>
    /// <param name="catalogSnapshot">Absolute path of the catalogue snapshot that ships with the application.</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string dataDirectory, string signInPath, string catalogSnapshot)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDirectory, DatabaseFileName),
        }.ToString();

        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
        services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

        // The keys that protect the session cookies live with the data, so sessions survive a new container.
        services.AddDataProtection()
            .SetApplicationName("FilamentWorkshop")
            .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys")));

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = signInPath;
            options.AccessDeniedPath = signInPath;
            options.ExpireTimeSpan = SessionLifetime;
            options.SlidingExpiration = true;
            options.Events.OnValidatePrincipal = Sessions.ValidateAsync;
        });
        services
            .AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = string.Empty; // any character; the name is no login
                options.Password.RequiredLength = AccountRules.MinimumPasswordLength;
                options.Password.RequiredUniqueChars = 1;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddUserManager<ClockedUserManager>()
            .AddSignInManager()
            .AddEntityFrameworkStores<AppDbContext>();

        services.AddScoped<IAccounts, IdentityAccounts>();
        services.AddScoped<IInvitationRepository, InvitationRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IFilamentRepository, FilamentRepository>();
        services.AddScoped<IRequestRepository, RequestRepository>();
        services.AddScoped<ICatalogRepository, CatalogRepository>();
        services.AddSingleton<ICatalogSource>(new OpenFilamentDatabaseSnapshot(catalogSnapshot));

        return services;
    }

    /// <summary>Creates the data directory if needed and applies pending migrations.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;

        Directory.CreateDirectory(Path.GetDirectoryName(database.GetDbConnection().DataSource)!);
        await database.MigrateAsync();
    }
}
