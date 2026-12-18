namespace FilamentWorkshop.Core.Circle;

/// <summary>
/// The sharing (Freigabe) of one user's inventory: every friend but those taken out (excluded).
/// Kept as the list of those excluded, so that it covers friends invited later without anyone doing anything (ADR 0004).
/// </summary>
public sealed class Sharing(Guid ownerId, IReadOnlySet<Guid> excluded)
{
    public Guid OwnerId { get; } = ownerId;

    /// <summary>Whether the user's inventory is shared with the given one; the owner is no friend of their own.</summary>
    public bool Includes(Guid friendId) => friendId != OwnerId && !excluded.Contains(friendId);
}

/// <summary>A friend a user has taken out of (excluded from) their sharing; one row each.</summary>
public sealed class SharingExclusion
{
    public required Guid OwnerId { get; init; }

    public required Guid FriendId { get; init; }
}
