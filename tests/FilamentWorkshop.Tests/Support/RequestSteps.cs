using AngleSharp.Dom;

namespace FilamentWorkshop.Tests.Support;

/// <summary>
/// Steps through the inventory, the circle and the requests that many flows share, as a user takes them in the browser.
/// Import with <c>using static</c>.
/// </summary>
public static class RequestSteps
{
    /// <summary>Opens the sheet of the friend's first filament, fills it in and sends it; returns the page it leads to.</summary>
    public static Task<Page> RequestAsync(Browser browser, string owner, params (string Name, string Value)[] fields) =>
        RequestAsync(browser, owner, 0, fields);

    /// <summary>As <see cref="RequestAsync(Browser, string, (string Name, string Value)[])"/>, for the friend's filament at this position.</summary>
    public static async Task<Page> RequestAsync(Browser browser, string owner, int filament, params (string Name, string Value)[] fields)
    {
        var sheet = await browser.GetAsync("/" + Rows(await OpenFriendAsync(browser, owner))[filament].GetAttribute("href"));
        return await browser.SubmitFormAsync(sheet, "form[data-request]", fields);
    }

    /// <summary>The detail page of the request to this user from the given friend, about the filament of that manufacturer if given.</summary>
    public static async Task<Page> OpenIncomingAsync(Browser browser, string from = "anna", string? manufacturer = null)
    {
        var row = RequestRows(await browser.GetAsync("/requests"), "[data-to-you]")
            .First(row => Text(row, "[data-other]") == from
                && (manufacturer is null || Text(row, "[data-filament-name]")!.StartsWith(manufacturer + " ", StringComparison.Ordinal)));
        return await browser.GetAsync("/" + row.GetAttribute("href"));
    }

    /// <summary>The detail page of the first request this user made.</summary>
    public static async Task<Page> OpenOutgoingAsync(Browser browser)
    {
        var row = RequestRows(await browser.GetAsync("/requests"), "[data-from-you]").First();
        return await browser.GetAsync("/" + row.GetAttribute("href"));
    }

    /// <summary>The friend's inventory, reached through the circle.</summary>
    public static async Task<Page> OpenFriendAsync(Browser browser, string userName) =>
        await browser.GetAsync("/" + (await FriendLinkAsync(browser, userName)).GetAttribute("href"));

    /// <summary>The link to the friend's inventory in the circle.</summary>
    public static async Task<IElement> FriendLinkAsync(Browser browser, string userName) =>
        (await browser.GetAsync("/circle")).Document.QuerySelectorAll("a[data-friend]")
            .Single(link => link.TextContent.Trim() == userName);

    /// <summary>The account of a friend, as the address of their inventory names it.</summary>
    public static async Task<Guid> FriendIdAsync(Browser browser, string userName) =>
        Guid.Parse((await FriendLinkAsync(browser, userName)).GetAttribute("href")!.Split('/').Last());

    /// <summary>Adds a black Prusament PLA, with the given details in place of these.</summary>
    public static async Task<Page> AddSomeFilamentAsync(Browser browser, params (string Name, string Value)[] fields) =>
        await browser.SubmitFormAsync(await browser.GetAsync("/inventory/new/details"), "form",
        [
            .. new[]
            {
                ("Input.Manufacturer", "Prusament"), ("Input.Material", "PLA"),
                ("Input.ColorName", "Schwarz"), ("Input.Color", "#1a1a1a"),
            }.Where(given => fields.All(field => field.Name != given.Item1)),
            .. fields,
        ]);

    /// <summary>The filament rows of an inventory, own or a friend's.</summary>
    public static IElement[] Rows(Page page) => [.. page.Document.QuerySelectorAll("[data-filament]")];

    /// <summary>The request rows in the sections of the request list that match the selector.</summary>
    public static IElement[] RequestRows(Page page, string section) =>
        [.. page.Document.QuerySelectorAll(section).SelectMany(found => found.QuerySelectorAll("[data-request]"))];

    public static string? Text(IElement element, string selector) => element.QuerySelector(selector)?.TextContent.Trim();

    /// <summary>The number of unread requests the tab bar shows; null if it shows none.</summary>
    public static string? UnreadCount(Page page) => page.Text("nav[data-tabs] [data-unread-count]");
}
