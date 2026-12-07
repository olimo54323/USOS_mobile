using UsosMobile.Core.Auth;

namespace UsosMobile.Core.Tests.Auth;

// Magazyn sesji w pamięci; współdzielony między „uruchomieniami” jak SecureStorage, które przeżywa restart.
internal sealed class InMemoryTokenStore : ITokenStore
{
    public UsosSession? Stored { get; set; }

    public bool ThrowOnLoad { get; set; }

    public bool ThrowOnClear { get; set; }

    public int SaveCount { get; private set; }

    public int ClearCount { get; private set; }

    public Task<UsosSession?> LoadAsync() =>
        ThrowOnLoad
            ? throw new InvalidOperationException("Nie da się odszyfrować magazynu.")
            : Task.FromResult(Stored);

    public Task SaveAsync(UsosSession session)
    {
        SaveCount++;
        Stored = session;
        return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
        ClearCount++;
        if (ThrowOnClear)
        {
            throw new InvalidOperationException("Nie da się wyczyścić magazynu.");
        }

        Stored = null;
        return Task.CompletedTask;
    }
}

// Zaszyfrowany magazyn tekstu w pamięci (zamiast SecureStorage).
internal sealed class InMemorySecretStore : ISecretStore
{
    public Dictionary<string, string> Values { get; } = new();

    public Task<string?> GetAsync(string key) =>
        Task.FromResult(Values.TryGetValue(key, out var value) ? value : null);

    public Task SetAsync(string key, string value)
    {
        Values[key] = value;
        return Task.CompletedTask;
    }

    public void Remove(string key) => Values.Remove(key);
}

// Fałszywe logowanie: stały request token, access token; zapamiętuje wywołania.
internal sealed class FakeAuthorizationFlow : IUsosAuthorizationFlow
{
    public static readonly AccessToken IssuedToken = new("ACC-TOKEN", "ACC-SECRET");

    public List<(string UniversityId, Uri? Callback)> Starts { get; } = [];

    public List<string> Verifiers { get; } = [];

    public Exception? CompleteError { get; set; }

    public Task<AuthorizationRequest> StartAsync(string universityId, Uri? callbackUrl, CancellationToken cancellationToken = default)
    {
        Starts.Add((universityId, callbackUrl));
        return Task.FromResult(Request(universityId));
    }

    public Task<AccessToken> CompleteAsync(AuthorizationRequest request, string verifier, CancellationToken cancellationToken = default)
    {
        Verifiers.Add(verifier);
        return CompleteError is null ? Task.FromResult(IssuedToken) : Task.FromException<AccessToken>(CompleteError);
    }

    public static AuthorizationRequest Request(string universityId = "polsl") =>
        new(universityId, "REQ-TOKEN", "REQ-SECRET", new Uri("https://usosapi.polsl.pl/services/oauth/authorize?oauth_token=REQ-TOKEN"));
}
