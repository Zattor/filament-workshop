using FilamentWorkshop.Core.Inventory;

namespace FilamentWorkshop.Core.Circle;

/// <summary>
/// The one rule that decides whether a filament is there for a given viewer among the owner's friends.
/// Every view of other users' filaments asks it: a friend's inventory, and later the search in the
/// circle and making a request. The owner's own views list all of their filaments without it.
/// </summary>
public static class Visibility
{
    /// <summary>
    /// Visible to a friend, the operator included, only while the owner's sharing includes them,
    /// the filament is not hidden and something of it is left.
    /// The owner is no friend of their own, so it is never visible to them this way.
    /// </summary>
    /// <param name="ownersSharing">The sharing of the filament's owner.</param>
    public static bool IsVisibleTo(this Filament filament, Guid viewerId, Sharing ownersSharing)
    {
        if (ownersSharing.OwnerId != filament.OwnerId)
        {
            throw new ArgumentException("The sharing is not that of the filament's owner.", nameof(ownersSharing));
        }

        return ownersSharing.Includes(viewerId)
            && !filament.IsHidden
            && filament.RemainingGrams > 0;
    }
}
