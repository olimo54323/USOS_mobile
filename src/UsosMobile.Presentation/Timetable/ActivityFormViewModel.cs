using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Places;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Navigation;
using UsosMobile.Presentation.Settings;

namespace UsosMobile.Presentation.Timetable;

/// <summary>Co robi formularz zajęć.</summary>
public enum ActivityFormMode
{
    /// <summary>Dodanie zajęć własnych.</summary>
    Add,

    /// <summary>Edycja zajęć własnych („dla tego” albo „dla wszystkich” terminów).</summary>
    EditCustom,

    /// <summary>„Modyfikuj” zajęcia z USOS (miejsce, notatka, godziny, dzień).</summary>
    ModifyUsos,
}

/// <summary>Przedmiot do wyboru: z listy kursów albo „Inne” (<see cref="CourseId"/> = <see langword="null"/>).</summary>
/// <param name="CourseId">Przedmiot albo <see langword="null"/> – własny tytuł.</param>
/// <param name="Name">Nazwa przedmiotu.</param>
public sealed record SubjectChoice(string? CourseId, LocalizedText Name);

/// <summary>Podpowiedź pola „Sala”.</summary>
/// <param name="Text">Tekst, np. „334, Wydział Automatyki (BU/0022)”.</param>
/// <param name="Location">Sala.</param>
public sealed record RoomSuggestion(string Text, ActivityLocation Location);

/// <summary>
/// Formularz zajęć: dodanie i edycja zajęć własnych oraz „Modyfikuj” zajęć z USOS. Ekran planu ustawia go
/// metodą Start… i otwiera stronę formularza; zapis wraca do planu (<c>..</c>).
/// </summary>
/// <remarks>
/// <para>Miejsce: sala (wydział i sala z podpowiedziami z katalogu sal, a bez niego – z sal w planie; można też
/// wpisać salę spoza listy), zdalnie (link lub informacja, nieobowiązkowe) albo inne miejsce (tekst).</para>
/// <para>„Zastosuj dla tego” zapisuje zmianę jednego terminu (także na inny dzień); „dla wszystkich” – zmienia
/// zajęcia własne albo wszystkie terminy grupy z USOS (bez zmiany dnia).</para>
/// </remarks>
public sealed class ActivityFormViewModel : ObservableObject
{
    private const int SuggestionLimit = 8;

    private static readonly CustomActivityType[] Types = Enum.GetValues<CustomActivityType>();

    private readonly CustomTimetableService _custom;
    private readonly UserCoursesService _courses;
    private readonly PlacesCatalogService _places;
    private readonly ILocalizationService _localization;
    private readonly INavigationService _navigation;
    private readonly TimeProvider _time;

    private ActivityFormMode _mode;
    private CustomActivity? _editedActivity;
    private TimetableActivity? _original;
    private ActivityOverride? _modifiedBy;
    private CustomTimetable _timetable = CustomTimetable.Empty;
    private IReadOnlyList<TimetableActivity> _plan = [];
    private DateOnly _originalDay;

    private List<SubjectChoice> _subjects = [];
    private IReadOnlyList<string> _subjectNames = [];
    private int _selectedSubjectIndex;
    private string _ownTitle = "";
    private string _fixedTitle = "";
    private int _selectedTypeIndex;

    private LocationKind _locationKind = LocationKind.Room;
    private string _remoteText = "";
    private string _otherText = "";
    private PlacesCatalog? _catalog;
    private IReadOnlyList<string> _facultyNames = [];
    private int _selectedFacultyIndex;
    private string _roomQuery = "";
    private ActivityLocation? _selectedRoom;
    private IReadOnlyList<RoomSuggestion> _suggestions = [];

    private DateTime _date;
    private TimeSpan _startTime;
    private TimeSpan _endTime;
    private RepeatKind _repeat = RepeatKind.Once;
    private ParityFilter _weeks = ParityFilter.Any;
    private bool _fillsGaps;
    private DateTime _fillFrom;
    private DateTime _until;
    private string _note = "";

    private string _validationMessage = "";
    private bool _showValidation;
    private bool _hasError;

