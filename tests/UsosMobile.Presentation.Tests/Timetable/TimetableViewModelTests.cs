using UsosMobile.Core.Auth;
using UsosMobile.Core.Places;
using UsosMobile.Core.Settings;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Tests.Auth;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Tests.More;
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
    private readonly FakeNavigationService _navigation = new();
    private readonly FakeHideRuleRepository _hideRepository = new();
    private readonly FakeUsosDataSource _usos = new();

    // Osobny magazyn na klucz osoby, żeby testy ustawień parzystości widziały tylko swoje wpisy.
    private readonly InMemorySettingsStore _userKeySettings = new();
    private readonly FakeCustomTimetableRepository _customRepository = new();
    private readonly AuthService _auth;
    private readonly HideRuleService _hideRules;
    private readonly CustomTimetableService _customTimetable;
    private readonly ActivityFormViewModel _form;

    // Klucz osoby z profilu FakeUsosDataSource (id 123456).
    private const string Owner = "polsl/123456";

    public TimetableViewModelTests()
    {
        _auth = new AuthService(_tokens, new FakeAuthorizationFlow());
        var userKey = new CurrentUserKey(_auth, _usos, _userKeySettings);
        _hideRules = new HideRuleService(_hideRepository, userKey, _auth);
        _customTimetable = new CustomTimetableService(_customRepository, userKey, _hideRules, _auth);
        _form = new ActivityFormViewModel(
            _customTimetable,
            new UserCoursesService(_usos, _auth),
            new PlacesCatalogService(new FakePlacesRepository(), new FakePlacesSource(), _auth, _time),
            _localization,
            _navigation,
            _time);
    }

    private async Task<TimetableViewModel> CreateAsync()
    {
        await _tokens.SaveAsync(new UsosSession("polsl", new AccessToken("T", "S")));
        await _auth.InitializeAsync();
        return New();
    }

    private TimetableViewModel New() =>
        new(_repository, _auth, _localization, _settings, _browser, _hideRules, _navigation, _customTimetable, _form, _time);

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
    public async Task ParzystoscZUsos_ZInnegoTygodniaSemestruWPamieci()
    {
        // Tydzień 4 (19.10) w pamięci ma zajęcia „co dwa tygodnie, nieparzyste” – semestr zaczyna się od parzystego.
        var week4 = ThisWeek.AddDays(14);
        _repository.Cached[week4] = new CachedWeek(week4, Now, [OddLab(week4)]);
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = await CreateAsync();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Equal((2, WeekParity.Odd, ParitySource.Usos), (vm.WeekNumber, vm.Parity, vm.ParitySource));
        Assert.False(vm.CanChangeParity);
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
        var restarted = New();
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

    // Wykład w środę i laboratorium w czwartek tego samego przedmiotu (ta sama jednostka i grupa w danych testowych).
    private async Task<TimetableViewModel> LoadedWithLectureAndLabAsync()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek), OddLab(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);
        return vm;
    }

    private static TimetableItemViewModel ItemOfType(TimetableViewModel vm, string classTypeId) =>
        vm.Items.Single(i => i.Activity.ClassTypeId == classTypeId);

    [Fact]
    public async Task Ukrycie_WykladyOdDnia_LaboratoriumZostaje_ICofniecie()
    {
        var vm = await LoadedWithLectureAndLabAsync();

        vm.OpenItemCommand.Execute(ItemOfType(vm, "WYK"));
        vm.StartHideCommand.Execute(null);

        Assert.True(vm.IsHideDialogOpen);
        Assert.False(vm.IsDetailsOpen);
        var editor = vm.HideEditor!;
        editor.WhenOptions[1].IsSelected = true;   // od dnia, bez końca
        editor.TargetOptions[1].IsSelected = true; // wszystkie zajęcia tego typu (grupa, typ, przedmiot)

        await vm.ConfirmHideCommand.ExecuteAsync(null);

        Assert.False(vm.IsHideDialogOpen);
        Assert.True(vm.IsUndoVisible);
        Assert.Equal("LAB", Assert.Single(vm.Layout.Blocks).Item.Activity.ClassTypeId);
        Assert.True(ItemOfType(vm, "WYK").IsHidden);
        var rule = Assert.Single(_hideRepository.Rules[Owner]);
        Assert.Equal((HideTarget.ClassType, new DateOnly(2026, 10, 7), (DateOnly?)null), (rule.Target, rule.From!.Value, rule.To));

        await vm.UndoHideCommand.ExecuteAsync(null);

        Assert.False(vm.IsUndoVisible);
        Assert.Equal(2, vm.Layout.Blocks.Count);
        Assert.Empty(_hideRepository.Rules[Owner]);
    }

    [Fact]
    public async Task PokazUkryte_IPrzywrocenieZeSzczegolow()
    {
        var vm = await LoadedWithLectureAndLabAsync();
        vm.OpenItemCommand.Execute(ItemOfType(vm, "WYK"));
        vm.StartHideCommand.Execute(null);
        await vm.ConfirmHideCommand.ExecuteAsync(null);

        vm.ToggleMenuCommand.Execute(null);
        vm.ToggleShowHiddenCommand.Execute(null);

        Assert.False(vm.IsMenuOpen);
        Assert.Equal("✓ pl:Timetable_ShowHidden", vm.ShowHiddenMenuText);
        Assert.Equal(2, vm.Layout.Blocks.Count);
        Assert.Contains(vm.Layout.Blocks, b => b.Item.IsHidden);

        vm.OpenItemCommand.Execute(ItemOfType(vm, "WYK"));
        await vm.RestoreSelectedCommand.ExecuteAsync(null);

        Assert.False(vm.IsDetailsOpen);
        Assert.All(vm.Items, i => Assert.False(i.IsHidden));
        Assert.Empty(_hideRepository.Rules[Owner]);
    }

    [Fact]
    public async Task RegulyZBazy_UkrywajaPrzyWczytaniu()
    {
        _hideRepository.Rules[Owner] = [HideRule.For(Lecture(ThisWeek), HideTarget.ClassType) with { Id = 7 }];

        var vm = await LoadedWithLectureAndLabAsync();

        Assert.True(ItemOfType(vm, "WYK").IsHidden);
        Assert.Single(vm.Layout.Blocks);
    }

    [Fact]
    public async Task ZmianaNaLiscieUkrytych_WidocznaPoPonownymWejsciu()
    {
        _hideRepository.Rules[Owner] = [HideRule.For(Lecture(ThisWeek), HideTarget.ClassType) with { Id = 7 }];
        var vm = await LoadedWithLectureAndLabAsync();

        // Przywrócenie na ekranie „Ukryte zajęcia” (wspólna usługa reguł), potem powrót na zakładkę.
        await _hideRules.RemoveAsync(_hideRepository.Rules[Owner][0], TestContext.Current.CancellationToken);
        await vm.LoadCommand.ExecuteAsync(null);

        Assert.All(vm.Items, i => Assert.False(i.IsHidden));
    }

    [Fact]
    public async Task Ukrycie_BladZapisu_OkienkoZostajeZKomunikatem()
    {
        var vm = await LoadedWithLectureAndLabAsync();
        _hideRepository.AddError = new InvalidOperationException("Błąd bazy");
        vm.OpenItemCommand.Execute(ItemOfType(vm, "WYK"));
        vm.StartHideCommand.Execute(null);

        await vm.ConfirmHideCommand.ExecuteAsync(null);

        Assert.True(vm.IsHideDialogOpen);
        Assert.True(vm.HasHideError);
        Assert.Equal(2, vm.Layout.Blocks.Count);
    }

    [Fact]
    public async Task Ukrycie_PodgladLiczyZajeciaPokazanegoTygodnia()
    {
        _localization.Texts["Timetable_HidePreview"] = "{0}";
        var vm = await LoadedWithLectureAndLabAsync();
        vm.OpenItemCommand.Execute(ItemOfType(vm, "WYK"));
        vm.StartHideCommand.Execute(null);
        var editor = vm.HideEditor!;

        Assert.Equal("1", editor.PreviewText);   // tylko te zajęcia

        editor.WhenOptions[1].IsSelected = true;
        editor.TargetOptions[0].IsSelected = true; // grupa – w danych testowych wykład i laboratorium mają tę samą
        Assert.Equal("2", editor.PreviewText);

        vm.CancelHideCommand.Execute(null);
        Assert.False(vm.IsHideDialogOpen);
        Assert.Empty(_hideRepository.Rules);
    }

    [Fact]
    public async Task Menu_UkryteZajecia_OtwieraListe()
    {
        var vm = await CreateAsync();
        vm.ToggleMenuCommand.Execute(null);

        await vm.OpenHiddenRulesCommand.ExecuteAsync(null);

        Assert.False(vm.IsMenuOpen);
        Assert.Equal(new[] { TimetableRoutes.HiddenRules }, _navigation.Routes);
    }

    [Fact]
    public async Task Menu_ZmodyfikowaneZajecia_OtwieraEkran()
    {
        var vm = await CreateAsync();
        vm.ToggleMenuCommand.Execute(null);

        await vm.OpenModifiedActivitiesCommand.ExecuteAsync(null);

        Assert.False(vm.IsMenuOpen);
        Assert.Equal(new[] { TimetableRoutes.ModifiedActivities }, _navigation.Routes);
    }

    [Fact]
    public async Task Menu_KalendarzGoogle_OtwieraEkran()
    {
        var vm = await CreateAsync();
        vm.ToggleMenuCommand.Execute(null);

        await vm.OpenCalendarExportCommand.ExecuteAsync(null);

        Assert.False(vm.IsMenuOpen);
        Assert.Equal(new[] { TimetableRoutes.CalendarExport }, _navigation.Routes);
    }

    [Fact]
    public async Task Wylogowanie_ZamykaOkienkoUkryciaIPasek()
    {
        var vm = await LoadedWithLectureAndLabAsync();
        vm.OpenItemCommand.Execute(ItemOfType(vm, "WYK"));
        vm.StartHideCommand.Execute(null);
        await vm.ConfirmHideCommand.ExecuteAsync(null);
        vm.OpenItemCommand.Execute(ItemOfType(vm, "LAB"));
        vm.StartHideCommand.Execute(null);

        await _auth.SignOutAsync();

        Assert.False(vm.IsHideDialogOpen);
        Assert.False(vm.IsUndoVisible);
    }

    // Konsultacje w czwartek 8.10.2026 12:00–13:00 (zajęcia własne, jednorazowo).
    private static CustomActivity Consultation(long id = 0) =>
        new(new LocalizedText("Konsultacje", "Konsultacje"), CustomActivityType.Consultation, new RecurrenceRule(RepeatKind.Once, new DateOnly(2026, 10, 8)), new TimeOnly(12, 0), new TimeOnly(13, 0))
        {
            Id = id,
        };

    [Fact]
    public async Task ZajeciaWlasneZBazy_WPlanieObokZajecZUsos()
    {
        _customRepository.Activities[Owner] = [Consultation(id: 5)];
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = await CreateAsync();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Equal(2, vm.Layout.Blocks.Count);
        var custom = Assert.Single(vm.Items, i => i.IsCustom);
        Assert.Equal(5, custom.Activity.CustomActivityId);
        Assert.True(custom.HasMarker);
        Assert.False(custom.CanModify);
    }

    [Fact]
    public async Task Plus_OtwieraFormularzDodawaniaWWybranymDniu()
    {
        var vm = await CreateAsync();

        await vm.AddActivityCommand.ExecuteAsync(null);

        Assert.Equal(new[] { TimetableRoutes.ActivityForm }, _navigation.Routes);
        Assert.Equal(ActivityFormMode.Add, _form.Mode);
        Assert.Equal(new DateTime(2026, 10, 7), _form.Date);
    }

    [Fact]
    public async Task Modyfikuj_DlaWszystkich_ZmianaWidocznaIPrzywrocenieOryginalu()
    {
        _repository.Usos[ThisWeek] = [Lecture(ThisWeek)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);

        vm.OpenItemCommand.Execute(Assert.Single(vm.Items));
        await vm.EditSelectedCommand.ExecuteAsync(null);

        Assert.Null(vm.SelectedItem);
        Assert.Equal(ActivityFormMode.ModifyUsos, _form.Mode);
        Assert.Equal("427, BU/0022", _form.RoomQuery);
        _form.Note = "Przyniesc laptopa";
        _form.StartTime = new TimeSpan(10, 15, 0);
        await _form.ApplyAllCommand.ExecuteAsync(null);

        Assert.Equal(new[] { TimetableRoutes.ActivityForm, ".." }, _navigation.Routes);
        Assert.Equal(OverrideScope.Group, Assert.Single(_customRepository.Overrides[Owner]).Scope);

        await vm.LoadCommand.ExecuteAsync(null);

        var item = Assert.Single(vm.Items);
        Assert.True(item.IsModified);
        Assert.Equal("Przyniesc laptopa", item.Activity.Note);
        Assert.Equal(new DateTime(2026, 10, 7, 10, 15, 0), item.Activity.Start);
        Assert.Equal(new DateTime(2026, 10, 7, 10, 0, 0), item.Original.Start);

        vm.OpenItemCommand.Execute(item);
        await vm.RestoreOriginalCommand.ExecuteAsync(null);

        Assert.Empty(_customRepository.Overrides[Owner]);
        Assert.False(Assert.Single(vm.Items).IsModified);
        Assert.Null(vm.Items[0].Activity.Note);
    }

    [Fact]
    public async Task Edytuj_ZajeciaWlasne_FormularzZDanymiZajec()
    {
        _customRepository.Activities[Owner] = [Consultation(id: 5)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);

        vm.OpenItemCommand.Execute(Assert.Single(vm.Items));
        await vm.EditSelectedCommand.ExecuteAsync(null);

        Assert.Equal(ActivityFormMode.EditCustom, _form.Mode);
        Assert.True(_form.CanDelete);
        Assert.Equal("Konsultacje", _form.OwnTitle);
        Assert.Equal(new TimeSpan(12, 0, 0), _form.StartTime);
    }

    [Fact]
    public async Task Usun_PoPotwierdzeniu_ZajeciaZnikaja()
    {
        _customRepository.Activities[Owner] = [Consultation(id: 5)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);

        _navigation.ConfirmAnswer = false;
        vm.OpenItemCommand.Execute(Assert.Single(vm.Items));
        await vm.DeleteSelectedCommand.ExecuteAsync(null);

        Assert.Single(_customRepository.Activities[Owner]);
        Assert.Single(vm.Items);

        _navigation.ConfirmAnswer = true;
        await vm.DeleteSelectedCommand.ExecuteAsync(null);

        Assert.Equal(2, _navigation.Confirmations.Count);
        Assert.Empty(_customRepository.Activities[Owner]);
        Assert.Empty(vm.Items);
        Assert.False(vm.IsDetailsOpen);
    }
}
