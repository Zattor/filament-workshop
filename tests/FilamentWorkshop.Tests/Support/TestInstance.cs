using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace FilamentWorkshop.Tests.Support;

/// <summary>
/// One running instance of the application per test, with its own data directory
/// (and so its own SQLite file) and a clock the test controls.
/// </summary>
public sealed partial class TestInstance : IAsyncDisposable
{
    public const string PublicUrl = "https://filament.example";

    /// <summary>The small catalogue snapshot every instance in the tests starts with, in the format of the Open Filament Database.</summary>
    public static readonly string TestCatalogSnapshot = Path.Combine(AppContext.BaseDirectory, "Catalog", "test-snapshot.json");

    private readonly string? _timeZone;
    private WebApplicationFactory<Program> _baseFactory = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private bool _operatorExists;

    private TestInstance(string dataDirectory, FakeTimeProvider clock, string? timeZone)
    {
        DataDirectory = dataDirectory;
        Clock = clock;
        _timeZone = timeZone;
        Boot();
    }

    public string DataDirectory { get; }

    /// <summary>The catalogue snapshot the instance imports when it starts; change it before a restart to ship a newer one.</summary>
    public string CatalogSnapshot { get; set; } = TestCatalogSnapshot;

    /// <summary>The instance's clock; advance it to let deadlines pass.</summary>
    public FakeTimeProvider Clock { get; }

    /// <summary>What the instance has logged since it last started.</summary>
    public RecordedLog Log { get; private set; } = null!;

    /// <param name="now">The instant the instance's clock starts at.</param>
    /// <param name="timeZone">The configured time zone; null leaves the default in place.</param>
    public static TestInstance Start(DateTimeOffset? now = null, string? timeZone = null)
    {
        var dataDirectory = Directory.CreateTempSubdirectory("filament-workshop-tests-").FullName;
        var clock = new FakeTimeProvider(now ?? new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero));
        return new TestInstance(dataDirectory, clock, timeZone);
    }

    /// <summary>Stops the instance and starts it again on the same data, as restarting the container does.</summary>
    public async Task RestartAsync()
    {
        await ShutDownAsync();
        Boot();
    }

    /// <summary>A browser with its own cookies: one per user or device taking part in the test.</summary>
    /// <param name="acceptLanguage">The language the browser asks for; null sends no preference.</param>
    public Browser NewBrowser(string? acceptLanguage = null)
    {
        var cookies = new CookieJar(Clock);
        HttpClient? client = null;
        WebApplicationFactory<Program>? connectedTo = null;

        // A restart replaces the server; the browser keeps its cookies and connects to the new one.
        return new Browser(() =>
        {
            if (connectedTo != _factory)
            {
                connectedTo = _factory;
                client = _factory.CreateDefaultClient(new RedirectHandler(), cookies.NewHandler());
                if (acceptLanguage is not null)
                {
                    client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(acceptLanguage);
                }
            }

            return client!;
        });
    }

    /// <summary>
    /// The path of the invitation the instance wrote to its log when it started without any account.
    /// </summary>
    public string FirstInvitationPath()
    {
        var link = Log.Lines.Select(line => InvitationLink().Match(line)).FirstOrDefault(match => match.Success)?.Value
            ?? throw new InvalidOperationException("The log holds no invitation link.");
        return new Uri(link).AbsolutePath;
    }

    /// <summary>
    /// A new browser signed in as the operator. The first call redeems the invitation from the log,
    /// later calls sign the same account in on a further device.
    /// </summary>
    public async Task<Browser> SignInOperatorAsync(string? acceptLanguage = null)
    {
        var browser = NewBrowser(acceptLanguage);
        if (_operatorExists)
        {
            await browser.SignInAsync(TestUser.Anna);
        }
        else
        {
            await browser.RedeemInvitationAsync(FirstInvitationPath(), TestUser.Anna);
            _operatorExists = true;
        }

        return browser;
    }

    /// <summary>A new browser signed in as a friend who just joined with a fresh invitation.</summary>
    public async Task<Browser> SignUpAsync(TestUser user)
    {
        var browser = NewBrowser();
        await browser.RedeemInvitationAsync(await IssueInvitationAsync(), user);
        return browser;
    }

    /// <summary>The path of a fresh invitation, issued by the operator on their page.</summary>
    public async Task<string> IssueInvitationAsync()
    {
        // A fresh sign-in each time, so that no session of a helper can run out while a test lets time pass.
        var browser = await SignInOperatorAsync();
        var page = await browser.SubmitFormAsync(await browser.GetAsync("/operator/invitations"), "form[data-issue]");
        var link = page.Document.QuerySelector("[data-invitation-link]")?.GetAttribute("value")
            ?? throw new InvalidOperationException("The operator's page showed no invitation link.");
        return new Uri(link).AbsolutePath;
    }

    /// <summary>
    /// Runs the application with the given arguments next to the running instance, on the same data,
    /// as the operator does with a command in the container.
    /// </summary>
    public async Task<CommandResult> RunCommandAsync(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppContext.BaseDirectory,
            Environment =
            {
                ["DataDirectory"] = DataDirectory,
                ["PublicUrl"] = PublicUrl,
                ["DOTNET_ENVIRONMENT"] = "Production",
                ["ASPNETCORE_ENVIRONMENT"] = "Production",
            },
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "FilamentWorkshop.Web.dll"));
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(1));
        }
        catch (TimeoutException)
        {
            // A command that does not end, such as the server itself started by mistake.
            process.Kill(entireProcessTree: true);
            throw;
        }

        return new CommandResult(process.ExitCode, await output + await error);
    }

    public async ValueTask DisposeAsync()
    {
        await ShutDownAsync();
        if (Directory.Exists(DataDirectory))
        {
            Directory.Delete(DataDirectory, recursive: true);
        }
    }

    private void Boot()
    {
        Log = new RecordedLog();
        _baseFactory = new WebApplicationFactory<Program>();
        _factory = _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("DataDirectory", DataDirectory);
            builder.UseSetting("PublicUrl", PublicUrl);
            builder.UseSetting("CatalogSnapshot", CatalogSnapshot);
            if (_timeZone is not null)
            {
                builder.UseSetting("TimeZone", _timeZone);
            }

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Clock);
                services.AddSingleton<ILoggerProvider>(Log);
            });
        });
        _ = _factory.Server; // start now, so that startup failures surface here
    }

    private async Task ShutDownAsync()
    {
        await _factory.DisposeAsync();
        await _baseFactory.DisposeAsync();
        SqliteConnection.ClearAllPools();
    }

    [GeneratedRegex(@"https?://\S+/invitation/\S+")]
    private static partial Regex InvitationLink();
}

/// <summary>What a command printed, standard output and errors together, and how it ended.</summary>
public sealed record CommandResult(int ExitCode, string Output);