    /// <summary>Tworzy formularz.</summary>
    /// <param name="custom">Zajęcia własne i zmiany terminów.</param>
    /// <param name="courses">Przedmioty osoby.</param>
    /// <param name="places">Katalog sal.</param>
    /// <param name="localization">Teksty i bieżący język.</param>
    /// <param name="navigation">Nawigacja (powrót do planu, potwierdzenie usunięcia).</param>
    /// <param name="time">Zegar; domyślnie systemowy.</param>
    public ActivityFormViewModel(
        CustomTimetableService custom,
        UserCoursesService courses,
        PlacesCatalogService places,
        ILocalizationService localization,
        INavigationService navigation,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(custom);
        ArgumentNullException.ThrowIfNull(courses);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(navigation);

        _custom = custom;
        _courses = courses;
        _places = places;
        _localization = localization;
        _navigation = navigation;
        _time = time ?? TimeProvider.System;

        LocationOptions =
        [
            Option("Timetable_FormLocationRoom", () => SetLocationKind(LocationKind.Room)),
            Option("Timetable_FormLocationRemote", () => SetLocationKind(LocationKind.Remote)),
            Option("Timetable_FormLocationOther", () => SetLocationKind(LocationKind.Other)),
        ];
        RepeatOptions =
        [
            Option("Timetable_FormRepeatOnce", () => SetRepeat(RepeatKind.Once)),
            Option("Timetable_FormRepeatWeekly", () => SetRepeat(RepeatKind.Weekly)),
            Option("Timetable_FormRepeatOdd", () => SetRepeat(RepeatKind.OddWeeks)),
            Option("Timetable_FormRepeatEven", () => SetRepeat(RepeatKind.EvenWeeks)),
        ];
        // Jak w USOS – tylko istniejące terminy; pozostałe opcje dodają brakujące terminy w zakresie od–do.
        WeeksOptions =
        [
            Option("Timetable_FormWeeksAsUsos", () => SetWeeks(ParityFilter.Any, fillsGaps: false)),
            Option("Timetable_FormRepeatWeekly", () => SetWeeks(ParityFilter.Any, fillsGaps: true)),
            Option("Timetable_FormRepeatOdd", () => SetWeeks(ParityFilter.Odd, fillsGaps: true)),
            Option("Timetable_FormRepeatEven", () => SetWeeks(ParityFilter.Even, fillsGaps: true)),
        ];

        LoadCommand = new AsyncRelayCommand(LoadAsync);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        ApplyOneCommand = new AsyncRelayCommand(ApplyOneAsync);
        ApplyAllCommand = new AsyncRelayCommand(ApplyAllAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync);
        CancelCommand = new AsyncRelayCommand(() => _navigation.GoToAsync(".."));
        PickRoomCommand = new RelayCommand<RoomSuggestion>(PickRoom);
        ChangeRoomCommand = new RelayCommand(ChangeRoom);

        StartAdd(DateOnly.FromDateTime(_time.GetLocalNow().DateTime), CustomTimetable.Empty, []);
    }

    /// <summary>Tryb formularza.</summary>
    public ActivityFormMode Mode => _mode;

    /// <summary>Nagłówek strony: „Dodaj zajęcia”, „Edytuj zajęcia”, „Modyfikuj zajęcia”.</summary>
    public string PageTitle => _localization[_mode switch
    {
        ActivityFormMode.Add => "Timetable_FormAddTitle",
        ActivityFormMode.EditCustom => "Timetable_FormEditTitle",
        _ => "Timetable_FormModifyTitle",
    }];

    /// <summary>Czy to dodawanie (przycisk „Zapisz”).</summary>
    public bool IsAddMode => _mode == ActivityFormMode.Add;

    /// <summary>Czy to edycja lub „Modyfikuj” (przyciski „Zastosuj dla tego” / „dla wszystkich”).</summary>
    public bool IsApplyMode => !IsAddMode;

    /// <summary>Czy można zastosować zmianę do wszystkich terminów (zajęcia własne albo grupa z USOS).</summary>
    public bool CanApplyToAll => _mode == ActivityFormMode.EditCustom
        || (_mode == ActivityFormMode.ModifyUsos && _original is { } original && ActivityOverride.CanApplyToGroup(original));

    /// <summary>Czy można usunąć (zajęcia własne).</summary>
    public bool CanDelete => _mode == ActivityFormMode.EditCustom;

    /// <summary>Czy wybiera się przedmiot i typ (zajęcia własne).</summary>
    public bool CanChooseSubject => _mode != ActivityFormMode.ModifyUsos;

    /// <summary>Czy przedmiot jest stały (zajęcia z USOS) – pokazana sama nazwa.</summary>
    public bool IsSubjectFixed => !CanChooseSubject;

    /// <summary>Nazwa zajęć z USOS (tryb „Modyfikuj”).</summary>
    public string FixedTitle => _fixedTitle;

    /// <summary>Przedmioty do wyboru (ostatni – „Inne”).</summary>
    public IReadOnlyList<string> SubjectNames
    {
        get => _subjectNames;
        private set => SetProperty(ref _subjectNames, value);
    }

    /// <summary>Wybrany przedmiot.</summary>
    public int SelectedSubjectIndex
    {
        get => _selectedSubjectIndex;
        set
        {
            if (value >= 0 && SetProperty(ref _selectedSubjectIndex, value))
            {
                OnPropertyChanged(nameof(IsOwnTitleVisible));
                Validate();
            }
        }
    }

    /// <summary>Czy pokazać pole własnego tytułu („Inne”).</summary>
    public bool IsOwnTitleVisible => CanChooseSubject && SelectedSubject.CourseId is null;

