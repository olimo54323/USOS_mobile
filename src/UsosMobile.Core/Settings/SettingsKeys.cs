namespace UsosMobile.Core.Settings;

/// <summary>
/// Klucze ustawień w magazynie <see cref="Abstractions.ISettingsStore"/>.
/// </summary>
/// <remarks>
/// Zmiana klucza oznacza utratę zapisanej wartości u użytkowników – wtedy potrzebna migracja.
/// </remarks>
public static class SettingsKeys
{
    /// <summary>Klucz trybu jasności motywu.</summary>
    public const string Theme = "settings.theme";

    /// <summary>Klucz języka interfejsu.</summary>
    public const string Language = "settings.language";

    /// <summary>Klucz presetu kolorów.</summary>
    public const string ColorPreset = "settings.colorPreset";
}
