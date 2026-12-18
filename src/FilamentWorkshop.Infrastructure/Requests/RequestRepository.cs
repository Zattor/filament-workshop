using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FilamentWorkshop.Infrastructure.Requests;

internal sealed class RequestRepository(AppDbContext database) : IRequestRepository
{
    private static readonly RequestState[] Running = [.. Enum.GetValues<RequestState>().Where(state => state.IsRunning())];

    public async Task AddAsync(Request request)
    {
        database.Requests.Add(request);
        await database.SaveChangesAsync();
    }

    public async Task<Request?> FindAsync(Guid requestId) =>
        await database.Requests.SingleOrDefaultAsync(request => request.Id == requestId);

    public async Task<Request?> FindRunningAsync(Guid requesterId, Guid filamentId) =>
        await database.Requests.FirstOrDefaultAsync(request =>
            request.RequesterId == requesterId && request.FilamentId == filamentId && Running.Contains(request.State));

    public async Task<IReadOnlyList<Request>> ListRunningForFilamentAsync(Guid filamentId) =>
        await database.Requests.Where(request => request.FilamentId == filamentId && Running.Contains(request.State)).ToListAsync();

    public async Task<IReadOnlyList<Request>> ListRunningBetweenAsync(Guid ownerId, Guid requesterId) =>
        await database.Requests
            .Where(request => request.OwnerId == ownerId && request.RequesterId == requesterId && Running.Contains(request.State))
            .ToListAsync();

    public async Task<IReadOnlyList<Request>> ListInvolvingIncludingRemovedAsync(Guid userId) =>
        await database.Requests.Where(request => request.OwnerId == userId || request.RequesterId == userId).ToListAsync();

    public void Remove(Request request) => database.Requests.Remove(request);

    public async Task<IReadOnlyList<Request>> ListHandedOverAsync(IReadOnlyCollection<Guid> filamentIds) =>
        await database.Requests
            .AsNoTracking()
            .Where(request => request.State == RequestState.HandedOver && request.FilamentId != null && filamentIds.Contains(request.FilamentId.Value))
            .ToListAsync();

    public async Task<IReadOnlyList<Request>> ListOnOwnListAsync(Guid userId) =>
        // SQLite cannot order by a DateTimeOffset, so the few requests of one user are ordered here.
        [.. (await database.Requests
                .AsNoTracking()
                .Where(request => (request.OwnerId == userId && !request.RemovedByOwner)
                    || (request.RequesterId == userId && !request.RemovedByRequester))
                .ToListAsync())
            .OrderByDescending(request => request.ChangedAt)
            .ThenByDescending(request => request.CreatedAt)];

    public async Task<int> CountUnreadAsync(Guid userId, Guid? except) =>
        await database.Requests.CountAsync(request =>
            request.Id != except
            && ((request.OwnerId == userId && request.UnreadByOwner && !request.RemovedByOwner)
                || (request.RequesterId == userId && request.UnreadByRequester && !request.RemovedByRequester)));

    public async Task SaveChangesAsync() => await database.SaveChangesAsync();
}
