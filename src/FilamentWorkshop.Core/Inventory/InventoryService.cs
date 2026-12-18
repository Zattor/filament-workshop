namespace FilamentWorkshop.Core.Inventory;

public sealed class InventoryService(IFilamentRepository filaments)
{
    /// <summary>
    /// Adds <paramref name="count"/> independent filaments with the same details to the owner's inventory.
    /// </summary>
    /// <returns>The problems that kept the filaments from being added; none if they now exist.</returns>
    public async Task<IReadOnlyList<FilamentProblem>> AddFilamentsAsync(Guid ownerId, NewFilament filament, int count)
    {
        filament = filament with
        {
            Manufacturer = filament.Manufacturer.Trim(),
            Material = filament.Material.Trim(),
            ProductName = TrimmedOrNull(filament.ProductName),
            ColorName = filament.ColorName.Trim(),
            ColorValue = filament.ColorValue.Trim().ToLowerInvariant(),
            Note = TrimmedOrNull(filament.Note),
        };

        var problems = FilamentRules.Check(filament, count);
        if (problems.Count > 0)
        {
            return problems;
        }

        await filaments.AddAsync([.. Enumerable.Range(0, count).Select(_ => new Filament
        {
            OwnerId = ownerId,
            Manufacturer = filament.Manufacturer,
            Material = filament.Material,
            ProductName = filament.ProductName,
            ColorName = filament.ColorName,
            ColorValue = filament.ColorValue,
            DiameterMillimeters = filament.DiameterMillimeters,
            NominalWeightGrams = filament.NominalWeightGrams,
            RemainingGrams = filament.RemainingGrams ?? filament.NominalWeightGrams,
            IsUnopened = filament.IsUnopened,
            Note = filament.Note,
        })]);
        return [];
    }

    /// <param name="material">Narrows the filaments to this material; null shows the whole inventory.</param>
    public async Task<InventoryView> GetInventoryAsync(Guid ownerId, string? material = null)
    {
        var all = await filaments.ListByOwnerAsync(ownerId);
        return new InventoryView(
            material is null ? all : [.. all.Where(filament => filament.Material == material)],
            [.. all.Select(filament => filament.Material).Distinct().Order(StringComparer.OrdinalIgnoreCase)]);
    }

    private static string? TrimmedOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
