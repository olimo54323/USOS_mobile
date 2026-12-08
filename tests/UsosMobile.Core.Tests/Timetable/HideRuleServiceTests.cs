using UsosMobile.Core.Auth;
using UsosMobile.Core.Settings;
using UsosMobile.Core.Tests.Auth;
using UsosMobile.Core.Tests.Settings;
using UsosMobile.Core.Timetable;
using static UsosMobile.Core.Tests.Timetable.HideTestData;

namespace UsosMobile.Core.Tests.Timetable;

// Klucz osoby (CurrentUserKey) i reguły zalogowanej osoby (HideRuleService) – bez bazy i sieci.
public class HideRuleServiceTests
{
    private readonly InMemoryTokenStore _tokens = new();
    private readonly InMemorySettingsStore _settings = new();
    private readonly ProfileUsosDataSource _usos = new();
    private readonly InMemoryHideRuleRepository _repository = new();
    private readonly AuthService _auth;
    private readonly CurrentUserKey _userKey;
    private readonly HideRuleService _service;

    public HideRuleServiceTests()
    {
        _auth = new AuthService(_tokens, new FakeAuthorizationFlow());
        _userKey = new CurrentUserKey(_auth, _usos, _settings);
        _service = new HideRuleService(_repository, _userKey, _auth);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task SignInAsync(string university = "polsl")
    {
        _tokens.Stored = new UsosSession(university, new AccessToken("T", "S"));
        await _auth.InitializeAsync();
    }

    [Fact]
    public async Task Klucz_BezSesji_Null()
    {
        await _auth.InitializeAsync();

        Assert.Null(await _userKey.GetAsync(Ct));
        Assert.Equal(0, _usos.Calls);
    }

    [Fact]
    public async Task Klucz_PobieranyRaz_IZapamietany()
    {
        await SignInAsync();

        Assert.Equal("polsl/1001", await _userKey.GetAsync(Ct));
        Assert.Equal("polsl/1001", await _userKey.GetAsync(Ct));

        Assert.Equal(1, _usos.Calls);
        Assert.Equal("polsl/1001", _settings.Values[SettingsKeys.UserKey]);
    }

    [Fact]
    public async Task Klucz_ZapamietanyPoRestarcie_BezSieci()
    {
        _settings.Values[SettingsKeys.UserKey] = "polsl/777";
        _usos.Error = new HttpRequestException("Brak sieci");
        await SignInAsync();

        Assert.Equal("polsl/777", await _userKey.GetAsync(Ct));
    }

    [Fact]
    public async Task Klucz_ZapamietanyDlaInnejUczelni_PobieranyOdNowa()
    {
        _settings.Values[SettingsKeys.UserKey] = "uw/777";
        await SignInAsync();

        Assert.Equal("polsl/1001", await _userKey.GetAsync(Ct));
    }

    [Fact]
    public async Task Klucz_RownoczesnePytania_JednoPobranie()
    {
        await SignInAsync();
        _usos.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var first = _userKey.GetAsync(Ct);
        var second = _userKey.GetAsync(Ct);
        _usos.Gate.SetResult();

        Assert.Equal(new[] { "polsl/1001", "polsl/1001" }, await Task.WhenAll(first, second));
        Assert.Equal(1, _usos.Calls);
    }

    [Fact]
    public async Task Wylogowanie_ZapominaKlucz_RegulyZostajaWBazie()
    {
        await SignInAsync();
        await _service.AddAsync(HideRule.For(Class(), HideTarget.Course), Ct);

        await _auth.SignOutAsync();

        Assert.Equal("", _settings.Values[SettingsKeys.UserKey]);
        Assert.Empty(await _service.GetAsync(Ct));
        Assert.Single(_repository.Rules["polsl/1001"]);

        // Ta sama osoba po ponownym zalogowaniu widzi swoje reguły; inna – nie.
        await SignInAsync();
        Assert.Single(await _service.GetAsync(Ct));

        await _auth.SignOutAsync();
        _usos.UserId = "2002";
        await SignInAsync();
        Assert.Empty(await _service.GetAsync(Ct));
    }

    [Fact]
    public async Task Reguly_WczytaneRaz_DodanieIUsuniecie_Zdarzenie()
    {
        await SignInAsync();
        var changes = 0;
        _service.Changed += (_, _) => changes++;

        Assert.Empty(await _service.GetAsync(Ct));
        var saved = await _service.AddAsync(HideRule.For(Class(), HideTarget.Course), Ct);
        Assert.Equal(saved, Assert.Single(await _service.GetAsync(Ct)));

        await _service.RemoveAsync(saved, Ct);

        Assert.Empty(await _service.GetAsync(Ct));
        Assert.Equal(1, _repository.GetCount);
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task Dodanie_BezSesji_Wyjatek()
    {
        await _auth.InitializeAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.AddAsync(HideRule.For(Class(), HideTarget.Course), Ct));
    }
}
