using System.Net;
using System.Text;

namespace UsosMobile.Integration.Tests.Fakes;

// Fałszywy USOS bez sieci: request_token, access_token (sprawdza verifier i request token), users/user
// i terms/terms_index (sprawdzają access token). Token można cofnąć (→ 401) i można „wyłączyć sieć”.
internal sealed class FakeUsosServer : HttpMessageHandler
{
    public const string RequestToken = "REQ-TOKEN";
    public const string Verifier = "VERIFIER-123";
    public const string AccessToken = "ACC-TOKEN";
    public const string AccessSecret = "ACC-SECRET";

    private volatile bool _revoked;
    private volatile bool _offline;
    private int _userRequests;

    public int UserRequests => Volatile.Read(ref _userRequests);

    public bool Offline
    {
        get => _offline;
        set => _offline = value;
    }

    public void RevokeAccessToken() => _revoked = true;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_offline)
        {
            throw new HttpRequestException("Brak sieci (fałszywy USOS).");
        }

        var authorization = request.Headers.TryGetValues("Authorization", out var values) ? string.Join(",", values) : "";
        var path = request.RequestUri!.AbsolutePath;
        if (path == "/services/users/user")
        {
            Interlocked.Increment(ref _userRequests);
        }

        var signedWithAccessToken = !_revoked && authorization.Contains($"oauth_token=\"{AccessToken}\"", StringComparison.Ordinal);

        var response = path switch
        {
            "/services/oauth/request_token" =>
                Text(HttpStatusCode.OK, $"oauth_token={RequestToken}&oauth_token_secret=REQ-SECRET&oauth_callback_confirmed=true"),
            "/services/oauth/access_token" when authorization.Contains($"oauth_verifier=\"{Verifier}\"", StringComparison.Ordinal)
                && authorization.Contains($"oauth_token=\"{RequestToken}\"", StringComparison.Ordinal) =>
                Text(HttpStatusCode.OK, $"oauth_token={AccessToken}&oauth_token_secret={AccessSecret}"),
            "/services/users/user" when signedWithAccessToken =>
                Json(HttpStatusCode.OK, """{"id": "123456", "first_name": "Jan", "last_name": "Kowalski", "student_number": "300001"}"""),
            "/services/terms/terms_index" when signedWithAccessToken =>
                Json(HttpStatusCode.OK, """[{"id": "2025/2026-Z", "name": {"pl": "Semestr zimowy 2025/2026", "en": "Winter semester 2025/2026"}, "start_date": "2025-10-01", "end_date": "2026-02-01", "finish_date": "2026-02-23", "is_active": true}]"""),
            _ => Json(HttpStatusCode.Unauthorized, """{"message": "Invalid token.", "error": "invalid_token"}"""),
        };

        return Task.FromResult(response);
    }

    private static HttpResponseMessage Text(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "text/plain") };

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}

// Fabryka klientów HTTP na jednym (fałszywym) handlerze; handler nie jest zwalniany razem z klientem.
internal sealed class SingleHandlerFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
}
