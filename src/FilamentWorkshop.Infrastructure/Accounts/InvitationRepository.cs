using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FilamentWorkshop.Infrastructure.Accounts;

internal sealed class InvitationRepository(AppDbContext database) : IInvitationRepository
{
    public Task<Invitation?> FindByTokenHashAsync(string tokenHash) =>
        database.Invitations.SingleOrDefaultAsync(invitation => invitation.TokenHash == tokenHash);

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

    public Task RemoveAllAsync() => database.Invitations.ExecuteDeleteAsync();
}
