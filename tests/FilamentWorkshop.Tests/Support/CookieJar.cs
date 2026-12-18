using Microsoft.Net.Http.Headers;

namespace FilamentWorkshop.Tests.Support;

/// <summary>
/// The cookies of one browser. Unlike <see cref="System.Net.CookieContainer"/> it tells time by the
/// instance's clock, so a cookie expires when the test lets enough time pass, not by the real date.
/// It outlives a restart of the instance, as the cookies of a real browser do.
/// </summary>
internal sealed class CookieJar(TimeProvider clock)
{
    private readonly Dictionary<string, (string Value, DateTimeOffset? Expires)> _cookies = [];
    private readonly TimeProvider _clock = clock;

    /// <summary>A handler that sends this jar's cookies and keeps the ones it receives.</summary>
    public DelegatingHandler NewHandler() => new Handler(this);

    private sealed class Handler(CookieJar jar) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var now = jar._clock.GetUtcNow();
            var live = jar._cookies.Where(cookie => cookie.Value.Expires is not { } expires || expires > now).ToList();
            if (live.Count > 0)
            {
                request.Headers.Remove(HeaderNames.Cookie);
                request.Headers.Add(HeaderNames.Cookie, string.Join("; ", live.Select(cookie => $"{cookie.Key}={cookie.Value.Value}")));
            }

            var response = await base.SendAsync(request, cancellationToken);

            if (response.Headers.TryGetValues(HeaderNames.SetCookie, out var headers))
            {
                foreach (var cookie in SetCookieHeaderValue.ParseList(headers.ToList()))
                {
                    jar._cookies[cookie.Name.ToString()] = (cookie.Value.ToString(), cookie.Expires);
                }
            }

            return response;
        }
    }
}
