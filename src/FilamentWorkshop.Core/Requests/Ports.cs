namespace FilamentWorkshop.Core.Requests;

public interface IRequestRepository
{
    Task AddAsync(Request request);

    /// <summary>The request, whoever takes part in it; changes to it are kept by <see cref="SaveChangesAsync"/>.</summary>
    Task<Request?> FindAsync(Guid requestId);

    /// <summary>The requester's running request for the filament, if there is one.</summary>
    Task<Request?> FindRunningAsync(Guid requesterId, Guid filamentId);

    /// <summary>Every request the user takes part in, on either side, the last changed first.</summary>
    Task<IReadOnlyList<Request>> ListInvolvingAsync(Guid userId);

    Task SaveChangesAsync();
}
