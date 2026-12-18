using FilamentWorkshop.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FilamentWorkshop.Infrastructure;

/// <summary>The only place where Web touches Infrastructure: registration and startup.</summary>
public static class InfrastructureRegistration
{
    public const string DatabaseFileName = "filament.db";

    /// <param name="dataDirectory">Absolute path of the directory that holds the SQLite file.</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string dataDirectory)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(dataDirectory, DatabaseFileName),
        }.ToString();

        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));
        services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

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
