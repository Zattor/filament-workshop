using System.Net;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class StartPageTests
{
    [Fact]
    public async Task The_instance_opens_on_the_inventory_in_German()
    {
        await using var instance = TestInstance.Start();

        var page = await (await instance.SignInOperatorAsync()).GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal("/inventory", page.Url.AbsolutePath);
        Assert.Equal("de", page.Document.DocumentElement.GetAttribute("lang"));
        Assert.Equal("Bestand", page.Text("h1"));
    }
}
