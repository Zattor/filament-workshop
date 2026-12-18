namespace FilamentWorkshop.Core.Inventory;

/// <summary>Why filaments could not be added as asked.</summary>
public enum FilamentProblem
{
    ManufacturerMissing,
    MaterialMissing,
    ColorNameMissing,

    /// <summary>One of the texts is longer than the inventory keeps.</summary>
    TextTooLong,

    /// <summary>The colour value is missing or not of the form <c>#rrggbb</c>.</summary>
    ColorValueInvalid,
    DiameterInvalid,
    NominalWeightInvalid,

    /// <summary>The remaining amount is missing for an opened filament or lies outside 0 to the nominal weight.</summary>
    RemainingInvalid,
    CountInvalid,

    /// <summary>An unopened filament is full; one with less left has been opened.</summary>
    UnopenedNotFull,

    /// <summary>Several filaments at once are always unopened and full; an opened one is adjusted afterwards.</summary>
    SeveralNotUnopenedAndFull,
}

public static class FilamentRules
{
    public const int MaximumTextLength = 100;
    public const int MaximumNoteLength = 1000;
    public const int MaximumNominalWeightGrams = 50_000;

    /// <summary>How many filaments one request may add.</summary>
    public const int MaximumCount = 50;

    public static readonly IReadOnlyList<decimal> DiametersMillimeters = [1.75m, 2.85m];

    /// <summary>Expects texts trimmed and the colour value in lower case.</summary>
    /// <param name="count">How many filaments are asked for; null if no number was stated.</param>
    public static IReadOnlyList<FilamentProblem> Check(NewFilament filament, int? count)
    {
        var problems = new List<FilamentProblem>();
        void Require(bool rule, FilamentProblem otherwise)
        {
            if (!rule)
            {
                problems.Add(otherwise);
            }
        }

        Require(filament.Manufacturer.Length > 0, FilamentProblem.ManufacturerMissing);
        Require(filament.Material.Length > 0, FilamentProblem.MaterialMissing);
        Require(filament.ColorName.Length > 0, FilamentProblem.ColorNameMissing);
        Require(
            new[] { filament.Manufacturer, filament.Material, filament.ProductName, filament.ColorName, filament.CatalogId }
                .All(text => text is null || text.Length <= MaximumTextLength)
            && (filament.Note is null || filament.Note.Length <= MaximumNoteLength),
            FilamentProblem.TextTooLong);
        Require(IsColorValue(filament.ColorValue), FilamentProblem.ColorValueInvalid);
        Require(
            filament.DiameterMillimeters is not { } diameter || DiametersMillimeters.Contains(diameter),
            FilamentProblem.DiameterInvalid);

        var nominalWeightIsValid = filament.NominalWeightGrams is >= 1 and <= MaximumNominalWeightGrams;
        Require(nominalWeightIsValid, FilamentProblem.NominalWeightInvalid);
        Require(count is >= 1 and <= MaximumCount, FilamentProblem.CountInvalid);

        if (count > 1)
        {
            Require(
                filament.IsUnopened && (filament.RemainingGrams is null || filament.RemainingGrams == filament.NominalWeightGrams),
                FilamentProblem.SeveralNotUnopenedAndFull);
        }
        else if (filament.RemainingGrams is not { } remaining)
        {
            Require(filament.IsUnopened, FilamentProblem.RemainingInvalid);
        }
        else if (remaining < 0 || (nominalWeightIsValid && remaining > filament.NominalWeightGrams))
        {
            problems.Add(FilamentProblem.RemainingInvalid);
        }
        else
        {
            Require(
                !filament.IsUnopened || !nominalWeightIsValid || remaining == filament.NominalWeightGrams,
                FilamentProblem.UnopenedNotFull);
        }

        return problems;
    }

    /// <summary>Whether the text is a colour value as filaments keep it: <c>#rrggbb</c> in lower case.</summary>
    public static bool IsColorValue(string value) =>
        value.Length == 7 && value[0] == '#' && value.Skip(1).All(digit => digit is >= '0' and <= '9' or >= 'a' and <= 'f');
}
