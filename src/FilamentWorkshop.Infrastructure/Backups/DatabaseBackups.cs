using System.Globalization;
using Microsoft.Data.Sqlite;

namespace FilamentWorkshop.Infrastructure.Backups;

/// <summary>Why a backup was made. Every kind counts towards the same number of kept backups.</summary>
public enum BackupKind
{
    Daily,
    BeforeMigration,
    Manual,
}

/// <summary>Where backups go and how many are kept.</summary>
/// <param name="Directory">Absolute path of the directory that holds the backups.</param>
/// <param name="Keep">How many of the most recent backups are kept; older ones are deleted.</param>
public sealed record BackupSettings(string Directory, int Keep)
{
    public const int DefaultKeep = 7;

    /// <summary>The backups directory when none is configured: a subdirectory of the data directory.</summary>
    public static string DefaultDirectory(string dataDirectory) => Path.Combine(dataDirectory, "backups");
}

/// <summary>
/// Consistent copies of the SQLite file, made with SQLite's online backup while the instance keeps running.
/// A backup is named after the instant it was made (UTC) and its kind, for example
/// <c>filament-20260615T100000Z-daily.db</c>, so that the names sort by age.
/// </summary>
public sealed class DatabaseBackups(string databasePath, BackupSettings settings, TimeProvider time)
{
    private const string Prefix = "filament-";
    private const string Extension = ".db";
    private const string TimestampFormat = "yyyyMMdd'T'HHmmss'Z'";

    /// <summary>How the kind of a backup shows in its file name.</summary>
    private static readonly IReadOnlyDictionary<BackupKind, string> Suffixes = new Dictionary<BackupKind, string>
    {
        [BackupKind.Daily] = "daily",
        [BackupKind.BeforeMigration] = "before-migration",
        [BackupKind.Manual] = "manual",
    };

    public string DatabasePath => databasePath;

    /// <summary>Copies the database, then deletes the oldest backups beyond the number kept.</summary>
    /// <returns>The path of the new backup.</returns>
    public string Create(BackupKind kind)
    {
        Directory.CreateDirectory(settings.Directory);
        var path = Path.Combine(settings.Directory, $"{Prefix}{time.GetUtcNow().UtcDateTime.ToString(TimestampFormat, CultureInfo.InvariantCulture)}-{Suffix(kind)}{Extension}");
        var partial = path + ".partial";

        // A half-written file must never look like a backup, so the copy only gets its name once it is complete.
        try
        {
            using (var source = Open(databasePath, SqliteOpenMode.ReadOnly))
            using (var destination = Open(partial, SqliteOpenMode.ReadWriteCreate))
            {
                source.Open();
                destination.Open();
                source.BackupDatabase(destination);
            }

            File.Move(partial, path, overwrite: true);
        }
        finally
        {
            File.Delete(partial);
        }

        Prune();
        return path;
    }

    /// <summary>When the most recent backup of this kind was made, or null if none is kept.</summary>
    public DateTimeOffset? Newest(BackupKind kind) =>
        Existing()
            .Select(file => Parse(file))
            .Where(backup => backup?.Kind == kind)
            .Max(backup => backup?.MadeAt);

    private void Prune()
    {
        foreach (var file in Existing().OrderDescending(StringComparer.Ordinal).Skip(settings.Keep))
        {
            File.Delete(file);
        }
    }

    /// <summary>The backups in the directory; other files the operator keeps there are left alone.</summary>
    private IEnumerable<string> Existing() =>
        Directory.Exists(settings.Directory)
            ? Directory.EnumerateFiles(settings.Directory, Prefix + "*" + Extension).Where(file => Parse(file) is not null)
            : [];

    private static (DateTimeOffset MadeAt, BackupKind Kind)? Parse(string file)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        if (!name.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = name[Prefix.Length..].Split('-', 2);
        if (parts.Length != 2
            || !DateTime.TryParseExact(parts[0], TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var madeAt))
        {
            return null;
        }

        var kind = Suffixes.FirstOrDefault(entry => entry.Value == parts[1]);
        return kind.Value is null ? null : (new DateTimeOffset(madeAt, TimeSpan.Zero), kind.Key);
    }

    private static string Suffix(BackupKind kind) => Suffixes[kind];

    private static SqliteConnection Open(string path, SqliteOpenMode mode) =>
        new(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());
}
