using System.Net;
using System.Text.RegularExpressions;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class DataNoticeTests
{
    [Fact]
    public async Task A_signed_in_user_finds_the_data_notice_under_Mehr()
    {
        await using var instance = TestInstance.Start();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var more = await ben.GetAsync("/more");
        var link = more.Document.QuerySelector("a[data-data-notice]")!.GetAttribute("href")!;
        var page = await ben.GetAsync("/" + link);

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal("Datenhinweis", page.Text("h1"));
        Assert.Equal("Mehr", page.Text("nav[data-tabs] a[aria-current=page]"));
    }

    [Fact]
    public async Task Whoever_is_redeeming_a_valid_invitation_can_read_the_data_notice_first()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var invitation = await instance.IssueInvitationAsync();
        var ben = instance.NewBrowser();

        var form = await ben.GetAsync(invitation);
        var link = form.Document.QuerySelector("form a[data-data-notice]")!.GetAttribute("href")!;
        var page = await ben.GetAsync("/" + link);

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal("Datenhinweis", page.Text("h1"));
        Assert.Equal(invitation, "/" + page.Document.QuerySelector("a[data-back]")!.GetAttribute("href"));
        Assert.Empty(page.Document.QuerySelectorAll("nav[data-tabs]"));
    }

    [Fact]
    public async Task Without_sign_in_or_invitation_the_data_notice_asks_for_a_sign_in()
    {
        await using var instance = TestInstance.Start();

        var page = await instance.NewBrowser().GetAsync("/data-notice");

        Assert.Equal("/login", page.Url.AbsolutePath);
        Assert.Equal("Anmelden", page.Text("h1"));
    }

    [Fact]
    public async Task An_invitation_nobody_issued_does_not_open_the_data_notice()
    {
        await using var instance = TestInstance.Start();

        var page = await instance.NewBrowser().GetAsync("/invitation/" + new string('0', 64) + "/data-notice");

        Assert.Equal(HttpStatusCode.NotFound, page.Status);
        Assert.NotEqual("Datenhinweis", page.Text("h1"));
    }

    [Fact]
    public async Task A_redeemed_or_expired_invitation_no_longer_opens_the_data_notice()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var expired = await instance.IssueInvitationAsync();
        instance.Clock.Advance(TimeSpan.FromDays(7));
        var redeemed = await instance.IssueInvitationAsync();
        await instance.NewBrowser().RedeemInvitationAsync(redeemed, TestUser.Ben);

        foreach (var invitation in new[] { expired, redeemed })
        {
            var page = await instance.NewBrowser().GetAsync(invitation + "/data-notice");

            Assert.Equal(HttpStatusCode.NotFound, page.Status);
            Assert.NotEqual("Datenhinweis", page.Text("h1"));
        }
    }

    [Fact]
    public async Task The_data_notice_names_the_operator_to_friends_and_to_the_invited()
    {
        await using var instance = TestInstance.Start();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var invitation = await instance.IssueInvitationAsync();

        var forBen = await ben.GetAsync("/data-notice");
        var forInvited = await instance.NewBrowser().GetAsync(invitation + "/data-notice");

        Assert.Equal("Betreiber dieser Instanz ist anna.", forBen.Text("[data-operator]"));
        Assert.Equal("Betreiber dieser Instanz ist anna.", forInvited.Text("[data-operator]"));
    }

    [Fact]
    public async Task Before_the_first_account_the_data_notice_says_the_redeemer_becomes_the_operator()
    {
        await using var instance = TestInstance.Start();

        var page = await instance.NewBrowser().GetAsync(instance.FirstInvitationPath() + "/data-notice");

        Assert.Equal(
            "Betreiber dieser Instanz ist noch niemand. Wer diese Einladung einlöst, wird es.",
            page.Text("[data-operator]"));
    }

    [Fact]
    public async Task The_data_notice_tells_what_is_stored_who_sees_it_and_who_can_read_it()
    {
        await using var instance = TestInstance.Start();
        var page = await (await instance.SignInOperatorAsync()).GetAsync("/data-notice");

        Assert.Contains("E-Mail-Adresse und Nutzername", page.Text("[data-stored]"));
        Assert.Contains("Deine E-Mail-Adresse sehen nur du und der Betreiber.", page.Text("[data-who-sees]"));
        Assert.Contains("Die Datenbank liegt unverschlüsselt", page.Text("[data-operator-access]"));
        Assert.Contains("Der Betreiber kann sie dort technisch lesen", page.Text("[data-operator-access]"));
        Assert.Contains("täglich", page.Text("[data-backups]"));
        Assert.Contains("sieben", page.Text("[data-backups]"));
        Assert.Contains("ein Abonnement", page.Text("[data-push]"));
        Assert.Contains(
            "Die Push-Dienste der Browserhersteller sehen, wann ein Push an dein Gerät geht und ob er ankommt, aber nicht seinen Inhalt.",
            page.Text("[data-push]"));
        Assert.Contains("ein Hinweis unter Freunden", page.Text("[data-among-friends]"));
        Assert.Contains("ersetzt keine rechtliche Prüfung", page.Text("[data-among-friends]"));
    }

    [Fact]
    public async Task The_data_notice_asks_for_no_consent()
    {
        await using var instance = TestInstance.Start();
        var invitation = instance.FirstInvitationPath();

        foreach (var page in new[]
        {
            await instance.NewBrowser().GetAsync(invitation + "/data-notice"),
            await (await instance.SignInOperatorAsync()).GetAsync("/data-notice"),
        })
        {
            Assert.Empty(page.Document.QuerySelectorAll("main form, main input"));
        }

        var form = await instance.NewBrowser().GetAsync(await instance.IssueInvitationAsync());
        Assert.Empty(form.Document.QuerySelectorAll("input[type=checkbox]"));
    }

    [Fact]
    public async Task The_data_notice_uses_none_of_the_words_the_glossary_avoids()
    {
        await using var instance = TestInstance.Start();
        var page = await (await instance.SignInOperatorAsync()).GetAsync("/data-notice");
        var text = page.Document.QuerySelector("main")!.TextContent;

        var used = AvoidedWords().Where(word => Regex.IsMatch(text, $@"(?<!\w){Regex.Escape(word)}(?!\w)", RegexOptions.IgnoreCase));

        Assert.Empty(used);
    }

    /// <summary>Every word the glossary lists under "Vermeiden", read from the glossary itself.</summary>
    private static IEnumerable<string> AvoidedWords()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "GLOSSARY.md")))
        {
            directory = directory.Parent;
        }

        var words = File.ReadLines(Path.Combine(directory.FullName, "GLOSSARY.md"))
            .Where(line => line.StartsWith("_Vermeiden_:"))
            .SelectMany(line => line["_Vermeiden_:".Length..].Split(','))
            .Select(word => Regex.Replace(word, @"\(.*?\)", string.Empty).Trim())
            .Where(word => word.Length > 0)
            .ToList();
        Assert.Contains("Datenschutzerklärung", words);
        return words;
    }
}
