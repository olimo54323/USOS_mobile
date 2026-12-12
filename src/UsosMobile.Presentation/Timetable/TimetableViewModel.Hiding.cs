using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Timetable;
using UsosMobile.Presentation.Navigation;

namespace UsosMobile.Presentation.Timetable;

// Ukrywanie zajęć: okienko „Ukryj…”, pasek „Cofnij”, „Pokaż ukryte”, przywracanie i lista ukrytych.
public sealed partial class TimetableViewModel
{
    private readonly HideRuleService _hideRules;
    private readonly INavigationService _navigation;
    private IReadOnlyList<HideRule> _rules = [];
    private volatile bool _rulesStale = true;
    private bool _showHidden;
    private HideRuleEditor? _hideEditor;
    private HideRule? _lastHidden;
    private bool _hasHideError;

    /// <summary>Okienko „Ukryj…” albo <see langword="null"/>, gdy zamknięte.</summary>
    public HideRuleEditor? HideEditor
    {
        get => _hideEditor;
        private set
        {
            if (SetProperty(ref _hideEditor, value))
            {
                OnPropertyChanged(nameof(IsHideDialogOpen));
                HasHideError = false;
            }
        }
    }

    /// <summary>Czy otwarte jest okienko „Ukryj…”.</summary>
    public bool IsHideDialogOpen => _hideEditor is not null;

    /// <summary>Czy zapis reguły się nie udał (komunikat w okienku).</summary>
    public bool HasHideError
    {
        get => _hasHideError;
        private set => SetProperty(ref _hasHideError, value);
    }

    /// <summary>Komunikat błędu zapisu reguły.</summary>
    public string HideErrorMessage => _localization["Timetable_HideError"];

    /// <summary>Ostatnio dodana reguła (pasek „Cofnij”) albo <see langword="null"/>.</summary>
    public HideRule? LastHidden
    {
        get => _lastHidden;
        private set
        {
            if (SetProperty(ref _lastHidden, value))
            {
                OnPropertyChanged(nameof(IsUndoVisible));
                OnPropertyChanged(nameof(UndoText));
            }
        }
    }

    /// <summary>Czy pokazać pasek „Cofnij”.</summary>
    public bool IsUndoVisible => _lastHidden is not null;

    /// <summary>Tekst paska, np. „Ukryto: Modelowanie cyfrowe – typ zajęć: Laboratorium”.</summary>
    public string UndoText => _lastHidden is { } rule
        ? string.Format(CultureInfo.CurrentCulture, _localization["Timetable_HiddenToast"], HideRuleDescriber.Describe(rule, _localization))
        : "";

    /// <summary>Czy ukryte zajęcia są pokazane (półprzezroczyste).</summary>
    public bool ShowHidden
    {
        get => _showHidden;
        private set
        {
            if (SetProperty(ref _showHidden, value))
            {
                OnPropertyChanged(nameof(ShowHiddenMenuText));
            }
        }
    }

    /// <summary>Pozycja dymka: „Pokaż ukryte” ze znacznikiem ✓, gdy włączone.</summary>
    public string ShowHiddenMenuText => (_showHidden ? "✓ " : "") + _localization["Timetable_ShowHidden"];

    /// <summary>Otwiera „Ukryj…” dla zajęć w szczegółach.</summary>
    public IRelayCommand StartHideCommand { get; }

    /// <summary>Zamyka „Ukryj…” bez zmian.</summary>
    public IRelayCommand CancelHideCommand { get; }

    /// <summary>Zapisuje regułę z okienka i pokazuje pasek „Cofnij”.</summary>
    public IAsyncRelayCommand ConfirmHideCommand { get; }

    /// <summary>Usuwa ostatnio dodaną regułę.</summary>
    public IAsyncRelayCommand UndoHideCommand { get; }

    /// <summary>Chowa pasek „Cofnij” (po kilku sekundach).</summary>
    public IRelayCommand DismissUndoCommand { get; }

    /// <summary>Włącza lub wyłącza „Pokaż ukryte” (zamyka dymek).</summary>
    public IRelayCommand ToggleShowHiddenCommand { get; }

