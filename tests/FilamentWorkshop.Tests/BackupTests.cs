using FilamentWorkshop.Tests.Support;
using Microsoft.Data.Sqlite;

namespace FilamentWorkshop.Tests;

public class BackupTests
{
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    [Fact]
    public async Task A_new_instance_places_a_copy_of_its_database_in_the_backups_directory_that_opens_as_a_database()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();

        var backups = await WaitForBackupsAsync(instance, count: 1);

        var backup = Assert.Single(backups);
        Assert.Equal(Path.Combine(instance.DataDirectory, "backups"), Path.GetDirectoryName(backup));
        AssertOpensAsDatabase(backup);
    }

    [Fact]
    public async Task The_next_copy_follows_a_day_later()
    {
        await using var instance = TestInstance.Start(now: new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero));
        await WaitForBackupsAsync(instance, count: 1);
        await WaitForNextDueAsync(instance, "2026-06-16 10:00:00Z");

        // A copy made too early would carry the instant a minute before the day was up in its name.
        instance.Clock.Advance(Day - TimeSpan.FromMinutes(1));
        instance.Clock.Advance(TimeSpan.FromMinutes(1));
        var backups = await WaitForBackupsAsync(instance, count: 2);

        Assert.Equal(["filament-20260615T100000Z-daily.db", "filament-20260616T100000Z-daily.db"], backups.Select(Path.GetFileName));
        AssertOpensAsDatabase(backups[1]);
    }

    [Fact]
    public async Task A_restart_within_the_day_makes_no_further_daily_copy()
    {
        await using var instance = TestInstance.Start();
        await WaitForBackupsAsync(instance, count: 1);

        instance.Clock.Advance(TimeSpan.FromHours(12));
        await instance.RestartAsync();
        await WaitForNextDueAsync(instance, "2026-06-16 10:00:00Z");
        Assert.Single(Backups(BackupDirectory(instance)));

        instance.Clock.Advance(TimeSpan.FromHours(12));
        await WaitForBackupsAsync(instance, count: 2);
    }

    [Fact]
    public async Task The_last_seven_backups_are_kept()
    {
        await using var instance = TestInstance.Start(now: new DateTimeOffset(2026, 6, 1, 3, 0, 0, TimeSpan.Zero));
        await WaitForBackupsAsync(instance, count: 1);

        for (var day = 2; day <= 9; day++)
        {
            instance.Clock.Advance(Day);
            await WaitForBackupsAsync(instance, count: Math.Min(day, 7), until: backups => backups[^1].Contains($"202606{day:00}T"));
        }

        var kept = Backups(BackupDirectory(instance)).Select(Path.GetFileName);
        Assert.Equal(Enumerable.Range(3, 7).Select(day => $"filament-202606{day:00}T030000Z-daily.db"), kept);
    }

    [Fact]
    public async Task The_operator_sets_how_many_backups_are_kept_and_where_they_go()
    {
        var elsewhere = Directory.CreateTempSubdirectory("filament-workshop-backups-").FullName;
        try
        {
            await using var instance = TestInstance.Start(settings: new Dictionary<string, string>
            {
                ["BackupCount"] = "2",
                ["BackupDirectory"] = elsewhere,
            });
            await WaitForBackupsAsync(instance, count: 1, directory: elsewhere);

            for (var day = 2; day <= 4; day++)
            {
                instance.Clock.Advance(Day);
                await WaitForBackupsAsync(instance, count: 2, directory: elsewhere, until: backups => backups[^1].Contains($"202606{14 + day:00}T"));
            }

            Assert.Empty(Backups(BackupDirectory(instance)));
        }
        finally
        {
            Directory.Delete(elsewhere, recursive: true);
        }
    }

    [Fact]
    public async Task Before_migrating_an_existing_database_at_the_start_the_instance_copies_it_as_it_was()
    {
        await using var instance = TestInstance.Start(prepareDataDirectory: LeaveAnOlderDatabase);

        var backups = await WaitForBackupsAsync(instance, count: 2);

        var beforeMigration = Assert.Single(backups, backup => backup.EndsWith("-before-migration.db"));
        Assert.Equal("from the older version", ReadMarker(beforeMigration));
        Assert.Single(backups, backup => backup.EndsWith("-daily.db"));
    }

    [Fact]
    public async Task A_start_without_pending_migrations_makes_no_copy_before_migrating()
    {
        await using var instance = TestInstance.Start();
        await WaitForBackupsAsync(instance, count: 1);

        // The copy before migrating is made during the start, before the restart returns.
        await instance.RestartAsync();

        Assert.DoesNotContain(Backups(BackupDirectory(instance)), backup => backup.EndsWith("-before-migration.db"));
    }

    [Fact]
    public async Task Copies_before_a_migration_count_towards_the_same_number_of_kept_backups()
    {
        await using var instance = TestInstance.Start(
            settings: new Dictionary<string, string> { ["BackupCount"] = "2" },
            prepareDataDirectory: LeaveAnOlderDatabase);
        await WaitForBackupsAsync(instance, count: 2);

        instance.Clock.Advance(Day);

        var backups = await WaitForBackupsAsync(instance, count: 2, until: backups => backups.All(backup => backup.EndsWith("-daily.db")));
        Assert.Equal(2, backups.Length);
    }

    [Fact]
    public async Task The_backup_command_makes_a_copy_at_once_while_the_instance_runs_and_keeps_to_the_same_number()
    {
        // The instance's clock lies in the past, so the copies it makes are older than the one the command makes now.
        await using var instance = TestInstance.Start(
            now: new DateTimeOffset(2020, 3, 1, 8, 0, 0, TimeSpan.Zero),
            settings: new Dictionary<string, string> { ["BackupCount"] = "3" });
        await instance.SignInOperatorAsync();
        await WaitForBackupsAsync(instance, count: 1);
        for (var day = 2; day <= 3; day++)
        {
            instance.Clock.Advance(Day);
            await WaitForBackupsAsync(instance, count: day);
        }

        var exitCode = await instance.RunCommandAsync("backup");

        Assert.Equal(0, exitCode);
        var backups = Backups(BackupDirectory(instance));
        Assert.Equal(["filament-20200302T080000Z-daily.db", "filament-20200303T080000Z-daily.db"], backups[..2].Select(Path.GetFileName));
        Assert.EndsWith("-manual.db", backups[2]);
        AssertOpensAsDatabase(backups[2]);
    }

    [Fact]
    public async Task The_backup_command_fails_without_a_database()
    {
        var dataDirectory = Directory.CreateTempSubdirectory("filament-workshop-tests-").FullName;
        try
        {
            var exitCode = await TestInstance.RunCommandAsync(dataDirectory, "backup");

            Assert.NotEqual(0, exitCode);
            Assert.Empty(Backups(Path.Combine(dataDirectory, "backups")));
        }
        finally
        {
            Directory.Delete(dataDirectory, recursive: true);
        }
    }

    [Theory]
    [InlineData("restore")]
    [InlineData("bakup")]
    public async Task An_unknown_command_is_refused(string command)
    {
        await using var instance = TestInstance.Start();
        await WaitForBackupsAsync(instance, count: 1);

        var exitCode = await instance.RunCommandAsync(command);

        Assert.NotEqual(0, exitCode);
        Assert.Single(Backups(BackupDirectory(instance)));
    }

    /// <summary>A database file the current version has not migrated yet, holding a row only the older version knew.</summary>
    private static void LeaveAnOlderDatabase(string dataDirectory)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(dataDirectory, "filament.db"), Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE marker (text TEXT); INSERT INTO marker VALUES ('from the older version');";
        command.ExecuteNonQuery();
    }

    private static string? ReadMarker(string backup)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backup, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT text FROM marker";
        return (string?)command.ExecuteScalar();
    }

    private static string BackupDirectory(TestInstance instance) => Path.Combine(instance.DataDirectory, "backups");

    /// <summary>The backups in the directory, oldest first.</summary>
    private static string[] Backups(string directory) =>
        Directory.Exists(directory) ? [.. Directory.GetFiles(directory, "*.db").Order(StringComparer.Ordinal)] : [];

    /// <summary>Waits until the directory holds exactly this many backups; the instance makes them in the background.</summary>
    private static async Task<string[]> WaitForBackupsAsync(TestInstance instance, int count, string? directory = null, Func<string[], bool>? until = null)
    {
        directory ??= BackupDirectory(instance);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            var backups = Backups(directory);
            if (backups.Length == count && (until?.Invoke(backups) ?? true))
            {
                return backups;
            }

            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail($"Expected {count} backups in {directory}, found: {string.Join(", ", backups.Select(Path.GetFileName))}");
            }

            await Task.Delay(20);
        }
    }

    /// <summary>
    /// Waits until the instance has logged when its next daily backup is due, which it does once it has settled
    /// whether a copy is due now: a deterministic sign that it is waiting for the clock.
    /// </summary>
    /// <param name="due">The instant in UTC, as the log writes it.</param>
    private static async Task WaitForNextDueAsync(TestInstance instance, string due)
    {
        var line = $"The next daily backup is due at {due}.";
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!instance.Log.Lines.Contains(line))
        {
            if (DateTime.UtcNow > deadline)
            {
                Assert.Fail($"The log does not say: {line}{Environment.NewLine}{string.Join(Environment.NewLine, instance.Log.Lines)}");
            }

            await Task.Delay(20);
        }
    }

    /// <summary>A backup is a complete SQLite database of its own, holding the instance's tables.</summary>
    private static void AssertOpensAsDatabase(string backup)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backup, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA integrity_check";
        Assert.Equal("ok", check.ExecuteScalar());
        check.CommandText = "SELECT count(*) FROM sqlite_master WHERE type = 'table'";
        Assert.True((long)check.ExecuteScalar()! > 1);
    }
}
