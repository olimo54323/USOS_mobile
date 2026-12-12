using UsosMobile.Core.Auth;
using UsosMobile.Core.Places;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Tests.Auth;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Tests.More;
using UsosMobile.Presentation.Timetable;
using static UsosMobile.Presentation.Tests.Timetable.TimetableTestData;

namespace UsosMobile.Presentation.Tests.Timetable;

public class ActivityFormViewModelTests
{
    // Klucz osoby z profilu FakeUsosDataSource (id 123456).
    private const string Owner = "polsl/123456";

    private static readonly DateOnly Wednesday = new(2026, 12, 9);
    private static readonly DateOnly Thursday = new(2026, 12, 10);

    private readonly FakeLocalizationService _localization = new();
    private readonly FakeNavigationService _navigation = new();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly FakeUsosDataSource _usos = new();
    private readonly FakeCustomTimetableRepository _repository = new();
    private readonly FakePlacesSource _places = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
    private readonly AuthService _auth;
    private readonly ActivityFormViewModel _form;

    public ActivityFormViewModelTests()
    {
        _auth = new AuthService(_tokens, new FakeAuthorizationFlow());
        var userKey = new CurrentUserKey(_auth, _usos, new InMemorySettingsStore());
        var hideRules = new HideRuleService(new FakeHideRuleRepository(), userKey, _auth);
        _form = new ActivityFormViewModel(
            new CustomTimetableService(_repository, userKey, hideRules, _auth),
            new UserCoursesService(_usos, _auth),
            new PlacesCatalogService(new FakePlacesRepository(), _places, _auth, _time),
            _localization,
            _navigation,
            _time);
    }

    private async Task SignInAsync()
    {
        await _tokens.SaveAsync(new UsosSession("polsl", new AccessToken("T", "S")));
        await _auth.InitializeAsync();
    }

    // Wykład z USOS w środę 9.12.2026 10:00–11:30, sala 427 w BU/0022 (jednostka 100, grupa 1).
    private static TimetableActivity UsosLecture() =>
        Activity(Wednesday.ToDateTime(new TimeOnly(10, 0)), Wednesday.ToDateTime(new TimeOnly(11, 30)));

    // Konsultacje co tydzień od środy 9.12.2026 12:00–13:00, tytuł własny.
    private static CustomActivity Consultation() =>
        new(new LocalizedText("Konsultacje", "Konsultacje"), CustomActivityType.Consultation, new RecurrenceRule(RepeatKind.Weekly, Wednesday, new DateOnly(2027, 1, 31)), new TimeOnly(12, 0), new TimeOnly(13, 0))
        {
            Id = 5,
            CreatedAt = DateTimeOffset.UnixEpoch,
        };

    private async Task<CustomActivity> EditConsultationAsync(ActivityOverride? modifiedBy = null)
    {
        await SignInAsync();
        var activity = Consultation();
        _repository.Activities[Owner] = [activity];
        var shown = activity.ToActivity(Wednesday);
        _form.StartEdit(activity, shown, shown, modifiedBy, new CustomTimetable([activity], []), [shown]);
        return activity;
    }

    [Fact]
    public async Task Dodawanie_DomyslneWartosci()
    {
        await SignInAsync();

        _form.StartAdd(Wednesday, CustomTimetable.Empty, []);

        Assert.Equal(ActivityFormMode.Add, _form.Mode);
        Assert.True(_form.IsAddMode);
        Assert.False(_form.CanDelete);
        Assert.Equal("pl:Timetable_FormAddTitle", _form.PageTitle);
        Assert.Equal(new DateTime(2026, 12, 9), _form.Date);
        Assert.Equal((new TimeSpan(8, 0, 0), new TimeSpan(9, 30, 0)), (_form.StartTime, _form.EndTime));
        Assert.Equal(new[] { "pl:Timetable_FormSubjectOther" }, _form.SubjectNames);
        Assert.True(_form.IsOwnTitleVisible);
        Assert.Equal("pl:Timetable_CustomType_Other", _form.TypeNames[_form.SelectedTypeIndex]);
        Assert.True(_form.IsRoom);
        Assert.False(_form.IsUntilVisible);

        // Błędy dopiero po próbie zapisu.
        Assert.False(_form.HasValidationMessage);
    }

