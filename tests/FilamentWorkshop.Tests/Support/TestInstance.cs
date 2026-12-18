using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace FilamentWorkshop.Tests.Support;

/// <summary>
/// One running instance of the application per test, with its own data directory
/// (and so its own SQLite file) and a clock the test controls.
/// </summary>
public sealed class TestInstance : IAsyncDisposable
{
    private readonly WebApplicationFactory<Program> _baseFactory = new();
    private readonly WebApplicationFactory<Program> _factory;

    private TestInstance(string dataDirectory, FakeTimeProvider clock, string? timeZone)
    {
        DataDirectory = dataDirectory;
        Clock = clock;
        _factory = _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("DataDirectory", dataDirectory);
            if (timeZone is not null)
            {
                builder.UseSetting("TimeZone", timeZone);
            }

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            });
        });
    }

    public string DataDirectory { get; }

    /// <summary>The instance's clock; advance it to let deadlines pass.</summary>
    public FakeTimeProvider Clock { get; }

    /// <param name="now">The instant the instance's clock starts at.</param>
    /// <param name="timeZone">The configured time zone; null leaves the default in place.</param>
    public static TestInstance Start(DateTimeOffset? now = null, string? timeZone = null)
    {
        var dataDirectory = Directory.CreateTempSubdirectory("filament-workshop-tests-").FullName;
        var clock = new FakeTimeProvider(now ?? new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero));
        var instance = new TestInstance(dataDirectory, clock, timeZone);
        _ = instance._factory.Server; // start now, so that startup failures surface here
        return instance;
    }

    /// <summary>A browser with its own cookies: one per user taking part in the test.</summary>
    /// <param name="acceptLanguage">The language the browser asks for; null sends no preference.</param>
    public Browser NewBrowser(string? acceptLanguage = null)
    {
        var client = _factory.CreateClient();
        if (acceptLanguage is not null)
        {
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(acceptLanguage);
        }

        return new Browser(client);
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _baseFactory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(DataDirectory))
        {
            Directory.Delete(DataDirectory, recursive: true);
        }
    }
}
