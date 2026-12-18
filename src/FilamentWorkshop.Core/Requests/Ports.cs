namespace FilamentWorkshop.Core.Requests;

public interface IRequestRepository
{
    Task AddAsync(Request request);

    /// <summary>The request, whoever takes part in it; changes to it are kept by <see cref="SaveChangesAsync"/>.</summary>
    Task<Request?> FindAsync(Guid requestId);

    /// <summary>The requester's running request for the filament, if there is one.</summary>
    Task<Request?> FindRunningAsync(Guid requesterId, Guid filamentId);

    /// <summary>The requests handed over for any of the given filaments: at most one per filament, which is lent for it.</summary>
    Task<IReadOnlyList<Request>> ListHandedOverAsync(IReadOnlyCollection<Guid> filamentIds);

    /// <summary>Every request the user takes part in, on either side, the last changed first.</summary>
    Task<IReadOnlyList<Request>> ListInvolvingAsync(Guid userId);

    /// <summary>How many requests the user takes part in are unread for their side, leaving out the given one.</summary>
    Task<int> CountUnreadAsync(Guid userId, Guid? except);

    Task SaveChangesAsync();
}

/// <summary>
/// The port for push delivery. Every change of a request that marks it unread for a user is reported here,
/// once per such user; what is sent, and in which words, is up to the adapter.
/// </summary>
public interface IPushDelivery
{
    Task DeliverAsync(RequestEvent requestEvent);
}

/// <summary>
/// What a user learns of a change to one of their requests: the new state and enough to recognise the filament,
/// never the message or the amount.
/// </summary>
/// <param name="RecipientId">The user it is for: a side of the request who did not make the change.</param>
/// <param name="State">The state the request has entered.</param>
/// <param name="UserName">The user name of whoever made the change; null when the instance made it, which names nobody.</param>
public sealed record RequestEvent(
    Guid RecipientId,
    Guid RequestId,
    RequestState State,
    string? UserName,
    string Manufacturer,
    string Material,
    string ColorName);
