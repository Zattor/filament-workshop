namespace FilamentWorkshop.Core.Inventory;

/// <summary>
/// A filament (Filament): one physical piece of printing material that belongs to one user.
/// Three of the same kind are three filaments.
/// </summary>
public sealed class Filament
{
    public Guid Id { get; init; }

    /// <summary>The account whose inventory (Bestand) the filament lies in.</summary>
    public required Guid OwnerId { get; set; }

    public required string Manufacturer { get; set; }

    public required string Material { get; set; }

    public string? ProductName { get; set; }

    public required string ColorName { get; set; }

    /// <summary>The colour value (Farbwert) as <c>#rrggbb</c> in lower case.</summary>
    public required string ColorValue { get; set; }

    public decimal? DiameterMillimeters { get; set; }

    /// <summary>The nominal weight (Nenngewicht) in grams.</summary>
    public required int NominalWeightGrams { get; set; }

    /// <summary>The remaining amount (Restmenge) in grams, between 0 and the nominal weight.</summary>
    public required int RemainingGrams { get; set; }

    /// <summary>
    /// The remaining amount as a part of the nominal weight, in whole percent. Anything above
    /// 0 g counts as at least 1, so that a bar drawn from it never looks empty while something is left.
    /// </summary>
    public int RemainingPercent => RemainingGrams <= 0
        ? 0
        : Math.Clamp((int)Math.Round(100m * RemainingGrams / NominalWeightGrams), 1, 100);

    /// <summary>Still in its original packaging (ungeöffnet), and so full. A full filament may be opened all the same.</summary>
    public required bool IsUnopened { get; set; }

    /// <summary>
    /// Hidden (verborgen): no friend sees the filament, whatever the owner shares. A new filament is not hidden.
    /// </summary>
    public bool IsHidden { get; set; }

    /// <summary>Free text that friends can read.</summary>
    public string? Note { get; set; }

    /// <summary>
    /// The id of the catalogue variant the filament was suggested from (Katalogkennung); never shown,
    /// and kept when the filament is edited. Null for a filament added without a suggestion.
    /// </summary>
    public string? CatalogId { get; init; }

    /// <summary>A further, independent filament with the same details, in the same inventory.</summary>
    public Filament Copy() => new()
    {
        OwnerId = OwnerId,
        Manufacturer = Manufacturer,
        Material = Material,
        ProductName = ProductName,
        ColorName = ColorName,
        ColorValue = ColorValue,
        DiameterMillimeters = DiameterMillimeters,
        NominalWeightGrams = NominalWeightGrams,
        RemainingGrams = RemainingGrams,
        IsUnopened = IsUnopened,
        IsHidden = IsHidden,
        Note = Note,
        CatalogId = CatalogId,
    };

    /// <summary>
    /// Moves the filament into another user's inventory with every detail it has; it is not hidden there.
    /// </summary>
    public void ChangeOwner(Guid newOwnerId)
    {
        OwnerId = newOwnerId;
        IsHidden = false;
    }

    /// <summary>
    /// Takes what was used or given away off the remaining amount, which never falls below 0 g;
    /// the filament is then no longer unopened.
    /// </summary>
    /// <returns>Whether it ran out: it fell to 0 g, having had something left.</returns>
    public bool TakeOff(int grams)
    {
        var before = RemainingGrams;
        RemainingGrams = Math.Max(0, before - grams);
        IsUnopened = false;
        return before > 0 && RemainingGrams == 0;
    }

    /// <summary>
    /// Sets the remaining amount, which is then no longer unopened if it changed.
    /// </summary>
    /// <returns>Whether the amount was accepted: between 0 g and the nominal weight.</returns>
    public bool SetRemaining(int grams)
    {
        if (grams < 0 || grams > NominalWeightGrams)
        {
            return false;
        }

        if (grams != RemainingGrams)
        {
            RemainingGrams = grams;
            IsUnopened = false;
        }

        return true;
    }
}
