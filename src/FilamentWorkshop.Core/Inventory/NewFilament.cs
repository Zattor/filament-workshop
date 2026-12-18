namespace FilamentWorkshop.Core.Inventory;

/// <summary>What a user states when adding a filament to their inventory.</summary>
/// <param name="NominalWeightGrams">Required; null if none was stated.</param>
/// <param name="RemainingGrams">Null stands for the full nominal weight.</param>
/// <param name="CatalogId">The catalogue variant the details were suggested from; null without a suggestion.</param>
/// <param name="IsHidden">Hidden from all friends; a new filament is not.</param>
public sealed record NewFilament(
    string Manufacturer,
    string Material,
    string? ProductName,
    string ColorName,
    string ColorValue,
    decimal? DiameterMillimeters,
    int? NominalWeightGrams,
    bool IsUnopened,
    int? RemainingGrams,
    string? Note,
    string? CatalogId = null,
    bool IsHidden = false);
