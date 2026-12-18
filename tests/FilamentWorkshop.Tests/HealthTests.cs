using System.Net;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class HealthTests
{
    [Fact]
    public async Task The_health_endpoint_reports_a_working_database()
    {
        await using var instance = TestInstance.Start();

        var page = await instance.NewBrowser().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal("Healthy", page.Text("body"));
    }

    [Fact]
    public async Task The_health_endpoint_reports_a_database_that_cannot_be_reached()
    {
        await using var instance = TestInstance.Start();
        Directory.Delete(instance.DataDirectory, recursive: true);

        var page = await instance.NewBrowser().GetAsync("/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, page.Status);
    }

    [Fact]
    public async Task The_database_is_a_file_in_the_configured_data_directory()
    {
        await using var instance = TestInstance.Start();

        Assert.True(File.Exists(Path.Combine(instance.DataDirectory, "filament.db")));
    }
}