    /// <summary>Własny tytuł, np. „Konsultacje z promotorem”.</summary>
    public string OwnTitle
    {
        get => _ownTitle;
        set
        {
            if (SetProperty(ref _ownTitle, value ?? ""))
            {
                Validate();
            }
        }
    }

    /// <summary>Typy zajęć do wyboru.</summary>
    public IReadOnlyList<string> TypeNames => [.. Types.Select(t => _localization["Timetable_CustomType_" + t])];

    /// <summary>Wybrany typ zajęć.</summary>
    public int SelectedTypeIndex
    {
        get => _selectedTypeIndex;
        set
        {
            if (value >= 0)
            {
                SetProperty(ref _selectedTypeIndex, value);
            }
        }
    }

    /// <summary>Rodzaj miejsca: sala, zdalnie, inne.</summary>
    public IReadOnlyList<SelectableOption> LocationOptions { get; }

    /// <summary>Czy miejscem jest sala.</summary>
    public bool IsRoom => _locationKind == LocationKind.Room;

    /// <summary>Czy zajęcia są zdalne.</summary>
    public bool IsRemote => _locationKind == LocationKind.Remote;

    /// <summary>Czy miejsce jest inne (tekst).</summary>
    public bool IsOther => _locationKind == LocationKind.Other;

    /// <summary>Link do spotkania lub informacja (nieobowiązkowe).</summary>
    public string RemoteText
    {
        get => _remoteText;
        set => SetProperty(ref _remoteText, value ?? "");
    }

    /// <summary>Opis innego miejsca.</summary>
    public string OtherText
    {
        get => _otherText;
        set => SetProperty(ref _otherText, value ?? "");
    }

    /// <summary>Wydziały (pierwszy – „Wszystkie wydziały”); pusta lista, gdy katalog nie ma wydziałów.</summary>
    public IReadOnlyList<string> FacultyNames
    {
        get => _facultyNames;
        private set
        {
            if (SetProperty(ref _facultyNames, value))
            {
                OnPropertyChanged(nameof(HasFaculties));
            }
        }
    }

    /// <summary>Czy pokazać wybór wydziału.</summary>
    public bool HasFaculties => _facultyNames.Count > 1;

    /// <summary>Wybrany wydział (0 – wszystkie).</summary>
    public int SelectedFacultyIndex
    {
        get => _selectedFacultyIndex;
        set
        {
            if (value >= 0 && SetProperty(ref _selectedFacultyIndex, value))
            {
                UpdateSuggestions();
            }
        }
    }

    /// <summary>Tekst pola „Sala”: wpisywany (podpowiedzi) albo wybrana sala.</summary>
    public string RoomQuery
    {
        get => _roomQuery;
        set
        {
            value ??= "";
            if (!SetProperty(ref _roomQuery, value))
            {
                return;
            }

            // Zmiana tekstu po wyborze sali – wybór przestaje obowiązywać (sala wpisana ręcznie).
            if (_selectedRoom is { } selected && RoomText(selected) != value)
            {
                _selectedRoom = null;
                OnRoomSelectionChanged();
            }

            UpdateSuggestions();
        }
    }

    /// <summary>Czy sala jest wybrana z listy (karta z „Zmień” zamiast pola tekstowego).</summary>
    public bool HasSelectedRoom => _selectedRoom is not null;

    /// <summary>Czy pokazać pole „Sala” (sala jeszcze niewybrana z listy).</summary>
    public bool IsRoomEntryVisible => !HasSelectedRoom;

    /// <summary>Opis wybranej sali, np. „334, Budynek AEI (BU/0022)”.</summary>
    public string SelectedRoomText => _selectedRoom is { } room ? RoomText(room) : "";

    /// <summary>Podpowiedzi sal.</summary>
    public IReadOnlyList<RoomSuggestion> Suggestions
    {
        get => _suggestions;
        private set
        {
            if (SetProperty(ref _suggestions, value))
            {
                OnPropertyChanged(nameof(HasSuggestions));
            }
        }
    }

    /// <summary>Czy pokazać podpowiedzi.</summary>
    public bool HasSuggestions => _suggestions.Count > 0;

    /// <summary>Dzień zajęć.</summary>
    public DateTime Date
    {
        get => _date;
        set
        {
            if (SetProperty(ref _date, value.Date))
            {
                Validate();
            }
        }
    }

    /// <summary>Godzina rozpoczęcia.</summary>
    public TimeSpan StartTime
    {
        get => _startTime;
        set
        {
            if (SetProperty(ref _startTime, value))
            {
                Validate();
            }
        }
    }

    /// <summary>Godzina zakończenia.</summary>
    public TimeSpan EndTime
    {
        get => _endTime;
        set
        {
            if (SetProperty(ref _endTime, value))
            {
                Validate();
            }
        }
    }

