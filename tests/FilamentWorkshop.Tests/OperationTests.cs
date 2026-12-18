using System.Net;
using System.Reflection;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>Running the instance in a container behind a proxy.</summary>
public class OperationTests
{
    [Fact]
    public async Task Behind_a_proxy_that_ends_https_the_instance_builds_its_redirects_with_https()
    {
        await using var instance = TestInstance.Start();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/inventory");
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-For", "203.0.113.7");

        using var response = await instance.NewRawClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("https", response.Headers.Location!.Scheme);
    }

    [Fact]
    public async Task Without_forwarded_headers_the_instance_speaks_plain_http()
    {
        await using var instance = TestInstance.Start();

        using var response = await instance.NewRawClient().GetAsync("/inventory");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("http", response.Headers.Location!.Scheme);
    }

    [Fact]
    public async Task The_operator_sees_the_running_version()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();

        var more = await anna.GetAsync("/more");

        Assert.Equal($"Version {RunningVersion()}", more.Text("[data-version]"));
    }

    [Fact]
    public async Task Other_users_see_no_version()
    {
        await using var instance = TestInstance.Start();
        _ = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var more = await ben.GetAsync("/more");

        Assert.Null(more.Document.QuerySelector("[data-version]"));
    }

    [Fact]
    public async Task Database_session_keys_and_backups_all_live_in_the_data_directory_the_container_keeps_in_its_volume()
    {
        await using var instance = TestInstance.Start();
        _ = await instance.SignInOperatorAsync();

        Assert.Equal(0, await instance.RunCommandAsync("backup"));

        Assert.True(File.Exists(Path.Combine(instance.DataDirectory, "filament.db")));
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(instance.DataDirectory, "keys"), "*.xml"));
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(instance.DataDirectory, "backups"), "*.db"));
    }

    /// <summary>The version the build stamped on the application, without the commit it was built from.</summary>
    private static string RunningVersion() =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
}