    [Fact]
    public async Task Zapis_BezTytulu_KomunikatINicNieZapisane()
    {
        await SignInAsync();
        _form.StartAdd(Wednesday, CustomTimetable.Empty, []);

        await _form.SaveCommand.ExecuteAsync(null);

        Assert.Equal("pl:Timetable_FormErrorTitle", _form.ValidationMessage);
        Assert.False(_repository.Activities.ContainsKey(Owner));
        Assert.Empty(_navigation.Routes);

        _form.OwnTitle = "Spotkanie koła";
        Assert.False(_form.HasValidationMessage);
    }

    [Theory]
    [InlineData(10, 0, 10, 0, "pl:Timetable_FormErrorTime")]
    [InlineData(11, 0, 10, 0, "pl:Timetable_FormErrorTime")]
    public async Task Zapis_KoniecNiePoPoczatku_Komunikat(int startHour, int startMinute, int endHour, int endMinute, string expected)
    {
        await SignInAsync();
        _form.StartAdd(Wednesday, CustomTimetable.Empty, []);
        _form.OwnTitle = "Konsultacje";
        _form.StartTime = new TimeSpan(startHour, startMinute, 0);
        _form.EndTime = new TimeSpan(endHour, endMinute, 0);

        await _form.SaveCommand.ExecuteAsync(null);

        Assert.Equal(expected, _form.ValidationMessage);
        Assert.Empty(_navigation.Routes);
    }

    [Fact]
    public async Task Zapis_PowtarzanieDoDniaPrzedPoczatkiem_Komunikat()
    {
        await SignInAsync();
        _form.StartAdd(Wednesday, CustomTimetable.Empty, []);
        _form.OwnTitle = "Konsultacje";
        _form.RepeatOptions[1].IsSelected = true;
        _form.Until = new DateTime(2026, 12, 1);

        await _form.SaveCommand.ExecuteAsync(null);

        Assert.Equal("pl:Timetable_FormErrorUntil", _form.ValidationMessage);
    }

    [Fact]
    public async Task Zapis_ZdalnieCoTydzien_ZapisaneIPowrot()
    {
        await SignInAsync();
        _form.StartAdd(Wednesday, CustomTimetable.Empty, []);
        _form.OwnTitle = "  Konsultacje z promotorem ";
        _form.SelectedTypeIndex = Array.IndexOf(Enum.GetValues<CustomActivityType>(), CustomActivityType.Consultation);
        _form.LocationOptions[1].IsSelected = true;
        _form.RemoteText = "https://teams.example/spotkanie";
        _form.RepeatOptions[1].IsSelected = true;
        _form.StartTime = new TimeSpan(14, 0, 0);
        _form.EndTime = new TimeSpan(15, 0, 0);
        _form.Note = " pokój 12 ";
        var until = _form.Until;

        Assert.True(_form.IsRemote);
        Assert.True(_form.IsUntilVisible);

        await _form.SaveCommand.ExecuteAsync(null);

        var saved = Assert.Single(_repository.Activities[Owner]);
        Assert.Equal("Konsultacje z promotorem", saved.Title.Get("pl"));
        Assert.Null(saved.CourseId);
        Assert.Equal(CustomActivityType.Consultation, saved.Type);
        Assert.Equal(new RecurrenceRule(RepeatKind.Weekly, Wednesday, DateOnly.FromDateTime(until)), saved.Recurrence);
        Assert.Equal((new TimeOnly(14, 0), new TimeOnly(15, 0)), (saved.StartTime, saved.EndTime));
        Assert.Equal(LocationKind.Remote, saved.Location.Kind);
        Assert.Equal("https://teams.example/spotkanie", saved.Location.Text);
        Assert.Equal("pokój 12", saved.Note);
        Assert.Equal(_time.GetUtcNow(), saved.CreatedAt);
        Assert.Equal(new[] { ".." }, _navigation.Routes);
    }

