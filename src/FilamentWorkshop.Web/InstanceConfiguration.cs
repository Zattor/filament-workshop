using FilamentWorkshop.Infrastructure.Backups;

namespace FilamentWorkshop.Web;

/// <summary>Settings read the same way by the running instance and by the operator's commands.</summary>
public static class InstanceConfiguration
{
    /// <summary>Absolute path of the directory that holds the database, the keys and, unless set otherwise, the backups.</summary>
    /// <param name="contentRoot">The directory a relative setting is resolved against.</param>
    public static string DataDirectory(IConfiguration configuration, string contentRoot) =>
        Path.GetFullPath(configuration["DataDirectory"] ?? "data", contentRoot);

    /// <summary>The address friends reach the instance at; links the instance hands out are built from it.</summary>
    public static PublicAddress PublicAddress(IConfiguration configuration)
    {
        if (!Uri.TryCreate(configuration["PublicUrl"], UriKind.Absolute, out var publicUrl)
            || publicUrl.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException(
                "Set PublicUrl to the public address of the instance, for example https://filament.example.org.");
        }

        return new PublicAddress(publicUrl);
    }

    /// <summary>One time zone per instance; an unknown id stops the start.</summary>
    public static TimeZoneInfo TimeZone(IConfiguration configuration) =>
        TimeZoneInfo.FindSystemTimeZoneById(configuration["TimeZone"] ?? "Europe/Berlin");

    /// <summary>
    /// Absolute path of the catalogue snapshot. It ships with the application, and the catalogue is never fetched from third parties.
    /// </summary>
    public static string CatalogSnapshot(IConfiguration configuration) =>
        Path.GetFullPath(
            configuration["CatalogSnapshot"] ?? Path.Combine("Catalog", "open-filament-database.json.gz"),
            AppContext.BaseDirectory);

    /// <summary>Where backups go (a relative directory counts from the data directory) and how many are kept.</summary>
    public static BackupSettings Backups(IConfiguration configuration, string dataDirectory)
    {
        var directory = configuration["BackupDirectory"] is { Length: > 0 } configured
            ? Path.GetFullPath(configured, dataDirectory)
            : BackupSettings.DefaultDirectory(dataDirectory);

        var keep = BackupSettings.DefaultKeep;
        if (configuration["BackupCount"] is { Length: > 0 } count && (!int.TryParse(count, out keep) || keep < 1))
        {
            throw new InvalidOperationException("Set BackupCount to the number of backups to keep, at least 1.");
        }

        return new BackupSettings(directory, keep);
    }
}
