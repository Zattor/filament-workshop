using FilamentWorkshop.Core.Inventory;

namespace FilamentWorkshop.Core.Circle;

/// <summary>Another user of the instance, as every user sees them: by user name and nothing else.</summary>
public sealed record Friend(Guid Id, string UserName);

/// <summary>
/// A filament as a friend of its owner sees it: every detail but the catalogue id, and nothing
/// of whether it could be hidden, since a hidden one is never shown.
/// </summary>
/// <param name="IsLent">Lent (verliehen) to somebody; to whom, a friend does not learn.</param>
public sealed record FriendFilament(
    Guid Id,
    string Manufacturer,
    string Material,
    string? ProductName,
    string ColorName,
    string ColorValue,
    decimal? DiameterMillimeters,
    int NominalWeightGrams,
    int RemainingGrams,
    int RemainingPercent,
    bool IsUnopened,
    string? Note,
    bool IsLent)
{
    public static FriendFilament Of(Filament filament, bool isLent) => new(
        filament.Id,
        filament.Manufacturer,
        filament.Material,
        filament.ProductName,
        filament.ColorName,
        filament.ColorValue,
        filament.DiameterMillimeters,
        filament.NominalWeightGrams,
        filament.RemainingGrams,
        filament.RemainingPercent,
        filament.IsUnopened,
        filament.Note,
        isLent);
}

/// <summary>
/// The inventory of a friend as far as the viewer may see it. Counts and sums are taken from
/// these filaments only, so they betray nothing the viewer does not see.
/// </summary>
public sealed record FriendInventory(Friend Owner, IReadOnlyList<FriendFilament> Filaments)
{
    public int TotalRemainingGrams => Filaments.Sum(filament => filament.RemainingGrams);
}

/// <summary>A friend as listed on the page of the own sharing.</summary>
public sealed record SharedFriend(Friend Friend, bool IsIncluded);

/// <summary>A filament found by the search in the circle, together with the friend it lies with.</summary>
public sealed record CircleHit(Friend Owner, FriendFilament Filament);
