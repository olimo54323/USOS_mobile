using System.Text.Json;
using System.Text.Json.Serialization;

namespace UsosMobile.Core.Auth;

/// <summary>
/// Magazyn sesji w <see cref="ISecretStore"/>: cała sesja jako jeden wpis JSON, więc nie da się zapisać
/// tylko jej części (np. tokenu bez sekretu).
/// </summary>
/// <remarks>
/// Uszkodzony lub nieznany wpis kończy się <see cref="InvalidDataException"/> bez treści wpisu w komunikacie;
/// <see cref="AuthService"/> traktuje to jak brak sesji i czyści magazyn.
/// </remarks>
public sealed class SecretTokenStore : ITokenStore
{
    /// <summary>Klucz wpisu sesji w magazynie.</summary>
    /// <remarks>Zmiana klucza oznacza wylogowanie wszystkich użytkowników po aktualizacji.</remarks>
    public const string SessionKey = "usos.session";

    // Wersja formatu wpisu: zmiana pól wymaga nowej wersji i odczytu starej (albo ponownego logowania).
    private const int FormatVersion = 1;

    private readonly ISecretStore _secrets;

    /// <summary>Tworzy magazyn sesji.</summary>
    /// <param name="secrets">Zaszyfrowany magazyn tekstu.</param>
    public SecretTokenStore(ISecretStore secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        _secrets = secrets;
    }

    /// <inheritdoc />
    public async Task<UsosSession?> LoadAsync()
    {
        var raw = await _secrets.GetAsync(SessionKey);
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        StoredSession? stored;
        try
        {
            stored = JsonSerializer.Deserialize(raw, SessionJsonContext.Default.StoredSession);
        }
        catch (JsonException)
        {
            // Bez wyjątku wewnętrznego: jego komunikat mógłby zawierać fragment zapisanych danych.
            throw new InvalidDataException("Zapisana sesja jest uszkodzona.");
        }

        if (stored is null
            || stored.Version != FormatVersion
            || string.IsNullOrEmpty(stored.UniversityId)
            || string.IsNullOrEmpty(stored.Token)
            || string.IsNullOrEmpty(stored.Secret))
        {
            throw new InvalidDataException("Zapisana sesja jest niepełna lub w nieznanym formacie.");
        }

        return new UsosSession(stored.UniversityId, new AccessToken(stored.Token, stored.Secret));
    }

    /// <inheritdoc />
    public Task SaveAsync(UsosSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        var stored = new StoredSession(
            FormatVersion,
            session.UniversityId,
            session.AccessToken.Token,
            session.AccessToken.Secret);

        return _secrets.SetAsync(SessionKey, JsonSerializer.Serialize(stored, SessionJsonContext.Default.StoredSession));
    }

    /// <inheritdoc />
    public Task ClearAsync()
    {
        _secrets.Remove(SessionKey);
        return Task.CompletedTask;
    }
}

/// <summary>Zapisany wpis sesji (format w <see cref="ISecretStore"/>).</summary>
internal sealed record StoredSession(int Version, string? UniversityId, string? Token, string? Secret);

/// <summary>Kontekst JSON generowany przy kompilacji (działa po przycinaniu kodu w Release).</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(StoredSession))]
internal sealed partial class SessionJsonContext : JsonSerializerContext
{
}
