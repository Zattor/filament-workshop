using System.Text.RegularExpressions;
using FilamentWorkshop.Core.Requests;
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
    private readonly IReadOnlyDictionary<string, string> _settings;
    private WebApplicationFactory<Program> _baseFactory = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private bool _operatorExists;

    private TestInstance(string dataDirectory, FakeTimeProvider clock, string? timeZone, IReadOnlyDictionary<string, string> settings)
    {
        DataDirectory = dataDirectory;
        Clock = clock;
        _timeZone = timeZone;
        _settings = settings;
        Boot();
    }

    public string DataDirectory { get; }

    /// <summary>The catalogue snapshot the instance imports when it starts; change it before a restart to ship a newer one.</summary>
    public string CatalogSnapshot { get; set; } = TestCatalogSnapshot;

    /// <summary>The instance's clock; advance it to let deadlines pass.</summary>
    public FakeTimeProvider Clock { get; }

    /// <summary>Every event the instance reported for push delivery, across restarts; nothing is sent.</summary>
    public RecordedPushes Pushes { get; } = new();

    /// <summary>What the instance has logged since it last started.</summary>
    public RecordedLog Log { get; private set; } = null!;

    /// <param name="now">The instant the instance's clock starts at.</param>
    /// <param name="timeZone">The configured time zone; null leaves the default in place.</param>
    /// <param name="settings">Further configuration, as the operator would set it in the environment.</param>
    /// <param name="prepareDataDirectory">Runs on the empty data directory before the first start, for example to leave an older database there.</param>
    public static TestInstance Start(
        DateTimeOffset? now = null,
        string? timeZone = null,
        IReadOnlyDictionary<string, string>? settings = null,
        Action<string>? prepareDataDirectory = null)
    {
        var dataDirectory = Directory.CreateTempSubdirectory("filament-workshop-tests-").FullName;
        prepareDataDirectory?.Invoke(dataDirectory);
        var clock = new FakeTimeProvider(now ?? new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero));
        return new TestInstance(dataDirectory, clock, timeZone, settings ?? new Dictionary<string, string>());
    }

    /// <summary>
    /// Runs the application's entry point with a command, as the operator does in the container,
    /// against this instance's data and settings.
    /// </summary>
    /// <returns>The exit code.</returns>
    public async Task<int> RunCommandAsync(params string[] command) => (await RunCommandForOutputAsync(command)).ExitCode;

    /// <summary>As <see cref="RunCommandAsync(string[])"/>, keeping what the command printed.</summary>
    public Task<CommandResult> RunCommandForOutputAsync(params string[] command) =>
        RunCommandForOutputAsync(DataDirectory, [.. command, .. _settings.Select(setting => $"--{setting.Key}={setting.Value}")]);

    /// <summary>Runs the application's entry point with a command against the given data directory.</summary>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunCommandAsync(string dataDirectory, params string[] command) =>
        (await RunCommandForOutputAsync(dataDirectory, command)).ExitCode;

    private static async Task<CommandResult> RunCommandForOutputAsync(string dataDirectory, string[] command)
    {
        string[] args = [.. command, $"--DataDirectory={dataDirectory}", $"--PublicUrl={PublicUrl}"];

        using var output = new StringWriter();
        CommandOutput.Install();
        CommandOutput.Current.Value = output;

        // The entry point of top-level statements blocks until the asynchronous body is done.
        var exitCode = await Task.Run(() => (int)typeof(Program).Assembly.EntryPoint!.Invoke(null, [args])!);
        return new CommandResult(exitCode, output.ToString());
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
    /// A bare client that follows no redirects and keeps no cookies, for looking at single responses
    /// as a proxy in front of the instance would send and receive them.
    /// </summary>
    public HttpClient NewRawClient() => _factory.CreateDefaultClient();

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

            foreach (var (key, value) in _settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Clock);
                services.AddSingleton<ILoggerProvider>(Log);
                services.RemoveAll<IPushDelivery>();
                services.AddSingleton<IPushDelivery>(Pushes);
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