    /// <summary>Czy wybiera się powtarzanie (zajęcia własne).</summary>
    public bool CanChooseRepeat => _mode != ActivityFormMode.ModifyUsos;

    /// <summary>Powtarzanie: jednorazowo, co tydzień, nieparzyste, parzyste.</summary>
    public IReadOnlyList<SelectableOption> RepeatOptions { get; }

    /// <summary>Czy pokazać datę końca powtarzania.</summary>
    public bool IsUntilVisible => CanChooseRepeat && _repeat != RepeatKind.Once;

    /// <summary>Czy wybiera się tygodnie zajęć z USOS (tryb „Modyfikuj”, tylko dla „Zastosuj dla wszystkich”).</summary>
    public bool CanChooseWeeks => _mode == ActivityFormMode.ModifyUsos && CanApplyToAll;

    /// <summary>
    /// Tygodnie zajęć z USOS: jak w USOS, co tydzień, co dwa tygodnie nieparzyste, co dwa tygodnie parzyste
    /// (trzy ostatnie dodają brakujące terminy).
    /// </summary>
    public IReadOnlyList<SelectableOption> WeeksOptions { get; }

    /// <summary>Czy pokazać zakres dodawania brakujących terminów (od–do).</summary>
    public bool IsFillRangeVisible => CanChooseWeeks && _fillsGaps;

    /// <summary>Pierwszy dzień dodawania brakujących terminów (domyślnie dzień modyfikowanego terminu).</summary>
    public DateTime GapsFrom
    {
        get => _fillFrom;
        set
        {
            if (SetProperty(ref _fillFrom, value.Date))
            {
                Validate();
            }
        }
    }

    /// <summary>Ostatni dzień powtarzania (domyślnie koniec semestru).</summary>
    public DateTime Until
    {
        get => _until;
        set
        {
            if (SetProperty(ref _until, value.Date))
            {
                Validate();
            }
        }
    }

    /// <summary>Notatka.</summary>
    public string Note
    {
        get => _note;
        set => SetProperty(ref _note, value ?? "");
    }

    /// <summary>Błąd w danych formularza (pusty – brak).</summary>
    public string ValidationMessage
    {
        get => _validationMessage;
        private set
        {
            if (SetProperty(ref _validationMessage, value))
            {
                OnPropertyChanged(nameof(HasValidationMessage));
            }
        }
    }

    /// <summary>Czy pokazać błąd danych.</summary>
    public bool HasValidationMessage => _validationMessage.Length > 0;

    /// <summary>Czy zapis się nie udał.</summary>
    public bool HasError
    {
        get => _hasError;
        private set => SetProperty(ref _hasError, value);
    }

    /// <summary>Komunikat błędu zapisu.</summary>
    public string ErrorMessage => _localization["Timetable_FormSaveError"];

    /// <summary>Wczytuje przedmioty i katalog sal (przy wejściu na stronę).</summary>
    public IAsyncRelayCommand LoadCommand { get; }

    /// <summary>Zapisuje nowe zajęcia własne.</summary>
    public IAsyncRelayCommand SaveCommand { get; }

    /// <summary>Zastosuj dla tego terminu.</summary>
    public IAsyncRelayCommand ApplyOneCommand { get; }

    /// <summary>Zastosuj dla wszystkich terminów.</summary>
    public IAsyncRelayCommand ApplyAllCommand { get; }

    /// <summary>Usuwa zajęcia własne (po potwierdzeniu).</summary>
    public IAsyncRelayCommand DeleteCommand { get; }

    /// <summary>Wraca do planu bez zmian.</summary>
    public IAsyncRelayCommand CancelCommand { get; }

    /// <summary>Wybiera salę z podpowiedzi.</summary>
    public IRelayCommand<RoomSuggestion> PickRoomCommand { get; }

    /// <summary>„Zmień” na karcie wybranej sali – wraca do pola z podpowiedziami.</summary>
    public IRelayCommand ChangeRoomCommand { get; }

    private SubjectChoice SelectedSubject =>
        _selectedSubjectIndex >= 0 && _selectedSubjectIndex < _subjects.Count ? _subjects[_selectedSubjectIndex] : Other;

    private SubjectChoice Other => new(null, new LocalizedText(_localization["Timetable_FormSubjectOther"], _localization["Timetable_FormSubjectOther"]));

    private string Language => _localization.CurrentLanguageCode;

    /// <summary>Formularz nowych zajęć własnych w danym dniu.</summary>
    /// <param name="day">Dzień.</param>
    /// <param name="timetable">Zajęcia własne i zmiany (stan z planu).</param>
    /// <param name="plan">Zajęcia pokazanego tygodnia (przedmioty i sale bez sieci).</param>
    public void StartAdd(DateOnly day, CustomTimetable timetable, IReadOnlyList<TimetableActivity> plan)
    {
        Reset(ActivityFormMode.Add, timetable, plan);
        _originalDay = day;
        _date = day.ToDateTime(TimeOnly.MinValue);
        _startTime = new TimeSpan(8, 0, 0);
        _endTime = new TimeSpan(9, 30, 0);
        _until = SemesterCalendar.For(day).LastDay.ToDateTime(TimeOnly.MinValue);
        SetSubjectsFromPlan(null);
        _selectedTypeIndex = Array.IndexOf(Types, CustomActivityType.Other);
        Sync();
    }

