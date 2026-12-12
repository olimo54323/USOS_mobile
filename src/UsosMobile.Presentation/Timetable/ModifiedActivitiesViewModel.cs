using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Timetable;
using UsosMobile.Presentation.Localization;

namespace UsosMobile.Presentation.Timetable;

/// <summary>Pozycja listy zmienionych zajęć: opis zmiany w bieżącym języku.</summary>
/// <param name="Change">Zmiana.</param>
/// <param name="Description">Opis, np. „Platforma .NET (LAB, gr. 2) – wszystkie terminy: 12:00–13:30, 334”.</param>
/// <param name="UserAddedText">Znacznik „dodane przez Ciebie” (zmiana terminu zajęć własnych).</param>
public sealed record ModifiedActivityItem(ActivityOverride Change, string Description, string UserAddedText)
{
    /// <summary>Czy zmiana dotyczy zajęć własnych.</summary>
    public bool IsUserAdded => Change.CustomActivityId is not null;
}

/// <summary>
/// Ekran „Zmodyfikowane zajęcia”: zmiany z „Modyfikuj” i edycji jednego terminu zalogowanej osoby,
/// z przywracaniem oryginału.
/// </summary>
/// <remarks>
/// Zmiana jest niezależna od reguł ukrycia: zajęcia zmienione i ukryte są na obu listach, a przywrócenie oryginału
/// nie zdejmuje ukrycia.
/// </remarks>
public sealed class ModifiedActivitiesViewModel : ObservableObject
{
    private readonly CustomTimetableService _custom;
    private readonly ILocalizationService _localization;
    private IReadOnlyList<ModifiedActivityItem> _items = [];
    private bool _hasError;
    private bool _isLoaded;

    /// <summary>Tworzy ekran.</summary>
    /// <param name="custom">Zajęcia własne i zmiany.</param>
    /// <param name="localization">Teksty i bieżący język.</param>
    public ModifiedActivitiesViewModel(CustomTimetableService custom, ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(custom);
        ArgumentNullException.ThrowIfNull(localization);

        _custom = custom;
        _localization = localization;

        LoadCommand = new AsyncRelayCommand(LoadAsync);
        RestoreCommand = new AsyncRelayCommand<ModifiedActivityItem>(RestoreAsync);
    }

    /// <summary>Zmiany w kolejności zajęć (według terminu przed zmianą).</summary>
    public IReadOnlyList<ModifiedActivityItem> Items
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
    public string EmptyMessage => _localization["Timetable_ModifiedEmpty"];

    /// <summary>Czy wczytanie albo przywrócenie się nie udało.</summary>
    public bool HasError
    {
        get => _hasError;
        private set => SetProperty(ref _hasError, value);
    }

    /// <summary>Komunikat błędu.</summary>
    public string ErrorMessage => _localization["Timetable_ModifiedError"];

    /// <summary>Wczytuje zmiany (przy wejściu na ekran).</summary>
    public IAsyncRelayCommand LoadCommand { get; }

    /// <summary>Usuwa zmianę – zajęcia wracają do postaci z USOS (albo z zajęć własnych).</summary>
    public IAsyncRelayCommand<ModifiedActivityItem> RestoreCommand { get; }

    /// <summary>Opisuje zmianę w bieżącym języku.</summary>
    /// <param name="change">Zmiana.</param>
    /// <param name="localization">Teksty i bieżący język.</param>
    public static string Describe(ActivityOverride change, ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(localization);

        var culture = HideRuleDescriber.CultureOf(localization.CurrentLanguageCode);
        var original = new TimetableItemViewModel(change.Original, localization);

        // Nagłówek: przedmiot, typ i grupa, np. „Platforma .NET (Laboratorium, gr. 2)”.
        var labels = new[] { original.ClassTypeText, original.GroupText }.Where(text => text.Length > 0).ToList();
        var title = labels.Count > 0 ? $"{original.Title} ({string.Join(", ", labels)})" : original.Title;

        string what;
        if (change.Scope == OverrideScope.Group)
        {
            var changed = new TimetableItemViewModel(change.Apply(change.Original), localization);
            var details = new List<string> { changed.TimeRange };
            if (changed.LocationText.Length > 0)
            {
                details.Add(changed.LocationText);
            }

            if (change.Weeks != ParityFilter.Any || change.FillsGaps)
            {
                details.Add(localization[change.Weeks switch
                {
                    ParityFilter.Odd => "Timetable_HideParity_Odd",
                    ParityFilter.Even => "Timetable_HideParity_Even",
                    _ => "Timetable_ModifiedWeekly",
                }]);
            }

            // Zakres dodawania brakujących terminów.
            if (change.FillsGaps && change.FillFrom is { } from && change.FillUntil is { } until)
            {
                details.Add(Format(culture, localization["Timetable_HideWhen_FromTo"], from.ToString("d MMM", culture), until.ToString("d MMM", culture)));
            }

            what = Format(culture, localization["Timetable_ModifiedAll"], string.Join(", ", details));
        }
        else
        {
            var when = change.Original.Start.ToString("d MMM, H:mm", culture);
            if (change.Replacement is { } replacement)
            {
                var changed = new TimetableItemViewModel(change.Apply(change.Original), localization);
                var after = replacement.Start.ToString("d MMM", culture) + ", " + changed.TimeRange;
                if (changed.LocationText.Length > 0)
                {
                    after += ", " + changed.LocationText;
                }

                what = Format(culture, localization["Timetable_ModifiedOccurrence"], when, after);
            }
            else
            {
                what = Format(culture, localization["Timetable_ModifiedRemoved"], when);
            }
        }

        return $"{title} – {what}";
    }

    private async Task LoadAsync()
    {
        try
        {
            HasError = false;
            var timetable = await _custom.GetAsync();
            Items =
            [
                .. timetable.Overrides
                    .OrderBy(change => change.Original.Start)
                    .ThenBy(change => change.Id)
                    .Select(change => new ModifiedActivityItem(change, Describe(change, _localization), _localization["Timetable_UserAdded"])),
            ];
            _isLoaded = true;
            OnPropertyChanged(nameof(IsEmpty));
        }
        catch (Exception)
        {
            HasError = true;
        }
    }

    private async Task RestoreAsync(ModifiedActivityItem? item)
    {
        if (item is null)
        {
            return;
        }

        try
        {
            HasError = false;
            await _custom.RemoveOverrideAsync(item.Change.Id);
            Items = [.. _items.Where(i => i.Change.Id != item.Change.Id)];
        }
        catch (Exception)
        {
            HasError = true;
        }
    }

    private static string Format(CultureInfo culture, string format, params object[] args) => string.Format(culture, format, args);
}
