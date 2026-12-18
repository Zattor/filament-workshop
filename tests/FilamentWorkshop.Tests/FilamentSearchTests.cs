using System.Security.Claims;
using Bunit;
using FilamentWorkshop.Core.Catalog;
using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Web.Components;
using Microsoft.Extensions.DependencyInjection;

namespace FilamentWorkshop.Tests;

/// <summary>
/// The search with suggestions as it behaves once it is interactive in the browser: suggestions follow
/// what is typed, without a round trip through a form.
/// </summary>
public class FilamentSearchTests : BunitContext
{
    private static readonly Guid Anna = Guid.NewGuid();

    private readonly List<Filament> _filaments =
    [
        new()
        {
            OwnerId = Anna, Manufacturer = "Prusament", Material = "PLA", ColorName = "Schwarz", ColorValue = "#1a1a1a",
            NominalWeightGrams = 1000, RemainingGrams = 400, IsUnopened = false,
        },
        new()
        {
            OwnerId = Guid.NewGuid(), Manufacturer = "Prusament", Material = "PLA", ColorName = "Weiß", ColorValue = "#ffffff",
            NominalWeightGrams = 1000, RemainingGrams = 1000, IsUnopened = true,
        },
    ];

    private readonly List<CatalogVariant> _catalog =
    [
        new() { Id = "v-galaxy", Manufacturer = "Prusament", Material = "PLA", ProductName = "Prusament PLA Galaxy", ColorName = "Galaxy Black", ColorValue = "#3d3e3d" },
        new() { Id = "v-sakura", Manufacturer = "Polymaker", Material = "PLA", ProductName = "PolyTerra PLA", ColorName = "Sakura Pink", ColorValue = "#e8a0b4", IsDiscontinued = true },
    ];

    public FilamentSearchTests()
    {
        Services.AddSingleton<IFilamentRepository>(new InMemoryFilaments(_filaments));
        Services.AddSingleton<ICatalogRepository>(new InMemoryCatalog(_catalog));
        Services.AddSingleton<ICatalogSource>(new NoSnapshot());
        Services.AddScoped<CatalogService>();
        var authorization = AddAuthorization();
        authorization.SetAuthorized("anna");
        authorization.SetClaims(new Claim(ClaimTypes.NameIdentifier, Anna.ToString()));
    }

    [Fact]
    public void Suggestions_follow_what_is_typed_with_the_own_inventory_above_the_catalogue()
    {
        var search = Render<FilamentSearch>();
        Assert.Empty(search.FindAll("[data-hit]"));

        search.Find("input[name=q]").Input("prusament");

        Assert.Equal(["Aus deinem Bestand", "Aus dem Katalog"], search.FindAll("section h2").Select(heading => heading.TextContent.Trim()));
        Assert.Equal(["Schwarz"], search.FindAll("[data-own-hits] [data-color-name]").Select(name => name.TextContent.Trim()));
        Assert.Equal(["Galaxy Black"], search.FindAll("[data-catalog-hits] [data-color-name]").Select(name => name.TextContent.Trim()));

        search.Find("input[name=q]").Input("sakura");

        Assert.Empty(search.FindAll("[data-own-hits]"));
        Assert.Equal("nicht mehr lieferbar", search.Find("[data-catalog-hits] [data-discontinued]").TextContent.Trim());

        search.Find("input[name=q]").Input("");

        Assert.Empty(search.FindAll("[data-hit]"));
    }

    [Fact]
    public void Adding_without_a_suggestion_takes_over_the_text_as_it_is_typed()
    {
        var search = Render<FilamentSearch>(parameters => parameters.Add(component => component.Text, "galaxy"));
        Assert.Equal("inventory/new/details?text=galaxy", search.Find("a[data-without-suggestion]").GetAttribute("href"));
        Assert.Equal("galaxy", search.Find("input[name=q]").GetAttribute("value"));
        Assert.Single(search.FindAll("[data-hit]"));

        search.Find("input[name=q]").Input(" Sunlu Silk ");

        Assert.Equal("inventory/new/details?text=Sunlu%20Silk", search.Find("a[data-without-suggestion]").GetAttribute("href"));
        Assert.Empty(search.FindAll("[data-hit]"));
    }

    [Fact]
    public void Each_suggestion_leads_to_the_form_filled_from_it()
    {
        var search = Render<FilamentSearch>();

        search.Find("input[name=q]").Input("prusament");

        Assert.Equal(
            [$"inventory/new/details?filament={_filaments[0].Id}", "inventory/new/details?variant=v-galaxy"],
            search.FindAll("[data-hit]").Select(hit => hit.GetAttribute("href")));
    }

    private sealed class InMemoryFilaments(List<Filament> filaments) : IFilamentRepository
    {
        public Task<IReadOnlyList<Filament>> ListByOwnerAsync(Guid ownerId) =>
            Task.FromResult<IReadOnlyList<Filament>>([.. filaments.Where(filament => filament.OwnerId == ownerId)]);

        public Task AddAsync(IReadOnlyCollection<Filament> added) => throw new NotSupportedException();

        public Task<Filament?> FindAsync(Guid ownerId, Guid filamentId) => throw new NotSupportedException();

        public Task SaveChangesAsync() => throw new NotSupportedException();

        public Task RemoveAsync(Filament filament) => throw new NotSupportedException();
    }

    private sealed class InMemoryCatalog(List<CatalogVariant> variants) : ICatalogRepository
    {
        public Task<IReadOnlyList<CatalogVariant>> SearchAsync(IReadOnlyList<string> words, int limit) =>
            Task.FromResult<IReadOnlyList<CatalogVariant>>(
            [
                .. variants.Where(variant => words.All(word =>
                    new[] { variant.Manufacturer, variant.Material, variant.ProductName, variant.ColorName }
                        .Any(text => text?.Contains(word, StringComparison.OrdinalIgnoreCase) == true))).Take(limit),
            ]);

        public Task<string?> GetVersionAsync() => Task.FromResult<string?>("test");

        public Task ReplaceAsync(CatalogSnapshot snapshot) => throw new NotSupportedException();

        public Task<CatalogVariant?> FindAsync(string id) => Task.FromResult(variants.SingleOrDefault(variant => variant.Id == id));

        public Task<IReadOnlyList<string>> ListManufacturersAsync() => throw new NotSupportedException();

        public Task<IReadOnlyList<string>> ListMaterialsAsync() => throw new NotSupportedException();
    }

    private sealed class NoSnapshot : ICatalogSource
    {
        public Task<CatalogSnapshot?> ReadAsync() => Task.FromResult<CatalogSnapshot?>(null);
    }
}
