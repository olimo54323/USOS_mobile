using UsosMobile.Core.Auth;
using UsosMobile.Core.Places;
using UsosMobile.Core.Tests.Auth;
using UsosMobile.Core.Tests.Settings;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using static UsosMobile.Core.Tests.Timetable.CustomTestData;
using static UsosMobile.Core.Tests.Timetable.HideTestData;

namespace UsosMobile.Core.Tests.Timetable;

// Zajęcia własne i zmiany osoby (CustomTimetableService), przedmioty (UserCoursesService) i katalog sal
// (PlacesCatalogService) – bez bazy i sieci.
public class CustomTimetableServiceTests
{
    private const string Owner = "polsl/1001";

    private readonly InMemoryTokenStore _tokens = new();
    private readonly ProfileUsosDataSource _usos = new();
    private readonly InMemoryCustomTimetableRepository _repository = new();
    private readonly InMemoryHideRuleRepository _hideRepository = new();
    private readonly AuthService _auth;
    private readonly HideRuleService _hideRules;
    private readonly CustomTimetableService _service;

    public CustomTimetableServiceTests()
    {
        _auth = new AuthService(_tokens, new FakeAuthorizationFlow());
        var userKey = new CurrentUserKey(_auth, _usos, new InMemorySettingsStore());
        _hideRules = new HideRuleService(_hideRepository, userKey, _auth);
        _service = new CustomTimetableService(_repository, userKey, _hideRules, _auth);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task SignInAsync()
    {
        _tokens.Stored = new UsosSession("polsl", new AccessToken("T", "S"));
        await _auth.InitializeAsync();
    }

    [Fact]
    public async Task BezSesji_PustyStan_ZapisWymagaLogowania()
    {
        await _auth.InitializeAsync();

        Assert.Same(CustomTimetable.Empty, await _service.GetAsync(Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.SaveActivityAsync(Consultation(id: 0), Ct));
    }

    [Fact]
    public async Task Zapis_ZIdentyfikatorem_WPamieci_IZdarzenie()
    {
        await SignInAsync();
        var changed = 0;
        _service.Changed += (_, _) => changed++;

        var saved = await _service.SaveActivityAsync(Consultation(id: 0), Ct);
        var edited = await _service.SaveActivityAsync(saved with { Note = "sala zmieniona" }, Ct);
        var state = await _service.GetAsync(Ct);

        Assert.NotEqual(0, saved.Id);
        Assert.Equal("sala zmieniona", Assert.Single(state.Activities).Note);
        Assert.Equal(edited, _repository.Activities[Owner].Single());
        Assert.Equal(2, changed);
        Assert.Equal(1, _repository.GetCount);
    }

    [Fact]
    public async Task UsuniecieZajec_UsuwaZmianyIRegulyUkrycia()
    {
        await SignInAsync();
        var activity = await _service.SaveActivityAsync(Consultation(RepeatKind.Weekly, id: 0), Ct);
        var occurrence = activity.ToActivity(Wednesday);
        await _service.SaveOverrideAsync(ActivityOverride.ForOccurrence(occurrence, occurrence with { Note = "x" }), Ct);
        await _service.SaveOverrideAsync(ActivityOverride.ForGroup(Class(), new TimeOnly(8, 0), new TimeOnly(9, 0), ActivityLocation.None, null), Ct);
        await _hideRules.AddAsync(HideRule.For(occurrence, HideTarget.Custom), Ct);
        await _hideRules.AddAsync(HideRule.For(Class(), HideTarget.Course), Ct);

        await _service.RemoveActivityAsync(activity.Id, Ct);

        var state = await _service.GetAsync(Ct);
        Assert.Empty(state.Activities);
        Assert.Equal(OverrideScope.Group, Assert.Single(state.Overrides).Scope);
        Assert.Equal(HideTarget.Course, Assert.Single(await _hideRules.GetAsync(Ct)).Target);
    }

    [Fact]
    public async Task ZmianaTerminu_ZapisNadpisanieIUsuniecie()
    {
        await SignInAsync();
        var original = Class();
        var saved = await _service.SaveOverrideAsync(ActivityOverride.ForOccurrence(original, original with { Note = "a" }), Ct);

        await _service.SaveOverrideAsync(saved with { Replacement = original with { Note = "b" } }, Ct);
        Assert.Equal("b", Assert.Single((await _service.GetAsync(Ct)).Overrides).Replacement?.Note);

        await _service.RemoveOverrideAsync(saved.Id, Ct);
        Assert.Empty((await _service.GetAsync(Ct)).Overrides);
    }

    [Fact]
    public async Task Wylogowanie_ZapominaStan_DaneZostajaWBazie()
    {
        await SignInAsync();
        await _service.SaveActivityAsync(Consultation(id: 0), Ct);
        var changed = 0;
        _service.Changed += (_, _) => changed++;

        await _auth.SignOutAsync();

        Assert.Equal(1, changed);
        Assert.Same(CustomTimetable.Empty, await _service.GetAsync(Ct));
        Assert.Single(_repository.Activities[Owner]);
    }

    [Fact]
    public async Task Przedmioty_PobieraneRazNaSesje_BladNieZapamietany()
    {
        var courses = new UserCoursesService(_usos, _auth);
        await SignInAsync();
        _usos.CoursesError = new HttpRequestException("brak sieci");

        await Assert.ThrowsAsync<HttpRequestException>(() => courses.GetAsync(Ct));

        _usos.CoursesError = null;
        _usos.Courses = [new UserCourse("OR2", new LocalizedText("Obliczenia równoległe II", "Parallel computing II"), "2026/2027-Z")];
        Assert.Single(await courses.GetAsync(Ct));
        Assert.Single(await courses.GetAsync(Ct));
        Assert.Equal(2, _usos.CoursesCalls);
    }

    [Fact]
    public async Task Przedmioty_BezSesji_PustaLista()
    {
        await _auth.InitializeAsync();

        Assert.Empty(await new UserCoursesService(_usos, _auth).GetAsync(Ct));
        Assert.Equal(0, _usos.CoursesCalls);
    }

    [Fact]
    public async Task KatalogSal_PobieranyGdyBrak_PotemZBazy()
    {
        await SignInAsync();
        var source = new FakePlacesSource();
        var repository = new InMemoryPlacesRepository();
        var time = new FixedTimeProvider(new DateTimeOffset(2026, 12, 8, 8, 0, 0, TimeSpan.Zero));
        var service = new PlacesCatalogService(repository, source, _auth, time);

        Assert.Null(await service.GetAsync(Ct));
        var catalog = await service.RefreshIfStaleAsync(Ct);

        Assert.NotNull(catalog);
        Assert.Equal(new[] { "faculties", "buildings:RAU", "rooms:BU/0022" }, source.Calls);
        Assert.Equal(new[] { "334", "427" }, catalog.Rooms.Select(r => r.Number));
        Assert.Equal(new[] { "RAU" }, Assert.Single(catalog.Buildings).FacultyIds);
        Assert.Same(catalog, repository.Catalogs["polsl"]);

        time.Now = time.Now.AddDays(10);
        Assert.Same(catalog, await service.RefreshIfStaleAsync(Ct));
        Assert.Equal(3, source.Calls.Count);

        time.Now = time.Now.AddDays(30);
        await service.RefreshIfStaleAsync(Ct);
        Assert.Equal(6, source.Calls.Count);
    }

    [Fact]
    public async Task KatalogSal_BezWydzialow_WszystkieBudynki()
    {
        await SignInAsync();
        var source = new FakePlacesSource();
        source.Faculties.Clear();
        var service = new PlacesCatalogService(new InMemoryPlacesRepository(), source, _auth);

        var catalog = await service.RefreshIfStaleAsync(Ct);

        Assert.Equal(new[] { "faculties", "buildings:", "rooms:BU/0099" }, source.Calls);
        Assert.Equal("101", Assert.Single(catalog!.Rooms).Number);
    }

    [Fact]
    public void KatalogSal_Wyszukiwanie()
    {
        var catalog = new PlacesCatalog(
            [new Faculty("RAU", new LocalizedText("Wydział Automatyki", ""))],
            [
                new Building("BU/0022", new LocalizedText("Budynek AEI", "AEI building"), ["RAU"]),
                new Building("BU/0099", new LocalizedText("Budynek X", "Building X"), []),
            ],
            [new Room("1", "334", "BU/0022", 60), new Room("2", "33", "BU/0022", 20), new Room("3", "334", "BU/0099", null)],
            DateTimeOffset.UnixEpoch);

        Assert.Equal(new[] { "33", "334", "334" }, catalog.Search(null, "33", "pl", 10).Select(c => c.Room.Number));
        Assert.Equal("BU/0022", Assert.Single(catalog.Search(null, "334", "pl", 1)).Building.Id);
        Assert.Equal(new[] { "BU/0022", "BU/0022" }, catalog.Search("RAU", "3", "pl", 10).Select(c => c.Building.Id));
        Assert.Equal(new[] { "BU/0022", "BU/0022" }, catalog.Search(null, "aei", "en", 10).Select(c => c.Building.Id));
        Assert.True(catalog.IsStale(DateTimeOffset.UnixEpoch.AddDays(31)));
        Assert.False(catalog.IsStale(DateTimeOffset.UnixEpoch.AddDays(29)));
    }
}
