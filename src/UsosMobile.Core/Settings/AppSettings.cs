namespace UsosMobile.Core.Settings;

/// <summary>
/// Ustawienia użytkownika. Nowa instancja zawiera wartości domyślne, obowiązujące,
/// gdy w magazynie nic nie zapisano albo zapisana wartość jest nieprawidłowa.
/// </summary>
/// <remarks>
/// Rekord jest niezmienny: zmianę wyraża się kopią, np. <c>settings with { Theme = ThemeMode.Dark }</c>.
/// </remarks>
public sealed record AppSettings
{
    /// <summary>Tryb jasności motywu.</summary>
    public ThemeMode Theme { get; init; } = ThemeMode.System;

    /// <summary>Język interfejsu.</summary>
    public AppLanguage Language { get; init; } = AppLanguage.System;

    /// <summary>
    /// Id presetu kolorów; <see langword="null"/> = preset domyślny. Core nie zna listy presetów –
    /// nieznane Id zamienia na domyślny warstwa prezentacji.
    /// </summary>
    public string? ColorPresetId { get; init; }
}
