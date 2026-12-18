using System.Net;
using System.Net.Sockets;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>
/// The runtime image has no shell and no curl, so the container's healthcheck asks the instance
/// through a command of the application itself.
/// </summary>
public sealed class HealthCheckCommandTests : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly string _url;

    public HealthCheckCommandTests()
    {
        _url = $"http://localhost:{FreePort()}/";
        _listener.Prefixes.Add(_url);
        _listener.Start();
    }

    [Fact]
    public async Task The_command_succeeds_while_the_instance_reports_itself_healthy()
    {
        var requested = AnswerOnceAsync(HttpStatusCode.OK, "Healthy");

        var exitCode = await TestInstance.RunCommandAsync(Path.GetTempPath(), "health-check", $"--HealthCheckUrl={_url}health");

        Assert.Equal(0, exitCode);
        Assert.Equal("/health", (await requested).AbsolutePath);
    }

    [Fact]
    public async Task The_command_fails_while_the_instance_reports_itself_unhealthy()
    {
        _ = AnswerOnceAsync(HttpStatusCode.ServiceUnavailable, "Unhealthy");

        var exitCode = await TestInstance.RunCommandAsync(Path.GetTempPath(), "health-check", $"--HealthCheckUrl={_url}health");

        Assert.NotEqual(0, exitCode);
    }

    [Fact]
    public async Task The_command_fails_when_nothing_answers()
    {
        _listener.Stop();

        var exitCode = await TestInstance.RunCommandAsync(Path.GetTempPath(), "health-check", $"--HealthCheckUrl={_url}health");

        Assert.NotEqual(0, exitCode);
    }

    public void Dispose() => _listener.Close();

    /// <returns>The address the request was made to.</returns>
    private async Task<Uri> AnswerOnceAsync(HttpStatusCode status, string body)
    {
        var context = await _listener.GetContextAsync();
        context.Response.StatusCode = (int)status;
        await using (var writer = new StreamWriter(context.Response.OutputStream))
        {
            await writer.WriteAsync(body);
        }

        context.Response.Close();
        return context.Request.Url!;
    }

    private static int FreePort()
    {
        using var socket = new TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        return ((IPEndPoint)socket.LocalEndpoint).Port;
    }
}
