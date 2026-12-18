namespace FilamentWorkshop.Core.Inventory;

/// <summary>The inventory (Bestand) of one user as its owner sees it, possibly narrowed to one material.</summary>
/// <param name="Filaments">One entry per filament; like filaments are not merged.</param>
/// <param name="Materials">
/// Every material in the whole inventory, whatever it is narrowed to. Spellings that differ only
/// in case are one material and appear once.
/// </param>
/// <param name="Material">The material the filaments are narrowed to, as <paramref name="Materials"/> spells it; null for the whole inventory.</param>
public sealed record InventoryView(IReadOnlyList<Filament> Filaments, IReadOnlyList<string> Materials, string? Material)
{
    public int TotalRemainingGrams => Filaments.Sum(filament => filament.RemainingGrams);
}
