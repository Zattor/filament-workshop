namespace FilamentWorkshop.Core.Operation;

/// <summary>The instance's database as the operator's commands deal with it.</summary>
public interface IInstanceDatabase
{
    /// <summary>Whether the database exists, that is whether the instance has started on this data at least once.</summary>
    bool Exists { get; }

    /// <summary>
    /// Backs the existing database up at once. The running instance need not be stopped for it,
    /// and the copy counts towards the same number of kept backups as the daily ones.
    /// </summary>
    /// <returns>The path of the new backup.</returns>
    string BackUpNow();
}
