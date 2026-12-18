using FilamentWorkshop.Core.Circle;
using FilamentWorkshop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FilamentWorkshop.Infrastructure.Circle;

internal sealed class SharingRepository(AppDbContext database) : ISharingRepository
{
    public async Task<Sharing> GetAsync(Guid ownerId) => new(
        ownerId,
        (await database.SharingExclusions
            .Where(exclusion => exclusion.OwnerId == ownerId)
            .Select(exclusion => exclusion.FriendId)
            .ToListAsync())
        .ToHashSet());

    public async Task ExcludeAsync(Guid ownerId, Guid friendId)
    {
        if (await IsExcludedAsync(ownerId, friendId))
        {
            return;
        }

        var entry = database.SharingExclusions.Add(new SharingExclusion { OwnerId = ownerId, FriendId = friendId });
        try
        {
            await database.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            entry.State = EntityState.Detached;
            if (!await IsExcludedAsync(ownerId, friendId))
            {
                throw;
            }

            // Another device took the friend out at the same moment; out is out.
        }
    }

    public async Task IncludeAsync(Guid ownerId, Guid friendId) =>
        await database.SharingExclusions
            .Where(exclusion => exclusion.OwnerId == ownerId && exclusion.FriendId == friendId)
            .ExecuteDeleteAsync();

    private async Task<bool> IsExcludedAsync(Guid ownerId, Guid friendId) =>
        await database.SharingExclusions.AsNoTracking()
            .AnyAsync(exclusion => exclusion.OwnerId == ownerId && exclusion.FriendId == friendId);
}
