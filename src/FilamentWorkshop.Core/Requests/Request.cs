namespace FilamentWorkshop.Core.Requests;

/// <summary>
/// A request (Anfrage): a user asks a friend for exactly one filament of the friend's inventory.
/// It keeps its own copy of what the filament was, so that it stays readable whatever becomes of it.
/// </summary>
public sealed class Request
{
    public Guid Id { get; init; }

    /// <summary>
    /// The filament asked for; null once it is deleted. It may change owner later on, so who was asked
    /// is kept in <see cref="OwnerId"/>.
    /// </summary>
    public Guid? FilamentId { get; set; }

    /// <summary>The owner (Besitzer): the user who is asked.</summary>
    public required Guid OwnerId { get; init; }

    /// <summary>The requester (Anfragender): the user who asks.</summary>
    public required Guid RequesterId { get; init; }

    public required string Manufacturer { get; init; }

    public required string Material { get; init; }

    public required string ColorName { get; init; }

    /// <summary>The colour value (Farbwert) as <c>#rrggbb</c>.</summary>
    public required string ColorValue { get; init; }

    /// <summary>The amount asked for in grams; null if the requester named none.</summary>
    public int? Grams { get; init; }

    /// <summary>The requester's message; null if they wrote none, or once their account is deleted.</summary>
    public string? Message { get; set; }

    /// <summary>The owner's answer; null if they wrote none, or once their account is deleted.</summary>
    public string? Reply { get; set; }

    public RequestState State { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>When the state last changed, or the request was made.</summary>
    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>Ungelesen for the owner: changed by somebody else since the owner last opened it.</summary>
    public bool UnreadByOwner { get; set; }

    /// <summary>Ungelesen for the requester: changed by somebody else since the requester last opened it.</summary>
    public bool UnreadByRequester { get; set; }

    /// <summary>The owner has deleted the closed request from their own list; the requester still has it.</summary>
    public bool RemovedByOwner { get; set; }

    /// <summary>The requester has deleted the closed request from their own list; the owner still has it.</summary>
    public bool RemovedByRequester { get; set; }

    /// <summary>
    /// The side the user takes in this request; null if they take none, or have deleted it from their own list,
    /// and so may not see it.
    /// </summary>
    public Party? SideOf(Guid userId) =>
        userId == OwnerId && !RemovedByOwner ? Party.Owner
        : userId == RequesterId && !RemovedByRequester ? Party.Requester
        : null;

    /// <summary>
    /// Deletes the request from the given side's own list: it is gone for that side, and no longer unread for it,
    /// while the other side keeps it as it was.
    /// </summary>
    /// <returns>Whether neither side has the request in its list any more, so that nothing keeps it.</returns>
    public bool RemoveFor(Party side)
    {
        MarkUnreadBy(side, false);
        if (side == Party.Owner)
        {
            RemovedByOwner = true;
        }
        else
        {
            RemovedByRequester = true;
        }

        return RemovedByOwner && RemovedByRequester;
    }

    /// <summary>
    /// Leaves out of the request everything of the given side but its internal id, as deleting that side's account
    /// brings about: their words are gone and the request is out of their list. The other side keeps it, and only
    /// the details of the filament and the other side's own words remain.
    /// </summary>
    /// <returns>Whether neither side has the request in its list any more, so that nothing keeps it.</returns>
    public bool Forget(Party side)
    {
        if (side == Party.Owner)
        {
            Reply = null;
        }
        else
        {
            Message = null;
        }

        return RemoveFor(side);
    }

    /// <summary>Whether the request is unread for the given side.</summary>
    public bool IsUnreadBy(Party side) => side == Party.Owner ? UnreadByOwner : UnreadByRequester;

    /// <summary>Marks the request unread, or read, for the given side.</summary>
    public void MarkUnreadBy(Party side, bool unread)
    {
        if (side == Party.Owner)
        {
            UnreadByOwner = unread;
        }
        else
        {
            UnreadByRequester = unread;
        }
    }

    /// <summary>The user taking the given side.</summary>
    public Guid UserOn(Party side) => side == Party.Owner ? OwnerId : RequesterId;

    /// <summary>The other side of the request from the given side.</summary>
    public Guid OtherThan(Party side) => side == Party.Owner ? RequesterId : OwnerId;
}

/// <summary>The states of a request. The ones that end it are terminal: nothing leads out of them.</summary>
public enum RequestState
{
    /// <summary>offen</summary>
    Open,

    /// <summary>angenommen; reserves nothing.</summary>
    Accepted,

    /// <summary>abgelehnt</summary>
    Declined,

    /// <summary>zurückgezogen</summary>
    Withdrawn,

    /// <summary>
    /// hinfällig: ended by the instance once the filament or one of the two was out of reach. It names no reason.
    /// </summary>
    Lapsed,

    /// <summary>übergeben: the filament is lent (verliehen) to the requester until it is back.</summary>
    HandedOver,

    /// <summary>zurückgegeben: the lent filament is back with its owner.</summary>
    Returned,

    /// <summary>abgegeben: the owner gave away part of the filament, or the whole filament, which then changed owner.</summary>
    GivenAway,
}

/// <summary>Who takes part in a request, and so who may move it on.</summary>
public enum Party
{
    Owner,
    Requester,
}

public static class RequestStates
{
    /// <summary>Still running: a requester has at most one such request per filament.</summary>
    public static bool IsRunning(this RequestState state) => state is RequestState.Open or RequestState.Accepted or RequestState.HandedOver;

    /// <summary>Closed (abgeschlossen): nothing leads out of it, and each side may delete it from its own list.</summary>
    public static bool IsClosed(this RequestState state) =>
        state is RequestState.Declined or RequestState.Withdrawn or RequestState.Returned or RequestState.Lapsed or RequestState.GivenAway;
}