    /// <summary>Formularz edycji zajęć własnych.</summary>
    /// <param name="activity">Zajęcia własne.</param>
    /// <param name="shown">Pokazany termin (po zmianach).</param>
    /// <param name="original">Termin przed zmianą jednego terminu.</param>
    /// <param name="modifiedBy">Zmiana tego terminu albo <see langword="null"/>.</param>
    /// <param name="timetable">Zajęcia własne i zmiany.</param>
    /// <param name="plan">Zajęcia pokazanego tygodnia.</param>
    public void StartEdit(
        CustomActivity activity,
        TimetableActivity shown,
        TimetableActivity original,
        ActivityOverride? modifiedBy,
        CustomTimetable timetable,
        IReadOnlyList<TimetableActivity> plan)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(original);

        Reset(ActivityFormMode.EditCustom, timetable, plan);
        _editedActivity = activity;
        _original = original;
        _modifiedBy = modifiedBy;
        FillFrom(shown, original);
        _repeat = activity.Recurrence.Kind;
        _until = (activity.Recurrence.Until ?? SemesterCalendar.For(_originalDay).LastDay).ToDateTime(TimeOnly.MinValue);
        SetSubjectsFromPlan(activity.CourseId is null ? null : new SubjectChoice(activity.CourseId, activity.Title));
        if (activity.CourseId is null)
        {
            _ownTitle = activity.Title.Get(Language);
        }

