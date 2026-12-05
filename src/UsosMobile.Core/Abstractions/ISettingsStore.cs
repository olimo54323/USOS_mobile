namespace UsosMobile.Core.Abstractions;

/// <summary>
/// Trwały magazyn klucz–tekst na ustawienia użytkownika (w aplikacji: MAUI <c>Preferences</c>).
/// </summary>
/// <remarks>
/// Celowo tylko tekst: cała logika (wartości domyślne, parsowanie, odporność na śmieci) jest
/// w <see cref="Settings.SettingsService"/> i da się ją przetestować bez emulatora.
/// Interfejs jest synchroniczny, bo zapis ustawień to szybka, lokalna operacja.
/// </remarks>
public interface ISettingsStore
{
    /// <summary>Zwraca zapisany tekst albo <see langword="null"/>, gdy klucza nie ma.</summary>
    /// <param name="key">Klucz ustawienia.</param>
    string? GetString(string key);

    /// <summary>Zapisuje tekst pod kluczem, nadpisując poprzednią wartość.</summary>
    /// <param name="key">Klucz ustawienia.</param>
    /// <param name="value">Wartość do zapisania.</param>
    void SetString(string key, string value);
}
