using System.Net;

namespace FilamentWorkshop.Tests.Support;

/// <summary>
/// The application has no form yet; until it has, this pins down what the shared helper sends.
/// </summary>
public class BrowserTests
{
    private const string FormPage = """
        <html><head><base href="/"></head><body>
          <form method="post" action="filaments/new">
            <input type="hidden" name="__RequestVerificationToken" value="token-1">
            <input type="text" name="Material" value="PLA">
            <input type="checkbox" name="Unopened" value="true">
            <select name="Count"><option value="1" selected>1</option><option value="2">2</option></select>
            <textarea name="Note">alt</textarea>
            <input type="text" name="Locked" value="x" disabled>
            <button type="submit">Anlegen</button>
          </form>
        </body></html>
        """;

    [Fact]
    public async Task Submitting_a_form_sends_its_fields_with_the_given_values_to_its_action()
    {
        var server = new RecordingServer(FormPage);
        var browser = new Browser(new HttpClient(server) { BaseAddress = new Uri("http://localhost") });
        var page = await browser.GetAsync("/inventory/list");

        await browser.SubmitFormAsync(page, "form", ("Material", "PETG"), ("Unopened", "true"));

        Assert.Equal(HttpMethod.Post, server.LastMethod);
        Assert.Equal("http://localhost/filaments/new", server.LastUrl);
        Assert.Equal("__RequestVerificationToken=token-1&Count=1&Note=alt&Material=PETG&Unopened=true", server.LastBody);
    }

    [Fact]
    public async Task Submitting_a_field_the_form_does_not_have_is_a_mistake_in_the_test()
    {
        var browser = new Browser(new HttpClient(new RecordingServer(FormPage)) { BaseAddress = new Uri("http://localhost") });
        var page = await browser.GetAsync("/inventory/list");

        await Assert.ThrowsAsync<InvalidOperationException>(() => browser.SubmitFormAsync(page, "form", ("Colour", "rot")));
    }

    private sealed class RecordingServer(string html) : HttpMessageHandler
    {
        public HttpMethod? LastMethod { get; private set; }
        public string? LastUrl { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastMethod = request.Method;
            LastUrl = request.RequestUri!.ToString();
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html), RequestMessage = request };
        }
    }
}
