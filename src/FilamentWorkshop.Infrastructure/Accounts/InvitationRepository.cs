using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FilamentWorkshop.Infrastructure.Accounts;

internal sealed class InvitationRepository(AppDbContext database) : IInvitationRepository
{
    public Task<Invitation?> FindByTokenHashAsync(string tokenHash) =>
        database.Invitations.SingleOrDefaultAsync(invitation => invitation.TokenHash == tokenHash);

    public Task<Invitation?> FindAsync(Guid id) =>
        database.Invitations.SingleOrDefaultAsync(invitation => invitation.Id == id);

    public async Task<IReadOnlyList<Invitation>> ListUnredeemedAsync()
    {
        // Sorted here: SQLite cannot order by an instant with an offset.
        var unredeemed = await database.Invitations.Where(invitation => invitation.RedeemedAt == null).ToListAsync();
        return [.. unredeemed.OrderBy(invitation => invitation.ExpiresAt)];
    }

    public async Task AddAsync(Invitation invitation)
    {
        database.Invitations.Add(invitation);
        await database.SaveChangesAsync();
    }

    public async Task MarkRedeemedAsync(Invitation invitation, DateTimeOffset redeemedAt)
    {
        invitation.RedeemedAt = redeemedAt;
        await database.SaveChangesAsync();
    }

    public async Task RemoveAsync(Invitation invitation)
    {
        database.Invitations.Remove(invitation);
        await database.SaveChangesAsync();
    }

    public Task RemoveAllAsync() => database.Invitations.ExecuteDeleteAsync();
}
