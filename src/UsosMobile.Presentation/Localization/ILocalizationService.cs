using System.ComponentModel;
using UsosMobile.Core.Settings;

namespace UsosMobile.Presentation.Localization;

/// <summary>
/// Teksty interfejsu w bieżącym języku. Po zmianie języka zgłasza <see cref="INotifyPropertyChanged.PropertyChanged"/>
/// dla wszystkich właściwości, więc bindingi do indeksatora (<c>[Klucz]</c>) odświeżają się same.
/// </summary>
public interface ILocalizationService : INotifyPropertyChanged
{
    /// <summary>Tekst dla klucza z <c>Strings.resx</c>; brakujący klucz zwraca sam klucz.</summary>
    /// <param name="key">Klucz tekstu.</param>
    string this[string key] { get; }

    /// <summary>Dwuliterowy kod bieżącego języka: <c>pl</c> albo <c>en</c> (np. do pól <c>LangDict</c> z USOS).</summary>
    string CurrentLanguageCode { get; }

    /// <summary>Ustawia język interfejsu; działa natychmiast.</summary>
    /// <param name="language">Ustawienie użytkownika.</param>
    void SetLanguage(AppLanguage language);
}
