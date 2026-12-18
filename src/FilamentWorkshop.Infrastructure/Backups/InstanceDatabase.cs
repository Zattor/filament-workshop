using FilamentWorkshop.Core.Operation;

namespace FilamentWorkshop.Infrastructure.Backups;

internal sealed class InstanceDatabase(DatabaseBackups backups) : IInstanceDatabase
{
    public bool Exists => File.Exists(backups.DatabasePath);

    public string BackUpNow() => backups.Create(BackupKind.Manual);
}
