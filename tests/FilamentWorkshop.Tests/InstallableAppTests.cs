using System.Buffers.Binary;
using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>
/// Adding the instance to the home screen. Whether a phone really offers it and opens the
/// result like an app stays a check by hand; these tests show what the instance delivers for it.
/// </summary>
public class InstallableAppTests
{
    [Fact]
    public async Task The_manifest_names_the_app_in_German_and_opens_it_without_browser_controls()
    {
        await using var instance = TestInstance.Start();

        var manifest = await instance.NewBrowser().DownloadAsync("/manifest.webmanifest");

        Assert.Equal(HttpStatusCode.OK, manifest.Status);
        Assert.Equal("application/manifest+json", manifest.MediaType);
        var json = JsonDocument.Parse(manifest.Content).RootElement;
        Assert.Equal("Filamentverwaltung", json.GetProperty("name").GetString());
        Assert.Equal("Filament", json.GetProperty("short_name").GetString());
        Assert.Equal("de", json.GetProperty("lang").GetString());
        Assert.Equal("standalone", json.GetProperty("display").GetString());
        Assert.Equal("/", json.GetProperty("scope").GetString());
        Assert.Equal("/inventory", json.GetProperty("start_url").GetString());
    }

    [Fact]
    public async Task The_icons_of_the_manifest_are_delivered_in_the_sizes_it_names()
    {
        await using var instance = TestInstance.Start();
        var browser = instance.NewBrowser();
        var manifest = JsonDocument.Parse((await browser.DownloadAsync("/manifest.webmanifest")).Content).RootElement;

        var icons = manifest.GetProperty("icons").EnumerateArray().ToList();

        Assert.Contains(icons, icon => icon.GetProperty("sizes").GetString() == "192x192" && Purpose(icon) == "any");
        Assert.Contains(icons, icon => icon.GetProperty("sizes").GetString() == "512x512" && Purpose(icon) == "any");
        Assert.Contains(icons, icon => icon.GetProperty("sizes").GetString() == "512x512" && Purpose(icon) == "maskable");
        foreach (var icon in icons)
        {
            var image = await browser.DownloadAsync(icon.GetProperty("src").GetString()!);
            Assert.Equal(HttpStatusCode.OK, image.Status);
            Assert.Equal("image/png", image.MediaType);
            Assert.Equal(icon.GetProperty("sizes").GetString(), PngSize(image.Content));
        }
    }

    [Theory]
    [InlineData("/login", false)]
    [InlineData("/inventory", true)]
    [InlineData("/inventory/new", true)]
    [InlineData("/more", true)]
    public async Task Every_page_links_the_manifest_and_the_icon_for_the_iPhone_home_screen(string path, bool signedIn)
    {
        await using var instance = TestInstance.Start();
        var browser = signedIn ? await instance.SignInOperatorAsync() : instance.NewBrowser();

        var page = await browser.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal("de", page.Document.DocumentElement.GetAttribute("lang"));
        Assert.Equal("/manifest.webmanifest", Resolve(page, page.Document.QuerySelector("link[rel=manifest]")!.GetAttribute("href")!));
        var touchIcon = await browser.DownloadAsync(Resolve(page, page.Document.QuerySelector("link[rel=apple-touch-icon]")!.GetAttribute("href")!));
        Assert.Equal(HttpStatusCode.OK, touchIcon.Status);
        Assert.Equal("180x180", PngSize(touchIcon.Content));
        Assert.Equal("Filament", page.Document.QuerySelector("meta[name=apple-mobile-web-app-title]")!.GetAttribute("content"));
        Assert.NotNull(page.Document.QuerySelector("meta[name=theme-color]"));
    }

    [Fact]
    public async Task The_service_worker_is_a_plain_script_at_the_root_and_every_page_registers_it()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        // At the root, so that it may control every page of the instance.
        var worker = await browser.DownloadAsync("/service-worker.js");
        var page = await browser.GetAsync("/inventory");

        Assert.Equal(HttpStatusCode.OK, worker.Status);
        Assert.Equal("text/javascript", worker.MediaType);
        var scripts = await Task.WhenAll(page.Document.QuerySelectorAll("script[src]")
            .Select(script => browser.DownloadAsync(Resolve(page, script.GetAttribute("src")!))));
        Assert.Contains(scripts, script => script.Text.Contains("navigator.serviceWorker.register('/service-worker.js'"));
    }

    [Fact]
    public async Task The_service_worker_stores_nothing_for_later_and_sends_every_request_to_the_instance()
    {
        await using var instance = TestInstance.Start();

        var worker = (await instance.NewBrowser().DownloadAsync("/service-worker.js")).Text;

        // Without a connection there is nothing to read and nothing to write: no cache, no queue of forms.
        Assert.DoesNotContain("caches", worker);
        Assert.DoesNotContain("indexedDB", worker);
        Assert.DoesNotContain("'sync'", worker);
    }

    [Theory]
    [InlineData("/inventory")]
    [InlineData("/circle")]
    [InlineData("/requests")]
    [InlineData("/more")]
    [InlineData("/account")]
    [InlineData("/inventory/new/details")]
    public async Task Statically_rendered_pages_hold_no_connection_that_could_break_in_the_background(string path)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var page = await browser.GetAsync(path);

        // Without an interactive component Blazor opens no connection, so it has nothing to report when it comes back.
        Assert.DoesNotContain(page.Document.Descendants<IComment>(), comment => comment.Data.StartsWith("Blazor:{\"type\":\"server\""));
        Assert.Null(page.Document.GetElementById("components-reconnect-modal"));
    }

    private static string Purpose(JsonElement icon) =>
        icon.TryGetProperty("purpose", out var purpose) ? purpose.GetString()! : "any";

    /// <summary>Width and height from the header of a PNG file.</summary>
    private static string PngSize(byte[] png)
    {
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png[..4]);
        return $"{BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16))}x{BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20))}";
    }

    /// <summary>The path a link on the page points to, resolved against its base as a browser does.</summary>
    private static string Resolve(Page page, string href)
    {
        var baseUrl = new Uri(page.Url, page.Document.QuerySelector("base[href]")?.GetAttribute("href") ?? string.Empty);
        return new Uri(baseUrl, href).PathAndQuery;
    }
}
