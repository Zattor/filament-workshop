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
    /// Visible to a friend, the operator included, only while it is not hidden and something of it is left.
    /// The owner is no friend of their own, so it is never visible to them this way.
    /// Taking single friends out of the sharing (ADR 0004) adds its condition here.
    /// </summary>
    public static bool IsVisibleTo(this Filament filament, Guid viewerId) =>
        filament.OwnerId != viewerId
        && !filament.IsHidden
        && filament.RemainingGrams > 0;
}
