namespace FilamentWorkshop.Core.Inventory;

/// <summary>The outcome of changing the remaining amount (Restmenge) of a filament.</summary>
public enum RemainingChange
{
    /// <summary>The filament is not in the user's inventory.</summary>
    NotFound,

    /// <summary>The amount was refused; nothing changed.</summary>
    Invalid,

    /// <summary>Saved; something is left, or nothing was left before either.</summary>
    Saved,

    /// <summary>Saved, and the filament fell to 0 g: whether to delete it is up to the owner.</summary>
    UsedUp,
}