        _selectedTypeIndex = Array.IndexOf(Types, activity.Type);
        Sync();
    }

    /// <summary>Formularz „Modyfikuj” zajęć z USOS.</summary>
    /// <param name="shown">Pokazany termin (po zmianach).</param>
    /// <param name="original">Termin z USOS przed zmianą.</param>
    /// <param name="modifiedBy">Zmiana, która dotyczy terminu, albo <see langword="null"/>.</param>
    /// <param name="timetable">Zajęcia własne i zmiany.</param>
    /// <param name="plan">Zajęcia pokazanego tygodnia.</param>
    public void StartModify(
        TimetableActivity shown,
        TimetableActivity original,
        ActivityOverride? modifiedBy,
        CustomTimetable timetable,
        IReadOnlyList<TimetableActivity> plan)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(original);

        Reset(ActivityFormMode.ModifyUsos, timetable, plan);
        _original = original;
        _modifiedBy = modifiedBy;
        _fixedTitle = original.CourseName?.Get(Language) is { Length: > 0 } course ? course : original.Name.Get(Language);
        FillFrom(shown, original);
        var group = timetable.Overrides.FirstOrDefault(o => o.Scope == OverrideScope.Group && o.Matches(original));
        _weeks = group?.Weeks ?? ParityFilter.Any;
        _fillsGaps = group?.FillsGaps ?? false;
        _fillFrom = (group?.FillFrom ?? _originalDay).ToDateTime(TimeOnly.MinValue);
        _until = (group?.FillUntil ?? SemesterCalendar.For(_originalDay).LastDay).ToDateTime(TimeOnly.MinValue);
        Sync();
    }

    private void Reset(ActivityFormMode mode, CustomTimetable timetable, IReadOnlyList<TimetableActivity> plan)
    {
        ArgumentNullException.ThrowIfNull(timetable);
        ArgumentNullException.ThrowIfNull(plan);

        _mode = mode;
        _timetable = timetable;
        _plan = plan;
        _editedActivity = null;
        _original = null;
        _modifiedBy = null;
        _ownTitle = "";
        _fixedTitle = "";
        _locationKind = LocationKind.Room;
        _remoteText = "";
        _otherText = "";
        _roomQuery = "";
        _selectedRoom = null;
        _selectedFacultyIndex = 0;
        _repeat = RepeatKind.Once;
        _weeks = ParityFilter.Any;
        _fillsGaps = false;
        _note = "";
        _validationMessage = "";
        _showValidation = false;
        _hasError = false;
    }

    private void FillFrom(TimetableActivity shown, TimetableActivity original)
    {
        _originalDay = DateOnly.FromDateTime(original.Start);
        _date = shown.Start.Date;
        _startTime = shown.Start.TimeOfDay;
        _endTime = shown.End.TimeOfDay;
        _note = shown.Note ?? "";

        var location = ActivityLocation.Of(shown);
        _locationKind = location.Kind;
        switch (location.Kind)
        {
            case LocationKind.Remote:
                _remoteText = location.Text ?? "";
                break;
            case LocationKind.Other:
                _otherText = location.Text ?? "";
                break;
            default:
                if (location.RoomNumber is not null || location.BuildingId is not null)
                {
                    _selectedRoom = location;
                    _roomQuery = RoomText(location);
                }

                break;
        }
    }

    // Przedmioty z pokazanego tygodnia (bez sieci) + edytowany przedmiot + „Inne”; lista z USOS zastąpi je w LoadAsync.
    private void SetSubjectsFromPlan(SubjectChoice? selected)
    {
        var fromPlan = _plan
            .Where(a => a.CustomActivityId is null && a.CourseId is { Length: > 0 } && a.CourseName is not null)
            .Select(a => new SubjectChoice(a.CourseId, a.CourseName!));
        SetSubjects(selected is null ? fromPlan : fromPlan.Prepend(selected), selected?.CourseId);
    }

    private void SetSubjects(IEnumerable<SubjectChoice> courses, string? selectedCourseId)
    {
        _subjects =
        [
            .. courses
                .DistinctBy(c => c.CourseId, StringComparer.Ordinal)
                .OrderBy(c => c.Name.Get(Language), StringComparer.Create(CultureOf(Language), ignoreCase: true)),
            Other,
        ];
        SubjectNames = [.. _subjects.Select(s => s.Name.Get(Language))];

        var index = selectedCourseId is null ? -1 : _subjects.FindIndex(s => s.CourseId == selectedCourseId);
        _selectedSubjectIndex = index >= 0 ? index : _subjects.Count - 1;
        OnPropertyChanged(nameof(SelectedSubjectIndex));
        OnPropertyChanged(nameof(IsOwnTitleVisible));
    }

    private async Task LoadAsync()
    {
        try
        {
            var courses = await _courses.GetAsync();
            if (courses.Count > 0)
            {
                var selected = SelectedSubject.CourseId;
                var edited = _editedActivity is { CourseId: { } courseId } activity ? new SubjectChoice(courseId, activity.Title) : null;
                var choices = courses.Select(c => new SubjectChoice(c.CourseId, c.Name));
                SetSubjects(edited is null ? choices : choices.Append(edited), selected);
            }
        }
        catch (Exception)
        {
            // Bez sieci zostają przedmioty z planu.
        }

        try
        {
            SetCatalog(await _places.GetAsync());
            SetCatalog(await _places.RefreshIfStaleAsync());
        }
        catch (Exception)
        {
            // Bez katalogu podpowiedzi pochodzą z sal w planie; salę można też wpisać.
        }
    }

    private void SetCatalog(PlacesCatalog? catalog)
    {
        if (catalog is null || ReferenceEquals(catalog, _catalog))
        {
            return;
        }

        _catalog = catalog;
        FacultyNames = catalog.Faculties.Count == 0
            ? []
            : [_localization["Timetable_FormAllFaculties"], .. catalog.Faculties.Select(f => f.Name.Get(Language))];
        _selectedFacultyIndex = 0;
        OnPropertyChanged(nameof(SelectedFacultyIndex));
        UpdateSuggestions();
    }

    private void UpdateSuggestions()
    {
        var query = _roomQuery.Trim();
        if (!IsRoom || query.Length == 0 || _selectedRoom is not null)
        {
            Suggestions = [];
            return;
        }

        if (_catalog is { Rooms.Count: > 0 } catalog)
        {
            var facultyId = _selectedFacultyIndex > 0 && _selectedFacultyIndex <= catalog.Faculties.Count
                ? catalog.Faculties[_selectedFacultyIndex - 1].Id
                : null;
            Suggestions =
            [
                .. catalog.Search(facultyId, query, Language, SuggestionLimit).Select(c =>
                {
                    var location = new ActivityLocation(LocationKind.Room)
                    {
                        BuildingId = c.Building.Id,
                        BuildingName = c.Building.Name,
                        RoomId = c.Room.Id,
                        RoomNumber = c.Room.Number,
                    };
                    return new RoomSuggestion(RoomText(location), location);
                }),
            ];
            return;
        }

        // Bez katalogu: sale z planu tygodnia.
        Suggestions =
        [
            .. _plan
                .Where(a => a.LocationKind == LocationKind.Room && a.RoomNumber is { Length: > 0 })
                .Select(ActivityLocation.Of)
                .DistinctBy(l => (l.BuildingId, l.RoomNumber))
                .Where(l => l.RoomNumber!.StartsWith(query, StringComparison.OrdinalIgnoreCase)
                    || (l.BuildingId?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (l.BuildingName?.Get(Language).Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
                .Take(SuggestionLimit)
                .Select(l => new RoomSuggestion(RoomText(l), l)),
        ];
    }

    private void PickRoom(RoomSuggestion? suggestion)
    {
        if (suggestion is null)
        {
            return;
        }

        _selectedRoom = suggestion.Location;
        _roomQuery = suggestion.Text;
        OnPropertyChanged(nameof(RoomQuery));
        OnRoomSelectionChanged();
        Suggestions = [];
    }

    // „Zmień”: wybór przestaje obowiązywać, w polu zostaje numer sali do poprawienia (z podpowiedziami).
    private void ChangeRoom()
    {
        if (_selectedRoom is not { } room)
        {
            return;
        }

        _selectedRoom = null;
        _roomQuery = room.RoomNumber ?? "";
        OnPropertyChanged(nameof(RoomQuery));
        OnRoomSelectionChanged();
        UpdateSuggestions();
    }

    private void OnRoomSelectionChanged()
    {
        OnPropertyChanged(nameof(HasSelectedRoom));
        OnPropertyChanged(nameof(IsRoomEntryVisible));
        OnPropertyChanged(nameof(SelectedRoomText));
    }

    private string RoomText(ActivityLocation location)
    {
        var building = location.BuildingName?.Get(Language) is { Length: > 0 } name
            ? location.BuildingId is { Length: > 0 } id ? $"{name} ({id})" : name
            : location.BuildingId ?? "";
        return string.Join(", ", new[] { location.RoomNumber ?? "", building }.Where(p => p.Length > 0));
    }

    private ActivityLocation BuildLocation() => _locationKind switch
    {
        LocationKind.Remote => new ActivityLocation(LocationKind.Remote) { Text = _remoteText },
        LocationKind.Other => new ActivityLocation(LocationKind.Other) { Text = _otherText },
        _ => _selectedRoom
             ?? (string.IsNullOrWhiteSpace(_roomQuery)
                 ? ActivityLocation.None
                 : new ActivityLocation(LocationKind.Room) { RoomNumber = _roomQuery.Trim() }),
    };

    private DateOnly Day => DateOnly.FromDateTime(_date);

    private TimeOnly Start => TimeOnly.FromTimeSpan(_startTime);

    private TimeOnly End => TimeOnly.FromTimeSpan(_endTime);

    // Zajęcia własne z pól formularza (dla edycji – z identyfikatorem i datą dodania edytowanych).
    private CustomActivity BuildCustom(DateOnly first)
    {
        var subject = SelectedSubject;
        var title = subject.CourseId is null ? new LocalizedText(_ownTitle.Trim(), _ownTitle.Trim()) : subject.Name;
        var recurrence = _repeat == RepeatKind.Once
            ? new RecurrenceRule(RepeatKind.Once, first)
            : new RecurrenceRule(_repeat, first, DateOnly.FromDateTime(_until));

        return new CustomActivity(title, Types[Math.Clamp(_selectedTypeIndex, 0, Types.Length - 1)], recurrence, Start, End)
        {
            Id = _editedActivity?.Id ?? 0,
            CreatedAt = _editedActivity?.CreatedAt ?? _time.GetUtcNow(),
            CourseId = subject.CourseId,
            Location = BuildLocation(),
            Note = string.IsNullOrWhiteSpace(_note) ? null : _note.Trim(),
        };
    }

    private bool Validate(bool forAll = false)
    {
        string? key = null;
        if (CanChooseSubject && SelectedSubject.CourseId is null && string.IsNullOrWhiteSpace(_ownTitle))
        {
            key = "Timetable_FormErrorTitle";
        }
        else if (_endTime <= _startTime)
        {
            key = "Timetable_FormErrorTime";
        }
        else if (IsUntilVisible && _until < _date)
        {
            key = "Timetable_FormErrorUntil";
        }
        else if (forAll && IsFillRangeVisible && _until < _fillFrom)
        {
            key = "Timetable_FormErrorUntil";
        }
        else if (forAll && _mode == ActivityFormMode.ModifyUsos && Day != _originalDay)
        {
            key = "Timetable_FormErrorDayForAll";
        }

        // Błędy widać dopiero po pierwszej próbie zapisu – nie przy otwarciu pustego formularza.
        ValidationMessage = key is null || !_showValidation ? "" : _localization[key];
        return key is null;
    }

    private async Task SaveAsync()
    {
        _showValidation = true;
        if (_mode != ActivityFormMode.Add || !Validate())
        {
            return;
        }

        await RunAsync(() => _custom.SaveActivityAsync(BuildCustom(Day)));
    }

    private async Task ApplyOneAsync()
    {
        _showValidation = true;
        if (_original is not { } original || !Validate())
        {
            return;
        }

        TimetableActivity replacement;
        if (_mode == ActivityFormMode.EditCustom && _editedActivity is not null)
        {
            replacement = BuildCustom(Day).ToActivity(Day);
        }
        else
        {
            replacement = BuildLocation().ApplyTo(original with
            {
                Start = Day.ToDateTime(Start),
                End = Day.ToDateTime(End),
                Note = string.IsNullOrWhiteSpace(_note) ? null : _note.Trim(),
            });
        }

        var existing = _modifiedBy is { Scope: OverrideScope.Occurrence } occurrence ? occurrence : null;
        var change = ActivityOverride.ForOccurrence(original, replacement) with
        {
            Id = existing?.Id ?? 0,
            CreatedAt = existing?.CreatedAt ?? _time.GetUtcNow(),
        };

        await RunAsync(() => _custom.SaveOverrideAsync(change));
    }

    private async Task ApplyAllAsync()
    {
        _showValidation = true;
        if (_original is not { } original || !CanApplyToAll || !Validate(forAll: true))
        {
            return;
        }

        await RunAsync(async () =>
        {
            if (_mode == ActivityFormMode.EditCustom && _editedActivity is { } edited)
            {
                // Ten sam dzień – seria bez zmian początku; inny dzień – seria zaczyna się od nowa od tego dnia.
                var first = Day == _originalDay ? edited.Recurrence.First : Day;
                await _custom.SaveActivityAsync(BuildCustom(first));
            }
            else
            {
                var existing = _timetable.Overrides.FirstOrDefault(o => o.Scope == OverrideScope.Group && o.Matches(original));
                var change = ActivityOverride.ForGroup(original, Start, End, BuildLocation(), _note) with
                {
                    Weeks = _weeks,
                    FillsGaps = _fillsGaps,
                    FillFrom = _fillsGaps ? DateOnly.FromDateTime(_fillFrom) : null,
                    FillUntil = _fillsGaps ? DateOnly.FromDateTime(_until) : null,
                    Id = existing?.Id ?? 0,
                    CreatedAt = existing?.CreatedAt ?? _time.GetUtcNow(),
                };
                await _custom.SaveOverrideAsync(change);
            }

            // Zmiana tylko tego terminu ustąpiłaby zmianie wszystkich – usuwamy ją, żeby termin szedł za resztą.
            if (_modifiedBy is { Scope: OverrideScope.Occurrence } occurrence)
            {
                await _custom.RemoveOverrideAsync(occurrence.Id);
            }
        });
    }

    private async Task DeleteAsync()
    {
        if (_editedActivity is not { } activity)
        {
            return;
        }

        var confirmed = await _navigation.ConfirmAsync(
            _localization["Timetable_FormDeleteTitle"],
            string.Format(CultureInfo.CurrentCulture, _localization["Timetable_FormDeleteMessage"], activity.Title.Get(Language)),
            _localization["Timetable_FormDelete"],
            _localization["Common_Cancel"]);
        if (!confirmed)
        {
            return;
        }

        await RunAsync(() => _custom.RemoveActivityAsync(activity.Id));
    }

    // Zapis i powrót do planu; błąd zostawia formularz z komunikatem.
    private async Task RunAsync(Func<Task> save)
    {
        HasError = false;
        try
        {
            await save();
        }
        catch (Exception)
        {
            HasError = true;
            return;
        }

        await _navigation.GoToAsync("..");
    }

    private void SetLocationKind(LocationKind kind)
    {
        _locationKind = kind;
        Sync();
    }

    private void SetRepeat(RepeatKind repeat)
    {
        _repeat = repeat;
        Sync();
    }

    private void SetWeeks(ParityFilter weeks, bool fillsGaps)
    {
        _weeks = weeks;
        _fillsGaps = fillsGaps;
        Sync();
    }

    private void Sync()
    {
        // Kolejność opcji tygodni: jak w USOS, co tydzień, nieparzyste, parzyste. Zapisana wcześniej zmiana
        // „nieparzyste/parzyste” bez dodawania terminów pokazuje tę opcję bez zakresu od–do; zostaje bez dodawania,
        // dopóki użytkownik nie wybierze opcji ponownie.
        var weeksIndex = _weeks switch
        {
            ParityFilter.Odd => 2,
            ParityFilter.Even => 3,
            _ => _fillsGaps ? 1 : 0,
        };
        for (var i = 0; i < WeeksOptions.Count; i++)
        {
            WeeksOptions[i].SetSelectedSilently(i == weeksIndex);
        }

        for (var i = 0; i < LocationOptions.Count; i++)
        {
            LocationOptions[i].SetSelectedSilently(i == (int)_locationKind);
        }

        for (var i = 0; i < RepeatOptions.Count; i++)
        {
            RepeatOptions[i].SetSelectedSilently(i == (int)_repeat);
        }

        UpdateSuggestions();
        Validate();

        // Formularz ustawiany od nowa – odświeżenie wszystkich właściwości naraz.
        OnPropertyChanged(string.Empty);
    }

    private SelectableOption Option(string titleKey, Action onSelected) =>
        new(titleKey, _localization[titleKey], onSelected);

    private static CultureInfo CultureOf(string language) =>
        CultureInfo.GetCultureInfo(language == "en" ? "en-GB" : "pl-PL");
}
