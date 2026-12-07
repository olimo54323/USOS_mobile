using UsosMobile.Core.Auth;
using UsosMobile.Core.Settings;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.More;
using UsosMobile.Presentation.Tests.Auth;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Tests.Modularity;
using static UsosMobile.Presentation.Tests.Modularity.FakeModule;

namespace UsosMobile.Presentation.Tests.More;

public class MoreViewModelTests
{
    private static readonly UsosSession Session = new("polsl", new AccessToken("T", "S"));

    private readonly FakeLocalizationService _localization = new();
    private readonly FakeNavigationService _navigation = new();
    private readonly InMemoryTokenStore _store = new();
    private readonly FakeUsosDataSource _data = new();
    private readonly AuthService _auth;

    public MoreViewModelTests()
    {
        _auth = new AuthService(_store, new FakeAuthorizationFlow());
    }

    private MoreViewModel CreateViewModel() =>
        new(new ModuleCatalog(
            [
                new FakeModule("tabs", Tab("tab")),
                new FakeModule("b", MoreEntry("second", order: 20, requiresSignIn: true)),
                new FakeModule("a", MoreEntry("first", order: 10)),
            ]),
            _localization,
            _navigation,
            _auth,
            new FakeUniversityDirectory(),
            _data);

    private async Task SignInAsync()
    {
        await _store.SaveAsync(Session);
        await _auth.InitializeAsync();
    }

    [Fact]
    public void Items_AreMoreEntriesInOrder()
    {
        var vm = CreateViewModel();

        Assert.Equal(new[] { "first", "second" }, vm.Items.Select(i => i.Route));
        Assert.Equal("pl:Key_first", vm.Items[0].Title);
    }

    [Fact]
    public async Task OpenCommand_NavigatesToItemRoute()
    {
        await SignInAsync();
        var vm = CreateViewModel();

        await vm.OpenCommand.ExecuteAsync(vm.Items[1]);

        Assert.Equal(new[] { "second" }, _navigation.Routes);
    }

    [Fact]
    public void LanguageChange_UpdatesItemTitles()
    {
        var vm = CreateViewModel();

        _localization.SetLanguage(AppLanguage.English);

        Assert.Equal("en:Key_first", vm.Items[0].Title);
        Assert.Equal("en:More_Guest", vm.AccountTitle);
    }

    [Fact]
    public void Gosc_Niezalogowany_PozycjeWymagajaceKontaNieaktywne()
    {
        var vm = CreateViewModel();

        Assert.False(vm.IsSignedIn);
        Assert.True(vm.IsGuest);
        Assert.Equal("pl:More_Guest", vm.AccountTitle);
        Assert.True(vm.Items[0].IsEnabled);
        Assert.False(vm.Items[1].IsEnabled);
    }

    [Fact]
    public async Task Gosc_PozycjaWymagajacaKonta_NieOtwieraSie()
    {
        var vm = CreateViewModel();

        await vm.OpenCommand.ExecuteAsync(vm.Items[1]);

        Assert.Empty(_navigation.Routes);
    }

    [Fact]
    public async Task Zalogowany_NazwaUczelniIWszystkoAktywne()
    {
        await SignInAsync();

        var vm = CreateViewModel();

        Assert.True(vm.IsSignedIn);
        Assert.False(vm.IsGuest);
        Assert.Equal("Politechnika Śląska w Gliwicach", vm.AccountTitle);
        Assert.All(vm.Items, i => Assert.True(i.IsEnabled));
    }

