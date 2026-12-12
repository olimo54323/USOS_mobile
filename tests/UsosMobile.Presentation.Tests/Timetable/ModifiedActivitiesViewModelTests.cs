using System.Globalization;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Tests.Auth;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Tests.More;
using UsosMobile.Presentation.Timetable;
using static UsosMobile.Presentation.Tests.Timetable.TimetableTestData;

namespace UsosMobile.Presentation.Tests.Timetable;

public class ModifiedActivitiesViewModelTests
{
    private static readonly CultureInfo Polish = CultureInfo.GetCultureInfo("pl-PL");

    // Wykład w środę 7.10.2026 10:00–11:30, gr. 1, sala 427 w BU/0022.
    private static readonly TimetableActivity Lecture = At(2026, 10, 7, 10, 0, 11, 30);

    private readonly FakeLocalizationService _localization = new();
    private readonly FakeCustomTimetableRepository _repository = new();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly AuthService _auth;
    private readonly CustomTimetableService _custom;

    public ModifiedActivitiesViewModelTests()
    {
        _auth = new AuthService(_tokens, new FakeAuthorizationFlow());
        var userKey = new CurrentUserKey(_auth, new FakeUsosDataSource(), new InMemorySettingsStore());
        _custom = new CustomTimetableService(_repository, userKey, new HideRuleService(new FakeHideRuleRepository(), userKey, _auth), _auth);

        foreach (var (key, text) in new Dictionary<string, string>
        {
            ["Timetable_Group"] = "gr. {0}",
            ["Timetable_Building"] = "bud. {0}",
            ["Timetable_ModifiedAll"] = "wszystkie terminy: {0}",
            ["Timetable_ModifiedOccurrence"] = "termin {0} → {1}",
            ["Timetable_ModifiedRemoved"] = "termin {0} usunięty",
            ["Timetable_HideParity_Even"] = "tylko tygodnie parzyste",
            ["Timetable_ModifiedWeekly"] = "co tydzień",
            ["Timetable_HideWhen_FromTo"] = "od {0} do {1}",
        })
        {
            _localization.Texts[key] = text;
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ModifiedActivitiesViewModel New() => new(_custom, _localization);

    private async Task SignInAsync()
    {
        await _tokens.SaveAsync(new UsosSession("polsl", new AccessToken("T", "S")));
        await _auth.InitializeAsync();
    }

    private static ActivityOverride GroupChange() =>
        ActivityOverride.ForGroup(Lecture, new TimeOnly(12, 0), new TimeOnly(13, 30), new ActivityLocation(LocationKind.Room) { RoomNumber = "334" }, null)
            with { Weeks = ParityFilter.Even };

    private static ActivityOverride MovedOccurrence() =>
        ActivityOverride.ForOccurrence(Lecture, Lecture with { Start = new DateTime(2026, 10, 8, 12, 0, 0), End = new DateTime(2026, 10, 8, 13, 30, 0) });

    [Fact]
    public void Opis_ZmianaGrupy_GodzinyMiejsceTygodnie()
    {
        Assert.Equal(
            "Platforma .NET (WYK, gr. 1) – wszystkie terminy: 12:00–13:30, 334, tylko tygodnie parzyste",
            ModifiedActivitiesViewModel.Describe(GroupChange(), _localization));
    }

    [Fact]
    public void Opis_DodawanieBrakujacychTerminow_CoTydzienIZakres()
    {
        var change = GroupChange() with
        {
            Weeks = ParityFilter.Any,
            FillsGaps = true,
            FillFrom = new DateOnly(2026, 10, 7),
            FillUntil = new DateOnly(2027, 1, 31),
        };
        var range = $"od {new DateOnly(2026, 10, 7).ToString("d MMM", Polish)} do {new DateOnly(2027, 1, 31).ToString("d MMM", Polish)}";

        Assert.Equal(
            $"Platforma .NET (WYK, gr. 1) – wszystkie terminy: 12:00–13:30, 334, co tydzień, {range}",
            ModifiedActivitiesViewModel.Describe(change, _localization));
    }

    [Fact]
    public void Opis_PrzeniesionyTermin_PrzedIPo()
    {
        var before = Lecture.Start.ToString("d MMM, H:mm", Polish);
        var after = new DateTime(2026, 10, 8).ToString("d MMM", Polish) + ", 12:00–13:30, 427, bud. BU/0022";

        Assert.Equal(
            $"Platforma .NET (WYK, gr. 1) – termin {before} → {after}",
            ModifiedActivitiesViewModel.Describe(MovedOccurrence(), _localization));
    }

    [Fact]
    public void Opis_UsunietyTermin()
    {
        var removed = new ActivityOverride(OverrideScope.Occurrence, Lecture);

        Assert.Equal(
            $"Platforma .NET (WYK, gr. 1) – termin {Lecture.Start.ToString("d MMM, H:mm", Polish)} usunięty",
            ModifiedActivitiesViewModel.Describe(removed, _localization));
    }

    [Fact]
    public async Task Wczytanie_ZmianyWKolejnosciZajec()
    {
        await SignInAsync();
        var earlier = ActivityOverride.ForOccurrence(
            At(2026, 10, 5, 8, 0, 9, 30),
            At(2026, 10, 5, 8, 0, 9, 30) with { Note = "przyniesc laptop" });
        await _custom.SaveOverrideAsync(GroupChange(), Ct);
        await _custom.SaveOverrideAsync(earlier, Ct);
        var vm = New();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Equal(2, vm.Items.Count);
        Assert.Equal(new DateTime(2026, 10, 5, 8, 0, 0), vm.Items[0].Change.Original.Start);
        Assert.Equal(OverrideScope.Group, vm.Items[1].Change.Scope);
        Assert.All(vm.Items, item => Assert.False(item.IsUserAdded));
        Assert.False(vm.IsEmpty);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task Wczytanie_BezZmian_PustaLista()
    {
        await SignInAsync();
        var vm = New();

        Assert.False(vm.IsEmpty);
        await vm.LoadCommand.ExecuteAsync(null);

        Assert.True(vm.IsEmpty);
        Assert.Equal("pl:Timetable_ModifiedEmpty", vm.EmptyMessage);
    }

    [Fact]
    public async Task ZmianaZajecWlasnych_ZnacznikDodanePrzezCiebie()
    {
        await SignInAsync();
        var custom = await _custom.SaveActivityAsync(
            new CustomActivity(new LocalizedText("Konsultacje", "Consultations"), CustomActivityType.Consultation,
                new RecurrenceRule(RepeatKind.Weekly, new DateOnly(2026, 10, 7), null), new TimeOnly(12, 0), new TimeOnly(13, 0)), Ct);
        var occurrence = custom.ToActivity(new DateOnly(2026, 10, 14));
        await _custom.SaveOverrideAsync(ActivityOverride.ForOccurrence(occurrence, occurrence with { Note = "inna sala" }), Ct);
        var vm = New();

        await vm.LoadCommand.ExecuteAsync(null);

        var item = Assert.Single(vm.Items);
        Assert.True(item.IsUserAdded);
        Assert.Equal("pl:Timetable_UserAdded", item.UserAddedText);
    }

    [Fact]
    public async Task Przywroc_UsuwaZmianeZListyIZPlanu()
    {
        await SignInAsync();
        await _custom.SaveOverrideAsync(GroupChange(), Ct);
        await _custom.SaveOverrideAsync(MovedOccurrence(), Ct);
        var vm = New();
        await vm.LoadCommand.ExecuteAsync(null);
        var group = vm.Items.Single(i => i.Change.Scope == OverrideScope.Group);

        await vm.RestoreCommand.ExecuteAsync(group);

        var left = Assert.Single(vm.Items);
        Assert.Equal(OverrideScope.Occurrence, left.Change.Scope);
        Assert.Equal(OverrideScope.Occurrence, Assert.Single((await _custom.GetAsync(Ct)).Overrides).Scope);
    }

    [Fact]
    public async Task Przywroc_Null_BezZmian()
    {
        await SignInAsync();
        await _custom.SaveOverrideAsync(GroupChange(), Ct);
        var vm = New();
        await vm.LoadCommand.ExecuteAsync(null);

        await vm.RestoreCommand.ExecuteAsync(null);

        Assert.Single(vm.Items);
    }
}
