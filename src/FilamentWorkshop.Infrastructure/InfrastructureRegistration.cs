using FilamentWorkshop.Core;
using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Catalog;
using FilamentWorkshop.Core.Circle;
using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Infrastructure.Accounts;
using FilamentWorkshop.Infrastructure.Backups;
using FilamentWorkshop.Infrastructure.Catalog;
using FilamentWorkshop.Infrastructure.Circle;
using FilamentWorkshop.Infrastructure.Inventory;
using FilamentWorkshop.Infrastructure.Persistence;
using FilamentWorkshop.Infrastructure.Push;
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
    /// <param name="backups">Where backups of the database go and how many are kept.</param>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string dataDirectory, string signInPath, string catalogSnapshot, BackupSettings backups)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath(dataDirectory),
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
        services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IFilamentRepository, FilamentRepository>();
        services.AddScoped<IRequestRepository, RequestRepository>();
        services.AddSingleton<IPushDelivery, NoPushDelivery>();
        services.AddScoped<ICatalogRepository, CatalogRepository>();
        services.AddScoped<ISharingRepository, SharingRepository>();
        services.AddSingleton<ICatalogSource>(new OpenFilamentDatabaseSnapshot(catalogSnapshot));

        services.AddSingleton(provider => new DatabaseBackups(DatabasePath(dataDirectory), backups, provider.GetRequiredService<TimeProvider>()));
        services.AddHostedService<DailyBackup>();

        return services;
    }

    /// <summary>
    /// Backs the database up at once, for the operator's command. The running instance need not be stopped for it.
    /// </summary>
    /// <returns>The path of the new backup, or null if there is no database to back up yet.</returns>
    public static string? BackUpNow(string dataDirectory, BackupSettings backups, TimeProvider time)
    {
        var database = DatabasePath(dataDirectory);
        return File.Exists(database) ? new DatabaseBackups(database, backups, time).Create(BackupKind.Manual) : null;
    }

    private static string DatabasePath(string dataDirectory) => Path.Combine(dataDirectory, DatabaseFileName);

    /// <summary>
    /// Creates the data directory if needed and applies pending migrations.
    /// An existing database is backed up first, so that a failed or unwanted migration can be undone by hand.
    /// </summary>
    /// <returns>The path of the backup made before migrating, or null if none was needed.</returns>
    public static async Task<string?> MigrateDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;
        var backups = scope.ServiceProvider.GetRequiredService<DatabaseBackups>();

        Directory.CreateDirectory(Path.GetDirectoryName(backups.DatabasePath)!);
        string? backup = null;
        if (File.Exists(backups.DatabasePath) && (await database.GetPendingMigrationsAsync()).Any())
        {
            backup = backups.Create(BackupKind.BeforeMigration);
        }

        await database.MigrateAsync();
        return backup;
    }
}
