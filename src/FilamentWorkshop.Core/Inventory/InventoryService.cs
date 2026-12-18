namespace FilamentWorkshop.Core.Inventory;

public sealed class InventoryService(IFilamentRepository filaments)
{
    /// <summary>
    /// Adds <paramref name="count"/> independent filaments with the same details to the owner's inventory.
    /// </summary>
    /// <param name="count">How many filaments are asked for; null if no number was stated.</param>
    /// <returns>The problems that kept the filaments from being added; none if they now exist.</returns>
    public async Task<IReadOnlyList<FilamentProblem>> AddFilamentsAsync(Guid ownerId, NewFilament filament, int? count)
    {
        filament = Normalized(filament);
        var problems = FilamentRules.Check(filament, count);
        if (problems.Count > 0)
        {
            return problems;
        }

        var nominalWeightGrams = filament.NominalWeightGrams!.Value;
        await filaments.AddAsync([.. Enumerable.Range(0, count!.Value).Select(_ => new Filament
        {
            OwnerId = ownerId,
            Manufacturer = filament.Manufacturer,
            Material = filament.Material,
            ProductName = filament.ProductName,
            ColorName = filament.ColorName,
            ColorValue = filament.ColorValue,
            DiameterMillimeters = filament.DiameterMillimeters,
            NominalWeightGrams = nominalWeightGrams,
            RemainingGrams = filament.RemainingGrams ?? nominalWeightGrams,
            IsUnopened = filament.IsUnopened,
            Note = filament.Note,
        })]);
        return [];
    }

    /// <summary>
    /// What stands in the way of adding the filaments, without adding them: for a caller that
    /// already knows of problems of its own and wants to name all of them at once.
    /// </summary>
    public IReadOnlyList<FilamentProblem> CheckNewFilaments(NewFilament filament, int? count) =>
        FilamentRules.Check(Normalized(filament), count);

    /// <param name="material">Narrows the filaments to this material; null shows the whole inventory.</param>
    public async Task<InventoryView> GetInventoryAsync(Guid ownerId, string? material = null)
    {
        var all = await filaments.ListByOwnerAsync(ownerId);
        return new InventoryView(
            material is null ? all : [.. all.Where(filament => filament.Material == material)],
            [.. all.Select(filament => filament.Material).Distinct().Order(StringComparer.OrdinalIgnoreCase)]);
    }

    private static NewFilament Normalized(NewFilament filament) => filament with
    {
        Manufacturer = filament.Manufacturer.Trim(),
        Material = filament.Material.Trim(),
        ProductName = TrimmedOrNull(filament.ProductName),
        ColorName = filament.ColorName.Trim(),
        ColorValue = filament.ColorValue.Trim().ToLowerInvariant(),
        Note = TrimmedOrNull(filament.Note),
    };

    private static string? TrimmedOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
