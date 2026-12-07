using UsosMobile.Core.Auth;
using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Auth;
using UsosMobile.Presentation.Tests.Fakes;

namespace UsosMobile.Presentation.Tests.Auth;

public class LoginViewModelTests
{
    private readonly InMemoryTokenStore _store = new();
    private readonly FakeAuthorizationFlow _flow = new();
    private readonly FakeExternalBrowser _browser = new();
    private readonly InMemorySettingsStore _settings = new();
    private readonly FakeLocalizationService _localization = new();
    private readonly AuthService _auth;

    public LoginViewModelTests()
    {
        _auth = new AuthService(_store, _flow);
    }

    private LoginViewModel CreateViewModel(FakeUniversityDirectory? universities = null) =>
        new(new SignInCoordinator(_auth, _browser), universities ?? new FakeUniversityDirectory(), _settings, _auth, _localization);

    private static Dictionary<string, string> Callback() =>
        new() { ["oauth_token"] = "REQ-TOKEN", ["oauth_verifier"] = "VERIFIER" };

    [Fact]
    public void Uczelnie_DomyslnaZaznaczona()
    {
        var vm = CreateViewModel();

        Assert.Equal(new[] { "polsl", "uw" }, vm.Universities.Select(u => u.Id));
        Assert.Equal("Politechnika Śląska w Gliwicach", vm.Universities[0].Name);
        Assert.Equal("polsl", vm.SelectedUniversityId);
        Assert.Same(vm.Universities[0], vm.SelectedUniversity);
        Assert.True(vm.IsConfigured);
        Assert.False(vm.HasMessage);
    }

    [Fact]
    public void Uczelnie_ZapamietanaZaznaczona()
    {
        _settings.Values[SettingsKeys.University] = "uw";

        Assert.Equal("uw", CreateViewModel().SelectedUniversityId);
    }

    [Fact]
    public void Uczelnie_ZapamietanejJuzNieMa_Domyslna()
    {
        _settings.Values[SettingsKeys.University] = "agh";

        Assert.Equal("polsl", CreateViewModel().SelectedUniversityId);
    }

    [Fact]
    public void WyborUczelni_ZmieniaWybranaIOdswiezaPrzyciski()
    {
        var vm = CreateViewModel();
        var canExecuteChanged = 0;
        vm.SignInCommand.CanExecuteChanged += (_, _) => canExecuteChanged++;

        vm.SelectedUniversity = vm.Universities[1];

        Assert.Equal("uw", vm.SelectedUniversityId);
        Assert.True(vm.SignInCommand.CanExecute(null));
        Assert.True(canExecuteChanged > 0);
    }

    [Fact]
    public void BrakKonfiguracji_KomunikatIPrzyciskiNieaktywne()
    {
        var vm = CreateViewModel(FakeUniversityDirectory.NotConfigured());

        Assert.False(vm.IsConfigured);
        Assert.Equal("pl:Login_NotConfigured", vm.Message);
        Assert.False(vm.SignInCommand.CanExecute(null));
        Assert.False(vm.StartPinCommand.CanExecute(null));
    }

