using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Timetable;
using UsosMobile.Presentation.Localization;

namespace UsosMobile.Presentation.Timetable;

/// <summary>Trasy ekranów planu otwieranych z kodu (bez zakładki).</summary>
public static class TimetableRoutes
{
    /// <summary>Lista ukrytych zajęć.</summary>
    public const string HiddenRules = "timetable-hidden";

    /// <summary>Formularz zajęć: dodanie, edycja zajęć własnych, „Modyfikuj”.</summary>
    public const string ActivityForm = "timetable-activity";

    /// <summary>Kalendarz Google: subskrypcja z USOS i eksport <c>.ics</c>.</summary>
    public const string CalendarExport = "timetable-calendar";

    /// <summary>Lista zmienionych zajęć („Modyfikuj”, edycja jednego terminu).</summary>
    public const string ModifiedActivities = "timetable-modified";
}

/// <summary>Pozycja listy ukrytych zajęć: opis reguły w bieżącym języku.</summary>
/// <param name="Rule">Reguła.</param>
/// <param name="Description">Opis, np. „Modelowanie cyfrowe – typ zajęć: Laboratorium, tylko tygodnie parzyste”.</param>
/// <param name="UserAddedText">Znacznik „dodane przez Ciebie” (zajęcia własne).</param>
public sealed record HiddenRuleItem(HideRule Rule, string Description, string UserAddedText = "")
{
    /// <summary>Czy reguła ukrywa zajęcia dodane przez użytkownika (pokazać znacznik).</summary>
    public bool IsUserAdded => Rule.IsUserAdded;
}

/// <summary>Ekran „Ukryte zajęcia”: reguły zalogowanej osoby z przywracaniem.</summary>
public sealed class HiddenRulesViewModel : ObservableObject
{
    private readonly HideRuleService _rules;
    private readonly ILocalizationService _localization;
    private IReadOnlyList<HiddenRuleItem> _items = [];
    private bool _hasError;
    private bool _isLoaded;

    /// <summary>Tworzy ekran.</summary>
    /// <param name="rules">Reguły ukrycia.</param>
    /// <param name="localization">Teksty i bieżący język.</param>
    public HiddenRulesViewModel(HideRuleService rules, ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(localization);

        _rules = rules;
        _localization = localization;

        LoadCommand = new AsyncRelayCommand(LoadAsync);
        RestoreCommand = new AsyncRelayCommand<HiddenRuleItem>(RestoreAsync);

        _localization.PropertyChanged += OnLanguageChanged;
    }

    /// <summary>Reguły od najstarszej.</summary>
    public IReadOnlyList<HiddenRuleItem> Items
    {
        get => _items;
        private set
        {
            if (SetProperty(ref _items, value))
            {
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    /// <summary>Czy lista jest wczytana i pusta.</summary>
    public bool IsEmpty => _isLoaded && _items.Count == 0;

    /// <summary>Komunikat pustej listy.</summary>
    public string EmptyMessage => _localization["Timetable_HiddenEmpty"];

    /// <summary>Czy wczytanie albo przywrócenie się nie udało.</summary>
    public bool HasError
    {
        get => _hasError;
        private set => SetProperty(ref _hasError, value);
    }

    /// <summary>Komunikat błędu.</summary>
    public string ErrorMessage => _localization["Timetable_HiddenError"];

    /// <summary>Wczytuje reguły (przy wejściu na ekran).</summary>
    public IAsyncRelayCommand LoadCommand { get; }

    /// <summary>Usuwa regułę – zajęcia wracają do planu.</summary>
    public IAsyncRelayCommand<HiddenRuleItem> RestoreCommand { get; }

    private async Task LoadAsync()
    {
        try
        {
            HasError = false;
            Items = Describe(await _rules.GetAsync());
            _isLoaded = true;
            OnPropertyChanged(nameof(IsEmpty));
        }
        catch (Exception)
        {
            HasError = true;
        }
    }

    private async Task RestoreAsync(HiddenRuleItem? item)
    {
        if (item is null)
        {
            return;
        }

        try
        {
            HasError = false;
            await _rules.RemoveAsync(item.Rule);
            Items = [.. _items.Where(i => i.Rule.Id != item.Rule.Id)];
        }
        catch (Exception)
        {
            HasError = true;
        }
    }

    private List<HiddenRuleItem> Describe(IEnumerable<HideRule> rules) =>
        [.. rules.Select(rule => new HiddenRuleItem(rule, HideRuleDescriber.Describe(rule, _localization), _localization["Timetable_UserAdded"]))];

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
    {
        Items = Describe(_items.Select(i => i.Rule));
        OnPropertyChanged(nameof(EmptyMessage));
        OnPropertyChanged(nameof(ErrorMessage));
    }
}
