namespace FilamentWorkshop.Core.Requests;

/// <summary>
/// One row of the table of allowed transitions: from which states, to which, and by whom.
/// Nothing else moves a request on; whatever the table does not name is refused.
/// </summary>
public sealed class RequestTransition
{
    private readonly RequestState[] _from;

    private RequestTransition(RequestState to, Party by, params RequestState[] from)
    {
        To = to;
        By = by;
        _from = from;
    }

    /// <summary>The owner accepts an open request; the remaining amount stays as it is and nothing is reserved.</summary>
    public static RequestTransition Accept { get; } = new(RequestState.Accepted, Party.Owner, RequestState.Open);

    /// <summary>The owner declines an open request, or an accepted one after all.</summary>
    public static RequestTransition Decline { get; } = new(RequestState.Declined, Party.Owner, RequestState.Open, RequestState.Accepted);

    /// <summary>The requester withdraws an open or accepted request.</summary>
    public static RequestTransition Withdraw { get; } = new(RequestState.Withdrawn, Party.Requester, RequestState.Open, RequestState.Accepted);

    /// <summary>
    /// The owner hands the filament over for an accepted request; it is lent until it is back, and stays in their inventory.
    /// Only one request per filament can be handed over at a time.
    /// </summary>
    public static RequestTransition HandOver { get; } = new(RequestState.HandedOver, Party.Owner, RequestState.Accepted);

    /// <summary>The owner takes a lent filament back, with what was used of it.</summary>
    public static RequestTransition Return { get; } = new(RequestState.Returned, Party.Owner, RequestState.HandedOver);

    /// <summary>The owner gives away part of the filament of an accepted request; their remaining amount falls by it.</summary>
    public static RequestTransition GivePart { get; } = new(RequestState.GivenAway, Party.Owner, RequestState.Accepted);

    /// <summary>The owner gives away the whole filament of an accepted request; it changes owner.</summary>
    public static RequestTransition GiveWhole { get; } = new(RequestState.GivenAway, Party.Owner, RequestState.Accepted);

    public RequestState To { get; }

    private Party By { get; }

    public bool IsAllowed(RequestState from, Party by) => by == By && _from.Contains(from);
}