    [Fact]
    public async Task Zaloguj_Sukces_ZapamietujeUczelnieBezKomunikatu()
    {
        _browser.CallbackParameters = Callback();
        var vm = CreateViewModel();
        vm.SelectedUniversity = vm.Universities[1];

        await vm.SignInCommand.ExecuteAsync(null);

        Assert.True(_auth.IsSignedIn);
        Assert.Equal("uw", _settings.Values[SettingsKeys.University]);
        Assert.False(vm.HasMessage);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task Zaloguj_Anulowano_BezKomunikatuIBezZapamietania()
    {
        _browser.CallbackParameters = null;
        var vm = CreateViewModel();

        await vm.SignInCommand.ExecuteAsync(null);

        Assert.False(vm.HasMessage);
        Assert.False(_settings.Values.ContainsKey(SettingsKeys.University));
    }

    [Fact]
    public async Task Zaloguj_Blad_Komunikat()
    {
        _flow.StartError = new HttpRequestException("Brak sieci");
        var vm = CreateViewModel();

        await vm.SignInCommand.ExecuteAsync(null);

        Assert.Equal("pl:Login_Error", vm.Message);
        Assert.False(vm.IsBusy);
        Assert.True(vm.SignInCommand.CanExecute(null));
    }

    [Fact]
    public async Task Zaloguj_WTrakcie_PrzyciskiNieaktywne()
    {
        var browserGate = new TaskCompletionSource<IReadOnlyDictionary<string, string>?>();
        var browser = new BlockingBrowser(browserGate.Task);
        var vm = new LoginViewModel(new SignInCoordinator(_auth, browser), new FakeUniversityDirectory(), _settings, _auth, _localization);

        var running = vm.SignInCommand.ExecuteAsync(null);

        Assert.True(vm.IsBusy);
        Assert.False(vm.SignInCommand.CanExecute(null));
        Assert.False(vm.StartPinCommand.CanExecute(null));

        browserGate.SetResult(null);
        await running;

        Assert.False(vm.IsBusy);
        Assert.True(vm.SignInCommand.CanExecute(null));
    }

    [Fact]
    public async Task Pin_Start_PokazujePolePin()
    {
        var vm = CreateViewModel();

        await vm.StartPinCommand.ExecuteAsync(null);

        Assert.True(vm.IsPinMode);
        Assert.Single(_browser.Opened);
        Assert.False(vm.SignInCommand.CanExecute(null));
        Assert.False(vm.ConfirmPinCommand.CanExecute(null));

        vm.Pin = "12345678";
        Assert.True(vm.ConfirmPinCommand.CanExecute(null));
    }

    [Fact]
    public async Task Pin_Potwierdzenie_LogujeIZamykaPolePin()
    {
        var vm = CreateViewModel();
        await vm.StartPinCommand.ExecuteAsync(null);
        vm.Pin = "12345678";

        await vm.ConfirmPinCommand.ExecuteAsync(null);

        Assert.True(_auth.IsSignedIn);
        Assert.False(vm.IsPinMode);
        Assert.Equal("", vm.Pin);
        Assert.Equal("polsl", _settings.Values[SettingsKeys.University]);
    }

    [Fact]
    public async Task Pin_Blad_KomunikatIPoleZostaje()
    {
        var vm = CreateViewModel();
        await vm.StartPinCommand.ExecuteAsync(null);
        vm.Pin = "0000";
        _flow.CompleteError = new InvalidOperationException("Zły PIN");

        await vm.ConfirmPinCommand.ExecuteAsync(null);

        Assert.Equal("pl:Login_PinError", vm.Message);
        Assert.True(vm.IsPinMode);
        Assert.False(_auth.IsSignedIn);
    }

    [Fact]
    public async Task Pin_BladStartu_KomunikatBezPolaPin()
    {
        _flow.StartError = new HttpRequestException("Brak sieci");
        var vm = CreateViewModel();

        await vm.StartPinCommand.ExecuteAsync(null);

        Assert.Equal("pl:Login_Error", vm.Message);
        Assert.False(vm.IsPinMode);
    }

    [Fact]
    public async Task Pin_Anuluj_ZamykaPolePin()
    {
        var vm = CreateViewModel();
        await vm.StartPinCommand.ExecuteAsync(null);
        vm.Pin = "123";

        vm.CancelPinCommand.Execute(null);

        Assert.False(vm.IsPinMode);
        Assert.Equal("", vm.Pin);
        Assert.True(vm.SignInCommand.CanExecute(null));
    }

    [Fact]
    public async Task WygasniecieSesji_Komunikat()
    {
        var session = new UsosSession("polsl", new AccessToken("T", "S"));
        await _store.SaveAsync(session);
        await _auth.InitializeAsync();
        var vm = CreateViewModel();

        await _auth.HandleUnauthorizedAsync(session);

        Assert.Equal("pl:Login_SessionExpired", vm.Message);
    }

    [Fact]
    public async Task ZmianaJezyka_KomunikatWNowymJezyku()
    {
        _flow.StartError = new HttpRequestException("Brak sieci");
        var vm = CreateViewModel();
        await vm.SignInCommand.ExecuteAsync(null);

        _localization.SetLanguage(AppLanguage.English);

        Assert.Equal("en:Login_Error", vm.Message);
    }

    // Przeglądarka, która czeka, aż test pozwoli jej „wrócić” – do sprawdzenia stanu w trakcie logowania.
    private sealed class BlockingBrowser(Task<IReadOnlyDictionary<string, string>?> result) : IExternalBrowser
    {
        public Task<IReadOnlyDictionary<string, string>?> AuthenticateAsync(Uri url, Uri callbackUrl, CancellationToken cancellationToken) =>
            result;

        public Task OpenAsync(Uri url, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
