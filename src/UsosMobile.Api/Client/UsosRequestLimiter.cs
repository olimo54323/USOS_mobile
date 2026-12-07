namespace UsosMobile.Api.Client;

/// <summary>
/// Wspólny limit równoczesnych zapytań do USOS dla całej aplikacji.
/// </summary>
/// <remarks>
/// Osobna klasa (singleton w DI), bo <see cref="UsosClient"/> z <c>AddHttpClient</c> powstaje na nowo przy
/// każdym pobraniu z kontenera – semafor w kliencie nie ograniczałby niczego. Limit chroni serwer uczelni
/// i telefon przy odświeżaniu wielu danych naraz (plan, oceny, semestry).
/// </remarks>
public sealed class UsosRequestLimiter
{
    /// <summary>Domyślna liczba równoczesnych zapytań.</summary>
    public const int DefaultMaxConcurrentRequests = 4;

    private readonly SemaphoreSlim _semaphore;

    /// <summary>Tworzy limit.</summary>
    /// <param name="maxConcurrentRequests">Największa liczba zapytań w toku; co najmniej 1.</param>
    public UsosRequestLimiter(int maxConcurrentRequests = DefaultMaxConcurrentRequests)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrentRequests, 1);
        _semaphore = new SemaphoreSlim(maxConcurrentRequests, maxConcurrentRequests);
    }

    internal Task WaitAsync(CancellationToken cancellationToken) => _semaphore.WaitAsync(cancellationToken);

    internal void Release() => _semaphore.Release();
}
