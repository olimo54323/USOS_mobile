namespace UsosMobile.Core.Auth;

/// <summary>
/// Zaszyfrowany magazyn klucz–tekst (w aplikacji: MAUI <c>SecureStorage</c>, na Androidzie
/// EncryptedSharedPreferences z kluczem w Android Keystore).
/// </summary>
/// <remarks>
/// Celowo tylko tekst: format sesji i odporność na uszkodzone dane są w <see cref="SecretTokenStore"/>
/// i da się je przetestować bez emulatora. Implementacja może rzucić wyjątek, np. gdy danych z kopii
/// zapasowej nie da się odszyfrować.
/// </remarks>
public interface ISecretStore
{
    /// <summary>Zwraca zapisany tekst albo <see langword="null"/>, gdy klucza nie ma.</summary>
    /// <param name="key">Klucz.</param>
    Task<string?> GetAsync(string key);

    /// <summary>Zapisuje tekst pod kluczem, nadpisując poprzednią wartość.</summary>
    /// <param name="key">Klucz.</param>
    /// <param name="value">Wartość.</param>
    Task SetAsync(string key, string value);

    /// <summary>Usuwa klucz; brak klucza nie jest błędem.</summary>
    /// <param name="key">Klucz.</param>
    void Remove(string key);
}
