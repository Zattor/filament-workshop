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

    /// <summary>
    /// The table of transitions does not allow it from this state, or not to this side; or what it acts on,
    /// the filament, no longer lies in the owner's inventory.
    /// </summary>
    NotAllowed,

    /// <summary>The amount is no whole number of at least 1 g; nothing changed.</summary>
    InvalidAmount,

    /// <summary>Done, and the owner's filament fell to 0 g: whether to delete it is up to them.</summary>
    UsedUp,
}