    /// <summary>Przywraca zajęcia w szczegółach: usuwa regułę, która je ukrywa.</summary>
    public IAsyncRelayCommand RestoreSelectedCommand { get; }

    /// <summary>Otwiera ekran „Ukryte zajęcia” (zamyka dymek).</summary>
    public IAsyncRelayCommand OpenHiddenRulesCommand { get; }

    /// <summary>Otwiera ekran „Kalendarz Google” (zamyka dymek).</summary>
    public IAsyncRelayCommand OpenCalendarExportCommand { get; }

    /// <summary>Otwiera ekran „Zmodyfikowane zajęcia” (zamyka dymek).</summary>
    public IAsyncRelayCommand OpenModifiedActivitiesCommand { get; }

    private void StartHide()
    {
        if (_selectedItem is not { } item)
        {
            return;
        }

        // Zajęcia tygodnia tak, jak widać je w planie (z własnymi i zmianami).
        var activities = _items.Select(i => i.Activity).ToList();
        HideEditor = new HideRuleEditor(item.Activity, _localization, Today, rule =>
            activities.Count(a => rule.Matches(a, ParityOf(DateOnly.FromDateTime(a.Start)))));
        SelectedItem = null;
    }

    private async Task ConfirmHideAsync()
    {
        if (_hideEditor is not { CanConfirm: true } editor)
        {
            return;
        }

        try
        {
            var saved = await _hideRules.AddAsync(editor.Build() with { CreatedAt = _time.GetUtcNow() });
            HideEditor = null;
            _rules = [.. _rules, saved];
            _rulesStale = false;
            Recompose();
            LastHidden = saved;
        }
        catch (Exception)
        {
            // Np. brak sieci przy pierwszym pobraniu identyfikatora użytkownika – okienko zostaje otwarte.
            HasHideError = true;
        }
    }

    private async Task UndoHideAsync()
    {
        if (_lastHidden is not { } rule)
        {
            return;
        }

        LastHidden = null;
        await RemoveRuleAsync(rule);
    }

    private async Task RestoreSelectedAsync()
    {
        if (_selectedItem?.HiddenBy is not { } rule)
        {
            return;
        }

        SelectedItem = null;
        await RemoveRuleAsync(rule);
    }

    private async Task RemoveRuleAsync(HideRule rule)
    {
        try
        {
            await _hideRules.RemoveAsync(rule);
            _rules = [.. _rules.Where(r => r.Id != rule.Id)];
            _rulesStale = false;
            Recompose();
        }
        catch (Exception)
        {
            // Reguła została w bazie – plan zostaje bez zmian; spróbować można z listy ukrytych.
        }
    }

    private void ToggleShowHidden()
    {
        IsMenuOpen = false;
        ShowHidden = !ShowHidden;
        RefreshView();
    }

    private async Task OpenHiddenRulesAsync()
    {
        IsMenuOpen = false;
        await _navigation.GoToAsync(TimetableRoutes.HiddenRules);
    }

    private async Task OpenModifiedActivitiesAsync()
    {
        IsMenuOpen = false;
        await _navigation.GoToAsync(TimetableRoutes.ModifiedActivities);
    }

    private async Task OpenCalendarExportAsync()
    {
        IsMenuOpen = false;
        await _navigation.GoToAsync(TimetableRoutes.CalendarExport);
    }

    // Reguły z bazy przy pierwszym ładowaniu i po zmianie poza tym ekranem (lista ukrytych, inna osoba).
    private async Task EnsureRulesAsync(CancellationToken ct)
    {
        if (!_rulesStale)
        {
            return;
        }

        try
        {
            _rulesStale = false;
            _rules = await _hideRules.GetAsync(ct);
            if (_week is not null)
            {
                Recompose();
            }
        }
        catch (Exception)
        {
            // Bez reguł plan i tak się pokaże; spróbujemy przy następnym ładowaniu.
            _rulesStale = true;
        }
    }

    private void Recompose()
    {
        Items = CreateItems();
        RefreshView();
    }

    private void OnHidingLanguageChanged()
    {
        OnPropertyChanged(nameof(UndoText));
        OnPropertyChanged(nameof(ShowHiddenMenuText));
        OnPropertyChanged(nameof(HideErrorMessage));
    }
}
