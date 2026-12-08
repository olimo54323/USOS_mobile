using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using UsosMobile.Core.Timetable;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Settings;

namespace UsosMobile.Presentation.Timetable;

/// <summary>Kiedy działa ukrycie.</summary>
public enum HideWhen
{
    /// <summary>Tylko te konkretne zajęcia.</summary>
    Occurrence,

    /// <summary>Od dnia, bez końca.</summary>
    From,

    /// <summary>Od dnia do dnia (włącznie).</summary>
    FromTo,
}

/// <summary>
/// Okienko „Ukryj…” dla wybranych zajęć: kiedy (te zajęcia / od dnia / od–do), co (grupa / typ zajęć z przedmiotu /
/// cały przedmiot), parzystość tygodni i podgląd, ile zajęć w pokazanym tygodniu zniknie.
/// </summary>
/// <remarks>Spotkania i egzaminy (bez grup) mają tylko „te zajęcia” – <see cref="CanChooseRange"/> = false.
/// Zajęcia własne: „co” to wszystkie terminy tych zajęć.</remarks>
public sealed class HideRuleEditor : ObservableObject
{
    private readonly ILocalizationService _localization;
    private readonly Func<HideRule, int> _previewCount;
    private readonly List<HideTarget> _targets;
    private HideWhen _when = HideWhen.Occurrence;
    private HideTarget _target;
    private ParityFilter _parity = ParityFilter.Any;
    private DateTime _fromDate;
    private DateTime _toDate;

    /// <summary>Tworzy okienko dla zajęć.</summary>
    /// <param name="activity">Zajęcia, od których zaczyna się ukrywanie.</param>
    /// <param name="localization">Teksty i bieżący język.</param>
    /// <param name="today">Dziś (domyślny początek: wcześniejszy z dnia dzisiejszego i dnia zajęć).</param>
    /// <param name="previewCount">Ile zajęć pokazanego tygodnia ukryłaby reguła.</param>
    public HideRuleEditor(TimetableActivity activity, ILocalizationService localization, DateOnly today, Func<HideRule, int> previewCount)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(previewCount);

        Activity = activity;
        _localization = localization;
        _previewCount = previewCount;

        var language = localization.CurrentLanguageCode;
        Title = activity.CourseName?.Get(language) is { Length: > 0 } course ? course : activity.Name.Get(language);

        var targets = HideRule.TargetsFor(activity).Where(t => t != HideTarget.Occurrence).ToList();
        _target = targets.Count > 0 ? targets[0] : HideTarget.Occurrence;
        CanChooseRange = targets.Count > 0;

        var day = DateOnly.FromDateTime(activity.Start);
        var from = day < today ? day : today;
        _fromDate = from.ToDateTime(TimeOnly.MinValue);
        _toDate = SemesterCalendar.For(from).LastDay.ToDateTime(TimeOnly.MinValue);

        WhenOptions =
        [
            Option("Timetable_HideWhen_OptionOccurrence", () => SetWhen(HideWhen.Occurrence)),
            Option("Timetable_HideWhen_OptionFrom", () => SetWhen(HideWhen.From)),
            Option("Timetable_HideWhen_OptionFromTo", () => SetWhen(HideWhen.FromTo)),
        ];

        var classType = activity.ClassTypeName?.Get(language) is { Length: > 0 } typeName ? typeName : activity.ClassTypeId ?? "";
        _targets = targets;
        TargetOptions = [.. targets.Select(target => new SelectableOption("", target switch
        {
            HideTarget.Group => Format(localization["Timetable_HideTarget_Group"], classType, activity.GroupNumber ?? ""),
            HideTarget.ClassType => Format(localization["Timetable_HideTarget_ClassType"], classType),
            HideTarget.Custom => localization["Timetable_HideTarget_Custom"],
            _ => localization["Timetable_HideTarget_Course"],
        }, () => SetTarget(target)))];

        ParityOptions =
        [
            Option("Timetable_HideParity_OptionAny", () => SetParity(ParityFilter.Any)),
            Option("Timetable_HideParity_OptionOdd", () => SetParity(ParityFilter.Odd)),
            Option("Timetable_HideParity_OptionEven", () => SetParity(ParityFilter.Even)),
        ];

