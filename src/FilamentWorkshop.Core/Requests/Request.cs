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

    /// <summary>The requester's message; null if they wrote none.</summary>
    public string? Message { get; init; }

    /// <summary>The owner's answer; null if they wrote none.</summary>
    public string? Reply { get; set; }

    public RequestState State { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>When the state last changed, or the request was made.</summary>
    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>Ungelesen for the owner: changed by somebody else since the owner last opened it.</summary>
    public bool UnreadByOwner { get; set; }

    /// <summary>Ungelesen for the requester: changed by somebody else since the requester last opened it.</summary>
    public bool UnreadByRequester { get; set; }

    /// <summary>The side the user takes in this request; null if they take none and so may not see it.</summary>
    public Party? SideOf(Guid userId) =>
        userId == OwnerId ? Party.Owner
        : userId == RequesterId ? Party.Requester
        : null;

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

    /// <summary>übergeben: the filament is lent (verliehen) to the requester until it is back.</summary>
    HandedOver,

    /// <summary>zurückgegeben: the lent filament is back with its owner.</summary>
    Returned,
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
}
