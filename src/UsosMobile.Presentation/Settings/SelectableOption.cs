using CommunityToolkit.Mvvm.ComponentModel;

namespace UsosMobile.Presentation.Settings;

/// <summary>
/// Opcja do wyboru (np. „Ciemny”) powiązana z przyciskiem opcji w widoku.
/// Nazwa jest w bieżącym języku i zmienia się razem z nim.
/// </summary>
public sealed class SelectableOption : ObservableObject
{
    private readonly Action _onSelected;
    private string _title;
    private bool _isSelected;

    /// <summary>Tworzy opcję.</summary>
    /// <param name="titleKey">Klucz nazwy w <c>Strings.resx</c>.</param>
    /// <param name="title">Nazwa w bieżącym języku.</param>
    /// <param name="onSelected">Wywoływane, gdy użytkownik zaznaczy tę opcję.</param>
    public SelectableOption(string titleKey, string title, Action onSelected)
    {
        TitleKey = titleKey;
        _title = title;
        _onSelected = onSelected;
    }

    /// <summary>Klucz nazwy w <c>Strings.resx</c>.</summary>
    public string TitleKey { get; }

    /// <summary>Nazwa w bieżącym języku.</summary>
    public string Title
    {
        get => _title;
        internal set => SetProperty(ref _title, value);
    }

    /// <summary>
    /// Czy opcja jest zaznaczona. Ustawienie na <see langword="true"/> z widoku (binding dwukierunkowy)
    /// uruchamia akcję wyboru.
    /// </summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value) && value)
            {
                _onSelected();
            }
        }
    }

    // Zmiana zaznaczenia przez ViewModel (stan początkowy, odznaczenie pozostałych) – bez akcji wyboru.
    internal void SetSelectedSilently(bool value)
    {
        if (_isSelected != value)
        {
            _isSelected = value;
            OnPropertyChanged(nameof(IsSelected));
        }
    }
}
