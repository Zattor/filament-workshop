using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FilamentWorkshop.Infrastructure.Accounts;

internal sealed class PasswordResetRepository(AppDbContext database) : IPasswordResetRepository
{
    public Task<PasswordReset?> FindByTokenHashAsync(string tokenHash) =>
        database.PasswordResets.SingleOrDefaultAsync(reset => reset.TokenHash == tokenHash);

    public async Task ReplaceAsync(PasswordReset reset)
    {
        await database.PasswordResets
            .Where(earlier => earlier.AccountId == reset.AccountId && earlier.UsedAt == null)
            .ExecuteDeleteAsync();
        database.PasswordResets.Add(reset);
        await database.SaveChangesAsync();
    }

    public async Task MarkUsedAsync(PasswordReset reset, DateTimeOffset usedAt)
    {
        reset.UsedAt = usedAt;
        await database.SaveChangesAsync();
    }
}
