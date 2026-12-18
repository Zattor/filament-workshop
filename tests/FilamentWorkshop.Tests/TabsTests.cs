using System.Net;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class TabsTests
{
    [Theory]
    [InlineData("/inventory", "Bestand")]
    [InlineData("/circle", "Kreis")]
    [InlineData("/requests", "Anfragen")]
    [InlineData("/more", "Mehr")]
    public async Task The_four_tabs_lead_to_their_pages(string path, string title)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var page = await browser.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal(title, page.Text("h1"));
        Assert.Equal(
            [("Bestand", "inventory"), ("Kreis", "circle"), ("Anfragen", "requests"), ("Mehr", "more")],
            page.Document.QuerySelectorAll("nav[data-tabs] a").Select(tab => (tab.TextContent.Trim(), tab.GetAttribute("href"))));
        Assert.Equal(title, page.Text("nav[data-tabs] a[aria-current=page]"));
    }

    [Theory]
    [InlineData("/account")]
    [InlineData("/operator/invitations")]
    [InlineData("/operator/accounts")]
    [InlineData("/catalog")]
    [InlineData("/sharing")]
    public async Task Pages_reached_from_Mehr_keep_that_tab_marked(string path)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var page = await browser.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal("Mehr", page.Text("nav[data-tabs] a[aria-current=page]"));
    }

    [Fact]
    public async Task Whoever_is_not_signed_in_sees_no_tabs()
    {
        await using var instance = TestInstance.Start();

        var page = await instance.NewBrowser().GetAsync("/login");

        Assert.Empty(page.Document.QuerySelectorAll("nav[data-tabs]"));
    }

    [Fact]
    public async Task Signing_out_is_possible_under_Mehr()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var page = await browser.SubmitFormAsync(await browser.GetAsync("/more"), "form[data-sign-out]");

        Assert.Equal("/login", page.Url.AbsolutePath);
        Assert.Equal("/login", (await browser.GetAsync("/inventory")).Url.AbsolutePath);
    }

    [Fact]
    public async Task A_page_below_a_tab_offers_the_way_back()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var page = await browser.GetAsync("/inventory/new");

        Assert.Equal("Zurück", page.Text("a[data-back]"));
        Assert.Equal("inventory", page.Document.QuerySelector("a[data-back]")!.GetAttribute("href"));
        Assert.Equal("Bestand", page.Text("nav[data-tabs] a[aria-current=page]"));
    }
}
