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

    /// <param name="material">
    /// Narrows the filaments to this material, whatever the case it is written in; null or empty shows the whole inventory.
    /// </param>
    public async Task<InventoryView> GetInventoryAsync(Guid ownerId, string? material = null)
    {
        var all = await filaments.ListByOwnerAsync(ownerId);

        // A material is free text, so one material may be spelled "PLA" and "pla". It is one material
        // all the same, named by its most frequent spelling; among equally frequent ones the first in order.
        string[] materials =
        [
            .. all.GroupBy(filament => filament.Material, StringComparer.OrdinalIgnoreCase)
                .Select(sameMaterial => sameMaterial
                    .GroupBy(filament => filament.Material)
                    .OrderByDescending(spelling => spelling.Count())
                    .ThenBy(spelling => spelling.Key, StringComparer.Ordinal)
                    .First().Key)
                .Order(StringComparer.OrdinalIgnoreCase),
        ];

        if (string.IsNullOrEmpty(material))
        {
            return new InventoryView(all, materials, Material: null);
        }

        return new InventoryView(
            [.. all.Where(filament => SameMaterial(filament.Material, material))],
            materials,
            materials.FirstOrDefault(known => SameMaterial(known, material)) ?? material);
    }

    private static bool SameMaterial(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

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
