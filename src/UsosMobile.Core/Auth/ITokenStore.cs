namespace UsosMobile.Core.Auth;

/// <summary>
/// Trwały, zaszyfrowany magazyn sesji (w aplikacji: MAUI <c>SecureStorage</c>, od E3.4).
/// </summary>
/// <remarks>
/// Asynchroniczny, bo odczyt z SecureStorage odszyfrowuje dane kluczem z Android Keystore.
/// Implementacja może rzucić wyjątek przy odczycie (np. dane z kopii zapasowej z innego telefonu) –
/// <see cref="AuthService"/> traktuje to jak brak sesji.
/// </remarks>
public interface ITokenStore
{
    /// <summary>Zwraca zapisaną sesję albo <see langword="null"/>, gdy jej nie ma.</summary>
    Task<UsosSession?> LoadAsync();

    /// <summary>Zapisuje sesję, zastępując poprzednią.</summary>
    /// <param name="session">Sesja do zapisania.</param>
    Task SaveAsync(UsosSession session);

    /// <summary>Usuwa sesję (token i sekret). Brak sesji nie jest błędem.</summary>
    Task ClearAsync();
}
