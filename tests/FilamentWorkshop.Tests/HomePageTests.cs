using System.Net;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class HomePageTests
{
    [Fact]
    public async Task The_home_page_is_served_in_German()
    {
        await using var instance = TestInstance.Start();

        var page = await (await instance.SignInOperatorAsync()).GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal("de", page.Document.DocumentElement.GetAttribute("lang"));
        Assert.Equal("Filamentverwaltung", page.Text("h1"));
    }
}
