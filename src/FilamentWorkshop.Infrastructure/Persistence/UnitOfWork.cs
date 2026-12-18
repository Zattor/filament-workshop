using FilamentWorkshop.Core;

namespace FilamentWorkshop.Infrastructure.Persistence;

internal sealed class UnitOfWork(AppDbContext database) : IUnitOfWork
{
    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work)
    {
        // SQLite takes the write lock when the transaction begins, so two of these never interleave.
        await using var transaction = await database.Database.BeginTransactionAsync();
        var result = await work();
        await transaction.CommitAsync();
        return result;
    }
}
