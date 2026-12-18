using FilamentWorkshop.Core.Requests;

namespace FilamentWorkshop.Core.Inventory;

public sealed class InventoryService(IFilamentRepository filaments, IUnitOfWork unitOfWork, RequestService requests)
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
            IsHidden = filament.IsHidden,
            Note = filament.Note,
            CatalogId = filament.CatalogId,
        })]);
        return [];
    }

    /// <summary>One filament of the owner's inventory; null if there is none such.</summary>
    public Task<Filament?> GetFilamentAsync(Guid ownerId, Guid filamentId) => filaments.FindAsync(ownerId, filamentId);

    /// <summary>Sets the remaining amount to a value between 0 g and the nominal weight.</summary>
    public async Task<RemainingChange> SetRemainingAsync(Guid ownerId, Guid filamentId, int grams)
    {
        if (await filaments.FindAsync(ownerId, filamentId) is not { } filament)
        {
            return RemainingChange.NotFound;
        }

        return await ChangeRemainingAsync(filament, grams);
    }

    /// <summary>
    /// Subtracts what was used from the remaining amount, which never falls below 0 g;
    /// the same as setting the remaining amount to what is left.
    /// </summary>
    /// <param name="grams">At least 1.</param>
    public async Task<RemainingChange> ConsumeAsync(Guid ownerId, Guid filamentId, int grams)
    {
        if (await filaments.FindAsync(ownerId, filamentId) is not { } filament)
        {
            return RemainingChange.NotFound;
        }

        if (grams < 1)
        {
            return RemainingChange.Invalid;
        }

        var ranOut = filament.TakeOff(grams);
        await filaments.SaveChangesAsync();
        return ranOut ? RemainingChange.UsedUp : RemainingChange.Saved;
    }

    /// <summary>
    /// Replaces every detail of the filament with what was stated, by the same rules as adding one.
    /// The catalogue id stays as it is: it is no detail the user states. Hiding it lets its running requests lapse.
    /// </summary>
    /// <returns>The problems that kept the details from being saved; null if there is no such filament.</returns>
    public async Task<IReadOnlyList<FilamentProblem>?> UpdateFilamentAsync(Guid ownerId, Guid filamentId, NewFilament details)
    {
        details = Normalized(details);
        var problems = FilamentRules.Check(details, count: 1);
        var (result, lapsed) = await unitOfWork.InTransactionAsync(async () =>
        {
            if (await filaments.FindAsync(ownerId, filamentId) is not { } filament)
            {
                return ((IReadOnlyList<FilamentProblem>?)null, NoEvents);
            }

            if (problems.Count > 0)
            {
                return (problems, NoEvents);
            }

            var hides = details.IsHidden && !filament.IsHidden;
            filament.Manufacturer = details.Manufacturer;
            filament.Material = details.Material;
            filament.ProductName = details.ProductName;
            filament.ColorName = details.ColorName;
            filament.ColorValue = details.ColorValue;
            filament.DiameterMillimeters = details.DiameterMillimeters;
            filament.NominalWeightGrams = details.NominalWeightGrams!.Value;
            filament.RemainingGrams = details.RemainingGrams ?? filament.NominalWeightGrams;
            filament.IsUnopened = details.IsUnopened;
            filament.IsHidden = details.IsHidden;
            filament.Note = details.Note;
            await filaments.SaveChangesAsync();
            return (problems, hides ? await requests.LapseForFilamentAsync(filament.Id) : NoEvents);
        });
        await requests.DeliverAsync(lapsed);
        return result;
    }

    /// <summary>Adds a further filament with the same details to the owner's inventory.</summary>
    /// <returns>Whether there was such a filament to copy.</returns>
    public async Task<bool> DuplicateAsync(Guid ownerId, Guid filamentId)
    {
        if (await filaments.FindAsync(ownerId, filamentId) is not { } original)
        {
            return false;
        }

        await filaments.AddAsync([original.Copy()]);
        return true;
    }

    /// <summary>
    /// Takes the filament out of the owner's inventory for good; there is no history of used-up filaments.
    /// Its running requests lapse; every request for it stays readable by its own copy of the details.
    /// </summary>
    /// <returns>Whether there was such a filament.</returns>
    public async Task<bool> DeleteAsync(Guid ownerId, Guid filamentId)
    {
        var (found, lapsed) = await unitOfWork.InTransactionAsync(async () =>
        {
            if (await filaments.FindAsync(ownerId, filamentId) is not { } filament)
            {
                return (false, NoEvents);
            }

            var events = await requests.LapseForFilamentAsync(filament.Id);
            await filaments.RemoveAsync(filament);
            return (true, events);
        });
        await requests.DeliverAsync(lapsed);
        return found;
    }

    private static readonly IReadOnlyList<RequestEvent> NoEvents = [];

    private async Task<RemainingChange> ChangeRemainingAsync(Filament filament, int grams)
    {
        var before = filament.RemainingGrams;
        if (!filament.SetRemaining(grams))
        {
            return RemainingChange.Invalid;
        }

        await filaments.SaveChangesAsync();
        return before > 0 && filament.RemainingGrams == 0 ? RemainingChange.UsedUp : RemainingChange.Saved;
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
        CatalogId = TrimmedOrNull(filament.CatalogId),
    };

    private static string? TrimmedOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