    [Fact]
    public async Task Zapis_BladBazy_FormularzZostajeZKomunikatem()
    {
        await SignInAsync();
        _form.StartAdd(Wednesday, CustomTimetable.Empty, []);
        _form.OwnTitle = "Konsultacje";
        _repository.SaveError = new IOException("dysk");

        await _form.SaveCommand.ExecuteAsync(null);

        Assert.True(_form.HasError);
        Assert.Empty(_navigation.Routes);
    }

    [Fact]
    public async Task Przedmioty_ZUsos_WyborPrzedmiotuZamiastTytulu()
    {
        await SignInAsync();
        _usos.Courses =
        [
            new UserCourse("RIA-2-ZBD", new LocalizedText("Zaawansowane bazy danych", "Advanced databases"), "2026Z"),
            new UserCourse("RIA-2-OR2", new LocalizedText("Obliczenia równoległe II", "Parallel computing II"), "2026Z"),
        ];
        _form.StartAdd(Wednesday, CustomTimetable.Empty, []);

        await _form.LoadCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "Obliczenia równoległe II", "Zaawansowane bazy danych", "pl:Timetable_FormSubjectOther" }, _form.SubjectNames);
        Assert.Equal(2, _form.SelectedSubjectIndex);

        _form.SelectedSubjectIndex = 1;
        Assert.False(_form.IsOwnTitleVisible);

        await _form.SaveCommand.ExecuteAsync(null);

        var saved = Assert.Single(_repository.Activities[Owner]);
        Assert.Equal("RIA-2-ZBD", saved.CourseId);
        Assert.Equal("Advanced databases", saved.Title.Get("en"));
    }

    [Fact]
    public async Task Przedmioty_BezSieci_ZPlanuTygodnia()
    {
        await SignInAsync();
        _usos.CoursesError = new HttpRequestException("offline");
        _form.StartAdd(Wednesday, CustomTimetable.Empty, [UsosLecture(), UsosLecture()]);

        await _form.LoadCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "Platforma .NET", "pl:Timetable_FormSubjectOther" }, _form.SubjectNames);
    }

    [Fact]
    public async Task Sala_PodpowiedziZKataloguIWybor()
    {
        await SignInAsync();
        _form.StartAdd(Wednesday, CustomTimetable.Empty, []);
        _form.OwnTitle = "Konsultacje";

        await _form.LoadCommand.ExecuteAsync(null);

        Assert.True(_form.HasFaculties);
        Assert.Equal(new[] { "pl:Timetable_FormAllFaculties", "Wydział Automatyki" }, _form.FacultyNames);

        _form.RoomQuery = "33";
        Assert.Equal(new[] { "334, Budynek AEI (BU/0022)", "335, Budynek AEI (BU/0022)" }, _form.Suggestions.Select(s => s.Text));

        _form.SelectedFacultyIndex = 1;
        Assert.Equal(2, _form.Suggestions.Count);

        _form.PickRoomCommand.Execute(_form.Suggestions[0]);
        Assert.Equal("334, Budynek AEI (BU/0022)", _form.RoomQuery);
        Assert.False(_form.HasSuggestions);

        await _form.SaveCommand.ExecuteAsync(null);

        var location = Assert.Single(_repository.Activities[Owner]).Location;
        Assert.Equal((LocationKind.Room, "1", "334", "BU/0022"), (location.Kind, location.RoomId, location.RoomNumber, location.BuildingId));
    }

    [Fact]
    public async Task Sala_BezKatalogu_PodpowiedziZPlanuIWpisReczny()
    {
        await SignInAsync();
        _places.Error = new HttpRequestException("offline");
        _form.StartAdd(Wednesday, CustomTimetable.Empty, [UsosLecture()]);
        _form.OwnTitle = "Konsultacje";

        await _form.LoadCommand.ExecuteAsync(null);

        Assert.False(_form.HasFaculties);
        _form.RoomQuery = "42";
        Assert.Equal("427, BU/0022", Assert.Single(_form.Suggestions).Text);

        // Sala spoza listy – zapisana jako wpisany numer.
        _form.RoomQuery = "Aula A";
        Assert.False(_form.HasSuggestions);

        await _form.SaveCommand.ExecuteAsync(null);

        var location = Assert.Single(_repository.Activities[Owner]).Location;
        Assert.Equal((LocationKind.Room, "Aula A", (string?)null), (location.Kind, location.RoomNumber, location.BuildingId));
    }

    [Fact]
    public async Task Modyfikuj_DaneZUsosIPrzyciski()
    {
        await SignInAsync();
        var lecture = UsosLecture() with { Note = "Kartkówka" };

        _form.StartModify(lecture, lecture, null, CustomTimetable.Empty, [lecture]);

        Assert.Equal(ActivityFormMode.ModifyUsos, _form.Mode);
        Assert.Equal("pl:Timetable_FormModifyTitle", _form.PageTitle);
        Assert.True(_form.IsSubjectFixed);
        Assert.Equal("Platforma .NET", _form.FixedTitle);
        Assert.False(_form.CanChooseRepeat);
        Assert.True(_form.IsApplyMode);
        Assert.True(_form.CanApplyToAll);
        Assert.False(_form.CanDelete);
        Assert.Equal("427, BU/0022", _form.RoomQuery);
        Assert.Equal("Kartkówka", _form.Note);
        Assert.Equal((new TimeSpan(10, 0, 0), new TimeSpan(11, 30, 0)), (_form.StartTime, _form.EndTime));
    }

    [Fact]
    public async Task Modyfikuj_DlaTego_InnyDzienIInnaSala()
    {
        await SignInAsync();
        var lecture = UsosLecture();
        _form.StartModify(lecture, lecture, null, CustomTimetable.Empty, [lecture]);
        _form.Date = Thursday.ToDateTime(TimeOnly.MinValue);
        _form.LocationOptions[2].IsSelected = true;
        _form.OtherText = "Hala sportowa";

        await _form.ApplyOneCommand.ExecuteAsync(null);

        var change = Assert.Single(_repository.Overrides[Owner]);
        Assert.Equal(OverrideScope.Occurrence, change.Scope);
        Assert.Equal(lecture.Start, change.Original.Start);
        Assert.Equal(Thursday.ToDateTime(new TimeOnly(10, 0)), change.Replacement!.Start);
        Assert.Equal((LocationKind.Other, "Hala sportowa"), (change.Replacement.LocationKind, change.Replacement.LocationText));
        Assert.Null(change.Replacement.RoomNumber);
        Assert.Equal(new[] { ".." }, _navigation.Routes);
    }

    [Fact]
    public async Task Modyfikuj_DlaWszystkich_InnyDzien_Komunikat()
    {
        await SignInAsync();
        var lecture = UsosLecture();
        _form.StartModify(lecture, lecture, null, CustomTimetable.Empty, [lecture]);
        _form.Date = Thursday.ToDateTime(TimeOnly.MinValue);

        await _form.ApplyAllCommand.ExecuteAsync(null);

        Assert.Equal("pl:Timetable_FormErrorDayForAll", _form.ValidationMessage);
        Assert.False(_repository.Overrides.ContainsKey(Owner));
        Assert.Empty(_navigation.Routes);
    }

    [Fact]
    public async Task Modyfikuj_DlaWszystkich_UsuwaZmianeTegoTerminu()
    {
        await SignInAsync();
        var lecture = UsosLecture();
        var single = ActivityOverride.ForOccurrence(lecture, lecture with { Note = "Tylko dziś" }) with { Id = 9 };
        _repository.Overrides[Owner] = [single];
        var shown = single.Apply(lecture);
        _form.StartModify(shown, lecture, single, new CustomTimetable([], [single]), [shown]);
        _form.EndTime = new TimeSpan(12, 0, 0);

        await _form.ApplyAllCommand.ExecuteAsync(null);

        var change = Assert.Single(_repository.Overrides[Owner]);
        Assert.Equal(OverrideScope.Group, change.Scope);
        Assert.Equal(new TimeOnly(12, 0), change.EndTime);
        Assert.Equal("Tylko dziś", change.Note);
    }

    [Fact]
    public async Task Modyfikuj_DlaWszystkich_CoDwaTygodnieParzyste()
    {
        await SignInAsync();
        var lecture = UsosLecture();
        _form.StartModify(lecture, lecture, null, CustomTimetable.Empty, [lecture]);

        Assert.True(_form.CanChooseWeeks);
        Assert.False(_form.CanChooseRepeat);
        Assert.True(_form.WeeksOptions[0].IsSelected);
        Assert.False(_form.IsFillRangeVisible);

        _form.WeeksOptions[3].IsSelected = true;
        await _form.ApplyAllCommand.ExecuteAsync(null);

        var change = Assert.Single(_repository.Overrides[Owner]);
        Assert.Equal(ParityFilter.Even, change.Weeks);
        Assert.True(change.FillsGaps);
        Assert.Equal(Wednesday, change.FillFrom);
        Assert.Equal(SemesterCalendar.For(Wednesday).LastDay, change.FillUntil);
    }

    [Fact]
    public async Task Modyfikuj_DlaWszystkich_JakWUsos_BezDodawaniaTerminow()
    {
        await SignInAsync();
        var lecture = UsosLecture();
        _form.StartModify(lecture, lecture, null, CustomTimetable.Empty, [lecture]);

        await _form.ApplyAllCommand.ExecuteAsync(null);

        var change = Assert.Single(_repository.Overrides[Owner]);
        Assert.Equal(ParityFilter.Any, change.Weeks);
        Assert.False(change.FillsGaps);
        Assert.Null(change.FillFrom);
        Assert.Null(change.FillUntil);
    }

    [Fact]
    public async Task Modyfikuj_CoTydzien_ZakresOdDoDodawanychTerminow()
    {
        await SignInAsync();
        var lecture = UsosLecture();
        _form.StartModify(lecture, lecture, null, CustomTimetable.Empty, [lecture]);

        _form.WeeksOptions[1].IsSelected = true;

        Assert.True(_form.IsFillRangeVisible);
        Assert.Equal(Wednesday.ToDateTime(TimeOnly.MinValue), _form.GapsFrom);

        _form.GapsFrom = new DateTime(2026, 12, 16);
        _form.Until = new DateTime(2026, 12, 2);
        await _form.ApplyAllCommand.ExecuteAsync(null);

        // Koniec przed początkiem – błąd, nic nie zapisane.
        Assert.False(_repository.Overrides.TryGetValue(Owner, out var saved) && saved.Count > 0);
        Assert.Equal("pl:Timetable_FormErrorUntil", _form.ValidationMessage);

        _form.Until = new DateTime(2027, 1, 20);
        await _form.ApplyAllCommand.ExecuteAsync(null);

        var change = Assert.Single(_repository.Overrides[Owner]);
        Assert.Equal(ParityFilter.Any, change.Weeks);
        Assert.True(change.FillsGaps);
        Assert.Equal(new DateOnly(2026, 12, 16), change.FillFrom);
        Assert.Equal(new DateOnly(2027, 1, 20), change.FillUntil);
    }

    [Fact]
    public async Task Modyfikuj_ZapisaneTygodnie_ZaznaczonePrzyPonownymOtwarciu()
    {
        await SignInAsync();
        var lecture = UsosLecture();
        var group = ActivityOverride.ForGroup(lecture, new TimeOnly(10, 0), new TimeOnly(11, 30), ActivityLocation.None, null) with
        {
            Id = 4,
            Weeks = ParityFilter.Odd,
        };

        _form.StartModify(group.Apply(lecture), lecture, group, new CustomTimetable([], [group]), []);

        Assert.True(_form.WeeksOptions[2].IsSelected);
        Assert.False(_form.WeeksOptions[0].IsSelected);

        // Następny formularz zaczyna od „jak w USOS”.
        _form.StartModify(lecture, lecture, null, CustomTimetable.Empty, []);
        Assert.True(_form.WeeksOptions[0].IsSelected);
    }

    [Fact]
    public async Task Sala_WybranaZListy_KartaIZmien()
    {
        await SignInAsync();
        _form.StartAdd(Wednesday, CustomTimetable.Empty, [UsosLecture()]);
        _form.RoomQuery = "42";

        Assert.True(_form.IsRoomEntryVisible);
        Assert.False(_form.HasSelectedRoom);

        _form.PickRoomCommand.Execute(_form.Suggestions[0]);

        Assert.True(_form.HasSelectedRoom);
        Assert.False(_form.IsRoomEntryVisible);
        Assert.Equal("427, BU/0022", _form.SelectedRoomText);

        _form.ChangeRoomCommand.Execute(null);

        Assert.False(_form.HasSelectedRoom);
        Assert.True(_form.IsRoomEntryVisible);
        Assert.Equal("427", _form.RoomQuery);
        Assert.Equal("427, BU/0022", Assert.Single(_form.Suggestions).Text);
    }

    [Fact]
    public async Task Modyfikuj_ZajeciaBezGrupy_TylkoDlaTego()
    {
        await SignInAsync();
        var meeting = UsosLecture() with { Kind = ActivityKind.Meeting, UnitId = null, GroupNumber = null };

        _form.StartModify(meeting, meeting, null, CustomTimetable.Empty, []);

        Assert.False(_form.CanApplyToAll);
        await _form.ApplyAllCommand.ExecuteAsync(null);
        Assert.False(_repository.Overrides.ContainsKey(Owner));
    }

    [Fact]
    public async Task Edytuj_DlaWszystkich_ZmieniaZajeciaWlasne()
    {
        await EditConsultationAsync();

        Assert.Equal(ActivityFormMode.EditCustom, _form.Mode);
        Assert.True(_form.CanApplyToAll);
        Assert.True(_form.CanDelete);
        Assert.Equal("Konsultacje", _form.OwnTitle);
        Assert.True(_form.RepeatOptions[1].IsSelected);
        Assert.Equal(new DateTime(2027, 1, 31), _form.Until);

        _form.OwnTitle = "Konsultacje z promotorem";
        await _form.ApplyAllCommand.ExecuteAsync(null);

        var saved = Assert.Single(_repository.Activities[Owner]);
        Assert.Equal(5, saved.Id);
        Assert.Equal("Konsultacje z promotorem", saved.Title.Get("pl"));
        Assert.Equal(Wednesday, saved.Recurrence.First);
        Assert.Equal(DateTimeOffset.UnixEpoch, saved.CreatedAt);
    }

    [Fact]
    public async Task Edytuj_DlaWszystkich_InnyDzien_SeriaOdNowegoDnia()
    {
        await EditConsultationAsync();
        _form.Date = Thursday.ToDateTime(TimeOnly.MinValue);

        await _form.ApplyAllCommand.ExecuteAsync(null);

        Assert.Equal(Thursday, Assert.Single(_repository.Activities[Owner]).Recurrence.First);
    }

    [Fact]
    public async Task Edytuj_DlaTego_ZmianaTerminuZajecWlasnych()
    {
        await EditConsultationAsync();
        _form.StartTime = new TimeSpan(12, 30, 0);
        _form.EndTime = new TimeSpan(13, 30, 0);

        await _form.ApplyOneCommand.ExecuteAsync(null);

        var change = Assert.Single(_repository.Overrides[Owner]);
        Assert.Equal((OverrideScope.Occurrence, (long?)5), (change.Scope, change.CustomActivityId));
        Assert.Equal(Wednesday.ToDateTime(new TimeOnly(12, 30)), change.Replacement!.Start);
        Assert.Equal(new TimeOnly(12, 0), Assert.Single(_repository.Activities[Owner]).StartTime);
    }

    [Fact]
    public async Task Usun_PoPotwierdzeniu()
    {
        await EditConsultationAsync();

        _navigation.ConfirmAnswer = false;
        await _form.DeleteCommand.ExecuteAsync(null);
        Assert.Single(_repository.Activities[Owner]);
        Assert.Empty(_navigation.Routes);

        _navigation.ConfirmAnswer = true;
        await _form.DeleteCommand.ExecuteAsync(null);

        Assert.Equal(2, _navigation.Confirmations.Count);
        Assert.Empty(_repository.Activities[Owner]);
        Assert.Equal(new[] { ".." }, _navigation.Routes);
    }

    [Fact]
    public async Task Anuluj_PowrotBezZapisu()
    {
        await EditConsultationAsync();
        _form.OwnTitle = "Zmienione";

        await _form.CancelCommand.ExecuteAsync(null);

        Assert.Equal("Konsultacje", Assert.Single(_repository.Activities[Owner]).Title.Get("pl"));
        Assert.Equal(new[] { ".." }, _navigation.Routes);
    }
}
