using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FilamentWorkshop.Infrastructure.Backups;

/// <summary>
/// Makes a daily backup while the instance runs, without cron or a script of the operator:
/// one as soon as no daily backup younger than a day is kept, then one a day.
/// </summary>
public sealed class DailyBackup(DatabaseBackups backups, TimeProvider time, ILogger<DailyBackup> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield(); // do not hold up the start of the instance

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = time.GetUtcNow();
            var newest = backups.Newest(BackupKind.Daily);
            var due = newest is null || now - newest >= Interval;

            // The wait starts before the copy, so that the next day counts from the moment the copy was due.
            var wait = Task.Delay(due ? Interval : newest!.Value + Interval - now, time, stoppingToken);
            if (due)
            {
                try
                {
                    var path = backups.Create(BackupKind.Daily);
                    logger.LogInformation("Made the daily backup {Path}.", path);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "The daily backup failed; the instance tries again in an hour.");
                    wait = Task.Delay(RetryAfterFailure, time, stoppingToken);
                }
            }

            try
            {
                await wait;
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