        Sync();
    }

    /// <summary>Zajęcia, od których zaczyna się ukrywanie.</summary>
    public TimetableActivity Activity { get; }

    /// <summary>Nazwa przedmiotu (nagłówek okienka).</summary>
    public string Title { get; }

    /// <summary>Czy można ukryć więcej niż te zajęcia (zajęcia grupy z identyfikatorami).</summary>
    public bool CanChooseRange { get; }

    /// <summary>Kiedy: te zajęcia, od dnia, od–do.</summary>
    public IReadOnlyList<SelectableOption> WhenOptions { get; }

    /// <summary>Co: grupa, typ zajęć z przedmiotu, cały przedmiot (tylko gdy <see cref="CanChooseRange"/>).</summary>
    public IReadOnlyList<SelectableOption> TargetOptions { get; }

    /// <summary>Parzystość tygodni.</summary>
    public IReadOnlyList<SelectableOption> ParityOptions { get; }

    /// <summary>Wybrane „kiedy”.</summary>
    public HideWhen When => _when;

    /// <summary>Czy wybrano zakres dat (pokazać „co”, parzystość i daty).</summary>
    public bool IsRange => _when != HideWhen.Occurrence;

    /// <summary>Czy pokazać datę końcową.</summary>
    public bool IsToVisible => _when == HideWhen.FromTo;

    /// <summary>Pierwszy dzień (dla kontrolki daty – godzina bez znaczenia).</summary>
    public DateTime FromDate
    {
        get => _fromDate;
        set
        {
            if (SetProperty(ref _fromDate, value.Date))
            {
                Sync();
            }
        }
    }

    /// <summary>Ostatni dzień (dla kontrolki daty – godzina bez znaczenia).</summary>
    public DateTime ToDate
    {
        get => _toDate;
        set
        {
            if (SetProperty(ref _toDate, value.Date))
            {
                Sync();
            }
        }
    }

    /// <summary>Czy reguła jest poprawna (koniec nie przed początkiem).</summary>
    public bool CanConfirm => _when != HideWhen.FromTo || _toDate >= _fromDate;

    /// <summary>Podgląd, np. „W tym tygodniu ukryje: 2”.</summary>
    public string PreviewText => CanConfirm
        ? Format(_localization["Timetable_HidePreview"], _previewCount(Build()).ToString(CultureInfo.InvariantCulture))
        : _localization["Timetable_HideInvalidDates"];

    /// <summary>Reguła według wyborów (bez <see cref="HideRule.Id"/> i <see cref="HideRule.CreatedAt"/>).</summary>
    public HideRule Build()
    {
        if (_when == HideWhen.Occurrence || !CanChooseRange)
        {
            return HideRule.For(Activity, HideTarget.Occurrence);
        }

        return HideRule.For(Activity, _target) with
        {
            From = DateOnly.FromDateTime(_fromDate),
            To = _when == HideWhen.FromTo ? DateOnly.FromDateTime(_toDate) : null,
            Parity = _parity,
        };
    }

    private void SetWhen(HideWhen when)
    {
        _when = when;
        Sync();
    }

    private void SetTarget(HideTarget target)
    {
        _target = target;
        Sync();
    }

    private void SetParity(ParityFilter parity)
    {
        _parity = parity;
        Sync();
    }

    // Zaznaczenia opcji zgodne ze stanem (radio w widoku odznacza resztę, ale stan musi się zgadzać też bez widoku).
    private void Sync()
    {
        for (var i = 0; i < WhenOptions.Count; i++)
        {
            WhenOptions[i].SetSelectedSilently(i == (int)_when);
        }

        for (var i = 0; i < TargetOptions.Count; i++)
        {
            TargetOptions[i].SetSelectedSilently(_targets[i] == _target);
        }

        for (var i = 0; i < ParityOptions.Count; i++)
        {
            ParityOptions[i].SetSelectedSilently(i == (int)_parity);
        }

        OnPropertyChanged(nameof(When));
        OnPropertyChanged(nameof(IsRange));
        OnPropertyChanged(nameof(IsToVisible));
        OnPropertyChanged(nameof(CanConfirm));
        OnPropertyChanged(nameof(PreviewText));
    }

    private SelectableOption Option(string titleKey, Action onSelected) =>
        new(titleKey, _localization[titleKey], onSelected);

    private static string Format(string format, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, format, args);
}
