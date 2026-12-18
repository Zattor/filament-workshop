using FilamentWorkshop.Infrastructure.Backups;

namespace FilamentWorkshop.Web;

/// <summary>Settings read the same way by the running instance and by the operator's commands.</summary>
public static class InstanceConfiguration
{
    /// <summary>Absolute path of the directory that holds the database, the keys and, unless set otherwise, the backups.</summary>
    /// <param name="contentRoot">The directory a relative setting is resolved against.</param>
    public static string DataDirectory(IConfiguration configuration, string contentRoot) =>
        Path.GetFullPath(configuration["DataDirectory"] ?? "data", contentRoot);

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
