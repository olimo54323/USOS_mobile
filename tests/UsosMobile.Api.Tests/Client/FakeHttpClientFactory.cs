namespace UsosMobile.Api.Tests.Client;

/// <summary>Fabryka klientów HTTP na fałszywym serwerze; zapamiętuje nazwy, o które proszono.</summary>
internal sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    private readonly List<string> _names = [];

    public IReadOnlyList<string> RequestedNames => _names;

    public HttpClient CreateClient(string name)
    {
        _names.Add(name);

        // Handler współdzielony między klientami – nie zwalniamy go razem z klientem.
        return new HttpClient(handler, disposeHandler: false);
    }
}
