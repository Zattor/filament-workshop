namespace FilamentWorkshop.Core.Requests;

/// <summary>A request as one of its two sides sees it.</summary>
/// <param name="OtherUserName">The user name of the other side.</param>
public sealed record RequestView(Request Request, Party Side, string OtherUserName)
{
    /// <summary>The owner's own remaining amount of the filament, while it lies in their inventory; null for the requester.</summary>
    public int? OwnRemainingGrams { get; init; }

    /// <summary>Ungelesen for this side.</summary>
    public bool IsUnread => Request.IsUnreadBy(Side);

    public bool CanAccept => RequestTransition.Accept.IsAllowed(Request.State, Side);

    public bool CanDecline => RequestTransition.Decline.IsAllowed(Request.State, Side);

    public bool CanWithdraw => RequestTransition.Withdraw.IsAllowed(Request.State, Side);

    /// <summary>Whether this side may delete the request from its own list.</summary>
    public bool CanRemove => Request.State.IsClosed();
}

/// <summary>The requests of one user: those they are asked as owner, and those they made as requester.</summary>
public sealed record RequestLists(IReadOnlyList<RequestView> AsOwner, IReadOnlyList<RequestView> AsRequester);
