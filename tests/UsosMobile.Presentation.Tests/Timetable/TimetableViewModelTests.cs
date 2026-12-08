using UsosMobile.Core.Auth;
using UsosMobile.Core.Settings;
using UsosMobile.Core.Timetable;
using UsosMobile.Presentation.Tests.Auth;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Timetable;
using static UsosMobile.Presentation.Tests.Timetable.TimetableTestData;

namespace UsosMobile.Presentation.Tests.Timetable;

public class TimetableViewModelTests
{
    // „Dziś” = środa 7.10.2026; semestr zimowy 2026/2027 od tygodnia 28.09 – tydzień 5.10 jest drugi.
    private static readonly DateTimeOffset Now = new(2026, 10, 7, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly ThisWeek = new(2026, 10, 5);
    private static readonly DateOnly NextWeek = new(2026, 10, 12);

    private readonly FakeTimetableRepository _repository = new() { Now = Now };
    private readonly FakeLocalizationService _localization = new();
    private readonly InMemorySettingsStore _settings = new();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly ManualTimeProvider _time = new(Now);
    private readonly FakeExternalBrowser _browser = new();
    private readonly AuthService _auth;

    public TimetableViewModelTests()
    {
        _auth = new AuthService(_tokens, new FakeAuthorizationFlow());
    }

    private async Task<TimetableViewModel> CreateAsync()
    {
        await _tokens.SaveAsync(new UsosSession("polsl", new AccessToken("T", "S")));
        await _auth.InitializeAsync();
        return new TimetableViewModel(_repository, _auth, _localization, _settings, _browser, _time);
    }

    private static TimetableActivity Lecture(DateOnly monday, string course = "Platforma .NET") =>
        Activity(monday.AddDays(2).ToDateTime(new TimeOnly(10, 0)), monday.AddDays(2).ToDateTime(new TimeOnly(11, 30)), course: course);

    private static TimetableActivity OddLab(DateOnly monday) =>
        Activity(
            monday.AddDays(3).ToDateTime(new TimeOnly(12, 0)),
            monday.AddDays(3).ToDateTime(new TimeOnly(13, 30)),
            "LAB",
            ActivityFrequency.EveryFortnightOdd);

    [Fact]
    public async Task Start_BiezacyTydzienIDomyslnaParzystosc()
    {
        var vm = await CreateAsync();

        Assert.Equal(ThisWeek, vm.WeekMonday);
        Assert.Equal(new DateOnly(2026, 10, 7), vm.SelectedDay);
        Assert.Equal((2, WeekParity.Even, ParitySource.Default), (vm.WeekNumber, vm.Parity, vm.ParitySource));
        Assert.True(vm.CanChangeParity);
        Assert.False(vm.IsEmpty);
    }

    [Fact]
    public async Task BrakCache_PobieraZUsosIWyprzedzaNastepnyTydzien()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = await CreateAsync();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Single(vm.Items);
        Assert.Single(vm.Layout.Blocks);
        Assert.Equal(new[] { ThisWeek, NextWeek }, _repository.Refreshes);
        Assert.True(_repository.Cached.ContainsKey(NextWeek));
        Assert.False(vm.IsLoading);
        Assert.False(vm.IsOffline);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task SwiezyCache_BezOdswiezaniaTegoTygodnia()
    {
        _repository.Cached[ThisWeek] = new CachedWeek(ThisWeek, Now.AddHours(-1), [Lecture(ThisWeek)]);
        var vm = await CreateAsync();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Single(vm.Items);
        Assert.DoesNotContain(ThisWeek, _repository.Refreshes);
    }

    [Fact]
    public async Task StaryCache_NajpierwPokazanyPotemOdswiezony()
    {
        _repository.Cached[ThisWeek] = new CachedWeek(ThisWeek, Now.AddHours(-7), [Lecture(ThisWeek, "Stary")]);
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek, "Nowy")];
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.RefreshGate = gate;
        var vm = await CreateAsync();

        var load = vm.LoadCommand.ExecuteAsync(null);

        Assert.Equal("Stary", Assert.Single(vm.Items).Title);
        Assert.True(vm.IsLoading);

        gate.SetResult();
        await load;