    [Fact]
    public async Task ZmianaLogowania_OdswiezaWidok()
    {
        var vm = CreateViewModel();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        await _auth.CompleteSignInAsync(
            new AuthorizationRequest("polsl", "REQ-TOKEN", "REQ-SECRET", FakeAuthorizationFlow.AuthorizeUrl),
            "VERIFIER",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(vm.IsSignedIn);
        Assert.True(vm.Items[1].IsEnabled);
        Assert.Contains(nameof(MoreViewModel.IsSignedIn), changed);
        Assert.Contains(nameof(MoreViewModel.AccountTitle), changed);
    }

    [Fact]
    public async Task Zaloguj_OtwieraEkranLogowania()
    {
        var vm = CreateViewModel();

        await vm.SignInCommand.ExecuteAsync(null);

        Assert.Equal(new[] { AuthRoutes.Login }, _navigation.Routes);
    }

    [Fact]
    public async Task Wyloguj_PoPotwierdzeniu_Wylogowuje()
    {
        await SignInAsync();
        var vm = CreateViewModel();

        await vm.SignOutCommand.ExecuteAsync(null);

        Assert.Equal(("pl:More_SignOutTitle", "pl:More_SignOutQuestion"), Assert.Single(_navigation.Confirmations));
        Assert.False(_auth.IsSignedIn);
        Assert.Null(_store.Stored);
        Assert.True(vm.IsGuest);
    }

    [Fact]
    public async Task Profil_PoPobraniu_ImieNazwiskoNumerAlbumuIUczelnia()
    {
        await SignInAsync();
        var vm = CreateViewModel();

        await vm.LoadProfileCommand.ExecuteAsync(null);

        Assert.Equal("Jan Kowalski", vm.AccountTitle);
        Assert.Equal("pl:More_StudentNumber · Politechnika Śląska w Gliwicach", vm.AccountDetail);
        Assert.True(vm.HasAccountDetail);
    }

    [Fact]
    public async Task Profil_BezNumeruAlbumu_SamaUczelnia()
    {
        _data.Profile = new UserProfile("1", "Anna", "Nowak", null);
        await SignInAsync();
        var vm = CreateViewModel();

        await vm.LoadProfileCommand.ExecuteAsync(null);

        Assert.Equal("Anna Nowak", vm.AccountTitle);
        Assert.Equal("Politechnika Śląska w Gliwicach", vm.AccountDetail);
    }

    [Fact]
    public async Task Profil_Gosc_NieWysylaZapytania()
    {
        var vm = CreateViewModel();

        await vm.LoadProfileCommand.ExecuteAsync(null);

        Assert.Equal(0, _data.CallCount);
        Assert.Equal("pl:More_Guest", vm.AccountTitle);
        Assert.False(vm.HasAccountDetail);
    }

    [Fact]
    public async Task Profil_PobieranyRazNaSesje()
    {
        await SignInAsync();
        var vm = CreateViewModel();

        await vm.LoadProfileCommand.ExecuteAsync(null);
        await vm.LoadProfileCommand.ExecuteAsync(null);

        Assert.Equal(1, _data.CallCount);
    }

    [Fact]
    public async Task Profil_DrugieWywolanieWTrakciePobrania_BezDrugiegoZapytania()
    {
        await SignInAsync();
        var vm = CreateViewModel();
        _data.Pending = new TaskCompletionSource();

        var first = vm.LoadProfileCommand.ExecuteAsync(null);
        var second = vm.LoadProfileCommand.ExecuteAsync(null);
        _data.Pending.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(1, _data.CallCount);
        Assert.Equal("Jan Kowalski", vm.AccountTitle);
    }

    [Fact]
    public async Task Profil_Blad_ZostajeUczelniaAKolejnaProbaPobiera()
    {
        await SignInAsync();
        var vm = CreateViewModel();
        _data.Error = new HttpRequestException("brak sieci");

        await vm.LoadProfileCommand.ExecuteAsync(null);

        Assert.Equal("Politechnika Śląska w Gliwicach", vm.AccountTitle);
        Assert.False(vm.HasAccountDetail);

        _data.Error = null;
        await vm.LoadProfileCommand.ExecuteAsync(null);

        Assert.Equal(2, _data.CallCount);
        Assert.Equal("Jan Kowalski", vm.AccountTitle);
    }

    [Fact]
    public async Task Profil_PoWylogowaniuIPonownymZalogowaniu_PobieranyOdNowa()
    {
        await SignInAsync();
        var vm = CreateViewModel();
        await vm.LoadProfileCommand.ExecuteAsync(null);

        await _auth.SignOutAsync();

        Assert.Equal("pl:More_Guest", vm.AccountTitle);
        Assert.False(vm.HasAccountDetail);

        await _auth.CompleteSignInAsync(
            new AuthorizationRequest("polsl", "REQ-TOKEN", "REQ-SECRET", FakeAuthorizationFlow.AuthorizeUrl),
            "VERIFIER",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("Politechnika Śląska w Gliwicach", vm.AccountTitle);

        await vm.LoadProfileCommand.ExecuteAsync(null);

        Assert.Equal(2, _data.CallCount);
        Assert.Equal("Jan Kowalski", vm.AccountTitle);
    }

    [Fact]
    public async Task Profil_ZmianaJezyka_OdswiezaNumerAlbumu()
    {
        await SignInAsync();
        var vm = CreateViewModel();
        await vm.LoadProfileCommand.ExecuteAsync(null);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _localization.SetLanguage(AppLanguage.English);

        Assert.StartsWith("en:More_StudentNumber", vm.AccountDetail);
        Assert.Contains(nameof(MoreViewModel.AccountDetail), changed);
    }

    [Fact]
    public async Task Wyloguj_BezPotwierdzenia_NicNieRobi()
    {
        await SignInAsync();
        var vm = CreateViewModel();
        _navigation.ConfirmAnswer = false;

        await vm.SignOutCommand.ExecuteAsync(null);

        Assert.True(_auth.IsSignedIn);
        Assert.Equal(Session, _store.Stored);
    }
}
