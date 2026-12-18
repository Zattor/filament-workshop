namespace FilamentWorkshop.Core.Requests;

public enum MakeRequestOutcome
{
    Made,

    /// <summary>The filament is not visible to the requester, or not there at all.</summary>
    NotFound,

    /// <summary>The requester already has a running request for it; that one is named.</summary>
    AlreadyRunning,

    /// <summary>The amount is no whole number of at least 1 g.</summary>
    InvalidAmount,
}

/// <param name="RequestId">The request made, or the running one; null if none.</param>
public sealed record MakeRequestResult(MakeRequestOutcome Outcome, Guid? RequestId = null);

public enum TransitionOutcome
{
    Done,

    /// <summary>No such request, or the user takes no part in it.</summary>
    NotFound,

    /// <summary>The table of transitions does not allow it from this state, or not to this side.</summary>
    NotAllowed,

    /// <summary>
    /// The filament is lent for another request: it has to be back before it can be handed over again,
    /// or given away as a whole.
    /// </summary>
    FilamentLent,

    /// <summary>The amount is no whole number of grams, or less than the least allowed: 0 for what was used, 1 for what is given.</summary>
    InvalidAmount,
}

/// <summary>The outcome of a transition that takes an amount off the filament: giving part of it away, or taking it back after lending it.</summary>
/// <param name="UsedUpFilamentId">
/// The filament, if it fell to 0 g: whether to delete it is up to the owner, as when the remaining amount is changed.
/// </param>
public sealed record TakeOffResult(TransitionOutcome Outcome, Guid? UsedUpFilamentId = null);

/// <summary>The outcome of deleting a request from the user's own list; no transition, the state stays as it is.</summary>
public enum RemoveOutcome
{
    Removed,

    /// <summary>No such request, or the user takes no part in it.</summary>
    NotFound,

    /// <summary>The request is still running; only a closed one can be deleted.</summary>
    StillRunning,
}
