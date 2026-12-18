using System.Net;
using System.Net.Http.Headers;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace FilamentWorkshop.Tests.Support;

/// <summary>
/// Talks to the instance the way a browser does: requests pages, reads them as HTML
/// and submits the forms found on them.
/// </summary>
public sealed class Browser(Func<HttpClient> connect)
{
    private static readonly HtmlParser Parser = new();

    public Browser(HttpClient client)
        : this(() => client)
    {
    }

    private HttpClient Client => connect();

    public async Task<Page> GetAsync(string path) => await ReadAsync(await Client.GetAsync(path));

    /// <summary>A file the instance hands out for download, as it arrives, after following redirects.</summary>
    public async Task<Download> DownloadAsync(string path)
    {
        using var response = await Client.GetAsync(path);
        return new Download(
            response.RequestMessage!.RequestUri!,
            response.StatusCode,
            response.Content.Headers.ContentType?.ToString(),
            response.Content.Headers.ContentDisposition?.ToString(),
            await response.Content.ReadAsByteArrayAsync());
    }

    /// <summary>
    /// Submits the form matching <paramref name="formSelector"/> on <paramref name="page"/>.
    /// Fields already in the form (hidden ones such as the antiforgery token included) are
    /// sent as they are; <paramref name="fields"/> overrides them by name.
    /// </summary>
    public async Task<Page> SubmitFormAsync(Page page, string formSelector, params (string Name, string Value)[] fields)
    {
        if (page.Document.QuerySelector(formSelector) is not IHtmlFormElement form)
        {
            throw new InvalidOperationException($"No form matches '{formSelector}' on {page.Url}.");
        }

        var values = new List<KeyValuePair<string, string>>();
        foreach (var control in form.QuerySelectorAll("input[name]:not([disabled]), select[name]:not([disabled]), textarea[name]:not([disabled])"))
        {
            var name = control.GetAttribute("name")!;
            if (fields.Any(field => field.Name == name) || !IsSent(control))
            {
                continue;
            }

            values.Add(new(name, ValueOf(control)));
        }

        foreach (var (name, value) in fields)
        {
            if (form.QuerySelector($"[name='{name}']") is null)
            {
                throw new InvalidOperationException($"The form '{formSelector}' on {page.Url} has no field '{name}'.");
            }

            values.Add(new(name, value));
        }

        // Relative actions resolve against <base href>, as Blazor pages set one.
        var baseUrl = new Uri(page.Url, page.Document.QuerySelector("base[href]")?.GetAttribute("href") ?? string.Empty);
        var target = form.GetAttribute("action") is { } action ? new Uri(baseUrl, action) : page.Url;
        if (string.Equals(form.GetAttribute("method"), "post", StringComparison.OrdinalIgnoreCase))
        {
            return await ReadAsync(await Client.PostAsync(target, new FormUrlEncodedContent(values)));
        }

        var query = await new FormUrlEncodedContent(values).ReadAsStringAsync();
        return await ReadAsync(await Client.GetAsync(new UriBuilder(target) { Query = query }.Uri));
    }

    /// <summary>
    /// Sends form fields without a page that offers them, as someone does who builds the request by hand.
    /// </summary>
    public async Task<Page> PostAsync(string path, params (string Name, string Value)[] fields) => await ReadAsync(
        await Client.PostAsync(path, new FormUrlEncodedContent(fields.Select(field => new KeyValuePair<string, string>(field.Name, field.Value)))));

    /// <summary>Opens the invitation and fills in its form; the browser is signed in afterwards.</summary>
    public async Task<Page> RedeemInvitationAsync(string invitationPath, TestUser user)
    {
        var page = await GetAsync(invitationPath);
        return await SubmitFormAsync(page, "form",
            ("Input.Email", user.Email), ("Input.UserName", user.UserName), ("Input.Password", user.Password));
    }

    public Task<Page> SignInAsync(TestUser user) => SignInAsync(user.Email, user.Password);

    public async Task<Page> SignInAsync(string email, string password, string loginPath = "/login")
    {
        var page = await GetAsync(loginPath);
        return await SubmitFormAsync(page, "form", ("Input.Email", email), ("Input.Password", password));
    }

    public async Task<Page> SignOutAsync() => await SubmitFormAsync(await GetAsync("/more"), "form[data-sign-out]");

    /// <summary>What the instance says about who is signed in in this browser, or null if nobody is.</summary>
    public async Task<string?> AccountLineAsync() => (await GetAsync("/more")).Text("[data-account]");

    private static bool IsSent(IElement control) => control switch
    {
        IHtmlInputElement { Type: "checkbox" or "radio" } input => input.IsChecked,
        IHtmlInputElement { Type: "submit" or "button" or "reset" or "image" or "file" } => false,
        _ => true,
    };

    private static string ValueOf(IElement control) => control switch
    {
        IHtmlInputElement input => input.Value,
        IHtmlSelectElement select => select.Value ?? string.Empty,
        IHtmlTextAreaElement textArea => textArea.Value,
        _ => string.Empty,
    };

    private static async Task<Page> ReadAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var html = await response.Content.ReadAsStringAsync();
            return new Page(response.RequestMessage!.RequestUri!, response.StatusCode, await Parser.ParseDocumentAsync(html));
        }
    }
}

/// <summary>A page as the browser received it, after following redirects.</summary>
public sealed record Page(Uri Url, HttpStatusCode Status, IHtmlDocument Document)
{
    /// <summary>The visible text of the first element matching the selector, or null.</summary>
    public string? Text(string selector) => Document.QuerySelector(selector)?.TextContent.Trim();
}

/// <summary>A file as the browser received it, byte for byte.</summary>
public sealed record Download(Uri Url, HttpStatusCode Status, string? ContentType, string? ContentDisposition, byte[] Content)
{
    /// <summary>The media type alone, without parameters such as the charset.</summary>
    public string? MediaType => ContentType is null ? null : MediaTypeHeaderValue.Parse(ContentType).MediaType;

    /// <summary>The content read as UTF-8 text, for scripts and the manifest.</summary>
    public string Text => Encoding.UTF8.GetString(Content);
}