        Assert.Equal("Nowy", Assert.Single(vm.Items).Title);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task BladOdswiezenia_ZCache_PlanZostajeIKomunikatOffline()
    {
        _repository.Cached[ThisWeek] = new CachedWeek(ThisWeek, Now.AddHours(-7), [Lecture(ThisWeek)]);
        _repository.RefreshError = new HttpRequestException("Brak sieci.");
        var vm = await CreateAsync();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Single(vm.Items);
        Assert.True(vm.IsOffline);
        Assert.StartsWith("pl:Timetable_Offline", vm.OfflineMessage);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task BladBezCache_StanBledu()
    {
        _repository.RefreshError = new HttpRequestException("Brak sieci.");
        var vm = await CreateAsync();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
        Assert.Equal("pl:Timetable_LoadError", vm.ErrorMessage);
        Assert.Empty(vm.Items);
        Assert.False(vm.IsOffline);
        Assert.False(vm.IsEmpty);
    }

    [Fact]
    public async Task Odswiez_PobieraMimoSwiezegoCache()
    {
        _repository.Cached[ThisWeek] = new CachedWeek(ThisWeek, Now, [Lecture(ThisWeek)]);
        var vm = await CreateAsync();

        await vm.RefreshCommand.ExecuteAsync(null);

        Assert.Contains(ThisWeek, _repository.Refreshes);
    }

    [Fact]
    public async Task PustyTydzien_Komunikat()
    {
        var vm = await CreateAsync();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.True(vm.IsEmpty);
        Assert.Equal("pl:Timetable_EmptyWeek", vm.EmptyMessage);
    }

    [Fact]
    public async Task Nawigacja_TygodnieIDzis()
    {
        var vm = await CreateAsync();

        await vm.NextCommand.ExecuteAsync(null);
        Assert.Equal((NextWeek, 3, WeekParity.Odd), (vm.WeekMonday, vm.WeekNumber, vm.Parity));

        await vm.PreviousCommand.ExecuteAsync(null);
        await vm.PreviousCommand.ExecuteAsync(null);
        Assert.Equal((new DateOnly(2026, 9, 28), 1, WeekParity.Odd), (vm.WeekMonday, vm.WeekNumber, vm.Parity));

        await vm.TodayCommand.ExecuteAsync(null);
        Assert.Equal((ThisWeek, new DateOnly(2026, 10, 7)), (vm.WeekMonday, vm.SelectedDay));
    }

    [Fact]
    public async Task PrzejscieWTrakcieLadowania_PrzerywaPoprzednie()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek, "Ten tydzień")];
        _repository.Usos[NextWeek] = [Lecture(NextWeek, "Następny tydzień")];
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.RefreshGate = gate;
        var vm = await CreateAsync();

        var load = vm.LoadCommand.ExecuteAsync(null);
        var next = vm.NextCommand.ExecuteAsync(null);
        gate.SetResult();
        await Task.WhenAll(load, next);

        Assert.Equal(NextWeek, vm.WeekMonday);
        Assert.Equal("Następny tydzień", Assert.Single(vm.Items).Title);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task ZajeciaCoDwaTygodnieZUsos_UstalajaParzystosc()
    {
        // Laboratorium „nieparzyste” w tygodniu 2 → semestr zaczyna się od tygodnia parzystego.
        _repository.Usos[ThisWeek] = [OddLab(ThisWeek)];
        var vm = await CreateAsync();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Equal((WeekParity.Odd, ParitySource.Usos), (vm.Parity, vm.ParitySource));
        Assert.False(vm.CanChangeParity);
        Assert.Equal("pl:Timetable_ParitySource_Usos", vm.ParitySourceText);
    }

    [Fact]
    public async Task ParzystoscZUsos_ZostajePoPrzejsciuDoTygodniaBezTakichZajec()
    {
        _repository.Usos[ThisWeek] = [OddLab(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);

        await vm.NextCommand.ExecuteAsync(null);
        await vm.NextCommand.ExecuteAsync(null);

        // Tydzień 4 przy starcie od parzystego jest nieparzysty.
        Assert.Equal((4, WeekParity.Odd, ParitySource.Usos), (vm.WeekNumber, vm.Parity, vm.ParitySource));
    }

    [Fact]
    public async Task UstawienieReczne_ZapisanePerSemestr()
    {
        var vm = await CreateAsync();

        vm.ParityOptions[2].IsSelected = true;  // semestr od tygodnia parzystego

        Assert.Equal((WeekParity.Odd, ParitySource.Manual), (vm.Parity, vm.ParitySource));
        Assert.Equal("StartsEven", _settings.Values["timetable.parity.2026-Z"]);
        Assert.Equal(new[] { false, false, true }, vm.ParityOptions.Select(o => o.IsSelected));

        // Nowy ViewModel (restart aplikacji) czyta zapisane ustawienie.
        var restarted = new TimetableViewModel(_repository, _auth, _localization, _settings, _browser, _time);
        Assert.Equal(ParitySource.Manual, restarted.ParitySource);
    }

    [Fact]
    public async Task UstawienieReczne_PrzyParzystosciZUsos_Ignorowane()
    {
        _repository.Usos[ThisWeek] = [OddLab(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);

        vm.ParityOptions[1].IsSelected = true;

        Assert.Empty(_settings.Values);
        Assert.Equal(ParitySource.Usos, vm.ParitySource);
        Assert.Equal(new[] { true, false, false }, vm.ParityOptions.Select(o => o.IsSelected));
    }

    [Fact]
    public async Task ZmianaJezyka_OdswiezaTeksty()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);

        _localization.SetLanguage(AppLanguage.English);

        Assert.Equal("Platforma .NET (EN)", Assert.Single(vm.Items).Title);
        Assert.Equal("en:Timetable_ParitySetting_Auto", vm.ParityOptions[0].Title);
        Assert.Equal("en:Timetable_ParitySource_Default", vm.ParitySourceText);
    }

    [Fact]
    public async Task Wylogowanie_CzyszczeEkran()
    {
        _repository.Usos[ThisWeek] = [OddLab(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);

        await _auth.SignOutAsync();

        Assert.Empty(vm.Items);
        Assert.Empty(vm.Layout.Blocks);
        Assert.False(vm.IsEmpty);
        Assert.Equal(ParitySource.Default, vm.ParitySource);
    }

    [Fact]
    public async Task TrybDnia_DzisINastepnyDzienBezPonownegoPobrania()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);
        var refreshes = _repository.Refreshes.Count;

        vm.ShowDayCommand.Execute(null);

        Assert.True(vm.IsDayMode);
        Assert.Equal(new[] { new DateOnly(2026, 10, 7) }, vm.Layout.Days);
        Assert.Single(vm.Layout.Blocks);

        await vm.NextCommand.ExecuteAsync(null);

        Assert.Equal(new DateOnly(2026, 10, 8), vm.SelectedDay);
        Assert.Empty(vm.Layout.Blocks);
        Assert.Equal("pl:Timetable_EmptyDay", vm.EmptyMessage);
        Assert.Equal(refreshes, _repository.Refreshes.Count);
    }

    [Fact]
    public async Task WyborDnia_PrzechodziDoTrybuDnia()
    {
        var vm = await CreateAsync();

        vm.SelectDayCommand.Execute(new DateOnly(2026, 10, 9));

        Assert.True(vm.IsDayMode);
        Assert.Equal(new[] { new DateOnly(2026, 10, 9) }, vm.Layout.Days);

        vm.ShowWeekCommand.Execute(null);

        Assert.True(vm.IsWeekMode);
        Assert.Equal(5, vm.Layout.Days.Count);
    }

    [Fact]
    public async Task Szczegoly_OtwarcieIZamkniecie()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);
        var item = Assert.Single(vm.Items);

        vm.OpenItemCommand.Execute(item);

        Assert.Same(item, vm.SelectedItem);
        Assert.True(vm.IsDetailsOpen);

        vm.CloseDetailsCommand.Execute(null);

        Assert.Null(vm.SelectedItem);
        Assert.False(vm.IsDetailsOpen);
    }

    [Fact]
    public async Task OtworzWUsos_StronaZajecWPrzegladarce()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek) with { Url = "https://usosweb.polsl.pl/zajecia/100" }];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);

        vm.OpenItemCommand.Execute(Assert.Single(vm.Items));
        await vm.OpenInUsosCommand.ExecuteAsync(null);

        Assert.Equal(new[] { new Uri("https://usosweb.polsl.pl/zajecia/100") }, _browser.Opened);
    }

    [Fact]
    public async Task OtworzWUsos_BezAdresuAlboBezSzczegolow_Nic()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);

        await vm.OpenInUsosCommand.ExecuteAsync(null);
        vm.OpenItemCommand.Execute(Assert.Single(vm.Items));
        await vm.OpenInUsosCommand.ExecuteAsync(null);

        Assert.Empty(_browser.Opened);
    }

    [Fact]
    public async Task Szczegoly_ZmianaJezyka_TeSameZajeciaWNowymJezyku()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);
        vm.OpenItemCommand.Execute(Assert.Single(vm.Items));

        _localization.SetLanguage(AppLanguage.English);

        Assert.True(vm.IsDetailsOpen);
        Assert.Equal("Platforma .NET (EN)", vm.SelectedItem!.Title);
    }

    [Fact]
    public async Task Szczegoly_WylogowanieZamyka()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);
        vm.OpenItemCommand.Execute(Assert.Single(vm.Items));

        await _auth.SignOutAsync();

        Assert.False(vm.IsDetailsOpen);
    }

    [Fact]
    public async Task Dymek_SzczegolyZamykajaDymekIOtwierajaOkienko()
    {
        var vm = await CreateAsync();

        vm.ToggleMenuCommand.Execute(null);
        Assert.True(vm.IsMenuOpen);

        vm.ShowParityDetailsCommand.Execute(null);
        Assert.False(vm.IsMenuOpen);
        Assert.True(vm.IsParityDetailsOpen);

        vm.CloseParityDetailsCommand.Execute(null);
        Assert.False(vm.IsParityDetailsOpen);

        // Drugie dotknięcie ikony zamyka dymek; dotknięcie poza nim też.
        vm.ToggleMenuCommand.Execute(null);
        vm.ToggleMenuCommand.Execute(null);
        Assert.False(vm.IsMenuOpen);
        vm.ToggleMenuCommand.Execute(null);
        vm.CloseMenuCommand.Execute(null);
        Assert.False(vm.IsMenuOpen);
    }

    [Fact]
    public async Task Okienko_WylogowanieZamyka()
    {
        var vm = await CreateAsync();
        vm.ToggleMenuCommand.Execute(null);
        vm.ShowParityDetailsCommand.Execute(null);

        await _auth.SignOutAsync();

        Assert.False(vm.IsMenuOpen);
        Assert.False(vm.IsParityDetailsOpen);
    }

    [Fact]
    public async Task Okienko_ObjasnienieZaleznieOdZrodla()
    {
        var vm = await CreateAsync();

        Assert.Equal("pl:Timetable_ParityExplain_Default", vm.ParityExplanationText);
        Assert.False(vm.IsParityLocked);

        vm.ParityOptions[2].IsSelected = true;
        Assert.Equal("pl:Timetable_ParityExplain_Manual", vm.ParityExplanationText);

        _repository.Usos[ThisWeek] = [OddLab(ThisWeek)];
        await vm.RefreshCommand.ExecuteAsync(null);
        Assert.Equal("pl:Timetable_ParityExplain_Usos", vm.ParityExplanationText);
        Assert.True(vm.IsParityLocked);
        Assert.Equal("pl:Timetable_ParityMeaning", vm.ParityMeaningText);
    }

    [Fact]
    public async Task Okienko_SemestrZRokiemIPierwszymDniem()
    {
        _localization.Texts["Timetable_SemesterWinter"] = "zimowy {0} od {1}";
        _localization.Texts["Timetable_SemesterSummer"] = "letni {0} od {1}";
        var vm = await CreateAsync();

        Assert.Equal("zimowy 2026/27 od 1 października", vm.SemesterText);

        // 1.03.2027 – semestr letni tego samego roku akademickiego.
        _time.Now = new DateTimeOffset(2027, 3, 3, 8, 0, 0, TimeSpan.Zero);
        await vm.TodayCommand.ExecuteAsync(null);

        Assert.Equal("letni 2026/27 od 1 marca", vm.SemesterText);
    }

    [Fact]
    public async Task Zaslepka_TylkoPrzyLadowaniuBezPlanu()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        _repository.RefreshGate = new TaskCompletionSource();
        var vm = await CreateAsync();

        var loading = vm.LoadCommand.ExecuteAsync(null);

        Assert.True(vm.IsPlaceholderVisible);

        _repository.RefreshGate.SetResult();
        await loading;

        Assert.False(vm.IsPlaceholderVisible);

        // Odświeżenie z planem w pamięci – bez zaślepki (plan zostaje na ekranie).
        _repository.RefreshGate = new TaskCompletionSource();
        var refreshing = vm.RefreshCommand.ExecuteAsync(null);

        Assert.True(vm.IsLoading);
        Assert.False(vm.IsPlaceholderVisible);

        _repository.RefreshGate.SetResult();
        await refreshing;
    }
}
