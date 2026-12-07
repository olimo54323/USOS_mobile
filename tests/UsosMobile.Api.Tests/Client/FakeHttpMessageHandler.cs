using System.Net;
using System.Text;

namespace UsosMobile.Api.Tests.Client;

/// <summary>Zapytanie zapamiętane przez fałszywy serwer (treść odczytana, zanim HttpClient ją zwolni).</summary>
internal sealed record RecordedRequest(HttpMethod Method, Uri? Url, string? Authorization, string? ContentType, string Body);

/// <summary>Fałszywy serwer USOS: zapisuje zapytania i zwraca odpowiedzi z funkcji testu, bez sieci.</summary>
internal sealed class FakeHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    : HttpMessageHandler
{
    private readonly List<RecordedRequest> _requests = [];
    private readonly Lock _lock = new();

    public IReadOnlyList<RecordedRequest> Requests
    {
        get
        {
            lock (_lock)
            {
                return [.. _requests];
            }
        }
    }

    public static FakeHttpMessageHandler Returning(HttpStatusCode status, string body, string mediaType = "application/json") =>
        new((_, _) => Task.FromResult(Response(status, body, mediaType)));

    public static HttpResponseMessage Response(HttpStatusCode status, string body, string mediaType = "application/json") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        var recorded = new RecordedRequest(
            request.Method,
            request.RequestUri,
            request.Headers.TryGetValues("Authorization", out var values) ? string.Join(",", values) : null,
            request.Content?.Headers.ContentType?.MediaType,
            body);

        lock (_lock)
        {
            _requests.Add(recorded);
        }

        return await respond(request, cancellationToken);
    }
}
