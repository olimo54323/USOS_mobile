using UsosMobile.Core.Auth;
using UsosMobile.Presentation.Auth;

namespace UsosMobile.Presentation.Tests.Auth;

// Kopia wzorca z Core.Tests (tamte klasy są internal – jak przy Fakes z E1.10).

internal sealed class InMemoryTokenStore : ITokenStore
{
    public UsosSession? Stored { get; private set; }

    public Task<UsosSession?> LoadAsync() => Task.FromResult(Stored);

    public Task SaveAsync(UsosSession session)
    {
        Stored = session;
        return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
        Stored = null;
        return Task.CompletedTask;
    }
}

internal sealed class FakeAuthorizationFlow : IUsosAuthorizationFlow
{
    public static readonly AccessToken IssuedToken = new("ACC-TOKEN", "ACC-SECRET");

    public static readonly Uri AuthorizeUrl = new("https://usosapi.polsl.pl/services/oauth/authorize?oauth_token=REQ-TOKEN");

    public List<(string UniversityId, Uri? Callback)> Starts { get; } = [];

    public List<string> Verifiers { get; } = [];

    public Exception? StartError { get; set; }

    public Exception? CompleteError { get; set; }

    public Task<AuthorizationRequest> StartAsync(string universityId, Uri? callbackUrl, CancellationToken cancellationToken = default)
    {
        Starts.Add((universityId, callbackUrl));
        return StartError is null
            ? Task.FromResult(new AuthorizationRequest(universityId, "REQ-TOKEN", "REQ-SECRET", AuthorizeUrl))
            : Task.FromException<AuthorizationRequest>(StartError);
    }

    public Task<AccessToken> CompleteAsync(AuthorizationRequest request, string verifier, CancellationToken cancellationToken = default)
    {
        Verifiers.Add(verifier);
        return CompleteError is null ? Task.FromResult(IssuedToken) : Task.FromException<AccessToken>(CompleteError);
    }
}

internal sealed class FakeUniversityDirectory : IUniversityDirectory
{
    public bool IsConfigured { get; set; } = true;

    public IReadOnlyList<UniversityChoice> Universities { get; set; } =
    [
        new("polsl", "Politechnika Śląska w Gliwicach"),
        new("uw", "Uniwersytet Warszawski"),
    ];

    public string? DefaultUniversityId { get; set; } = "polsl";

    public static FakeUniversityDirectory NotConfigured() =>
        new() { IsConfigured = false, Universities = [], DefaultUniversityId = null };
}

// Przeglądarka: zwraca ustawione parametry powrotu (null = użytkownik zamknął kartę) i zapamiętuje adresy.
internal sealed class FakeExternalBrowser : IExternalBrowser
{
    public IReadOnlyDictionary<string, string>? CallbackParameters { get; set; }

    public List<(Uri Url, Uri CallbackUrl)> Authentications { get; } = [];

    public List<Uri> Opened { get; } = [];

    public Task<IReadOnlyDictionary<string, string>?> AuthenticateAsync(Uri url, Uri callbackUrl, CancellationToken cancellationToken)
    {
        Authentications.Add((url, callbackUrl));
        return Task.FromResult(CallbackParameters);
    }

    public Task OpenAsync(Uri url, CancellationToken cancellationToken)
    {
        Opened.Add(url);
        return Task.CompletedTask;
    }
}
