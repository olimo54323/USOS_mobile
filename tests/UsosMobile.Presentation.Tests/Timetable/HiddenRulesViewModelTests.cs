using UsosMobile.Core.Auth;
using UsosMobile.Core.Settings;
using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;
using UsosMobile.Presentation.Tests.Auth;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Tests.More;
using UsosMobile.Presentation.Timetable;
using static UsosMobile.Presentation.Tests.Timetable.TimetableTestData;

namespace UsosMobile.Presentation.Tests.Timetable;

public class HiddenRulesViewModelTests
{
    // Klucz osoby z profilu FakeUsosDataSource (id 123456).
    private const string Owner = "polsl/123456";

    private readonly FakeLocalizationService _localization = new();
    private readonly InMemoryTokenStore _tokens = new();
    private readonly FakeHideRuleRepository _repository = new();
    private readonly AuthService _auth;
    private readonly HideRuleService _rules;

    public HiddenRulesViewModelTests()
    {
        _auth = new AuthService(_tokens, new FakeAuthorizationFlow());
        _rules = new HideRuleService(_repository, new CurrentUserKey(_auth, new FakeUsosDataSource(), new InMemorySettingsStore()), _auth);
        _localization.Texts["Timetable_HideWhat_ClassType"] = "{0} – {1}";
        _localization.Texts["Timetable_HideWhat_Course"] = "{0}";
        _localization.Texts["Timetable_HideWhen_From"] = "od {0}";
    }

    private async Task<HiddenRulesViewModel> CreateAsync()
    {
        await _tokens.SaveAsync(new UsosSession("polsl", new AccessToken("T", "S")));
        await _auth.InitializeAsync();
        return new HiddenRulesViewModel(_rules, _localization);
    }

    private static HideRule Rule(long id, HideTarget target, string classTypeId = "WYK") =>
        HideRule.For(At(2026, 10, 7, 10, 0, 11, 30, classTypeId), target) with { Id = id, From = new DateOnly(2026, 10, 7) };

    [Fact]
    public async Task Wczytanie_RegulyOsobyZOpisem()
    {
        _repository.Rules[Owner] = [Rule(1, HideTarget.ClassType), Rule(2, HideTarget.Course)];
        _repository.Rules["polsl/999"] = [Rule(3, HideTarget.Course)];
        var vm = await CreateAsync();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Equal(
            new[] { "Platforma .NET – WYK, od 7 paź", "Platforma .NET, od 7 paź" },
            vm.Items.Select(i => i.Description));
        Assert.False(vm.IsEmpty);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task ZajeciaWlasne_ZnacznikDodanePrzezCiebie()
    {
        var custom = new CustomActivity(new LocalizedText("Konsultacje", "Konsultacje"), CustomActivityType.Consultation, new RecurrenceRule(RepeatKind.Weekly, new DateOnly(2026, 10, 7)), new TimeOnly(12, 0), new TimeOnly(13, 0))
        {
            Id = 5,
        };
        var customRule = HideRule.For(custom.ToActivity(new DateOnly(2026, 10, 7)), HideTarget.Custom) with { Id = 2 };
        _repository.Rules[Owner] = [Rule(1, HideTarget.Course), customRule];
        var vm = await CreateAsync();

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.Equal(new[] { false, true }, vm.Items.Select(i => i.IsUserAdded));
        Assert.Equal("pl:Timetable_UserAdded", vm.Items[1].UserAddedText);
    }

    [Fact]
    public async Task Pusta_KomunikatDopieroPoWczytaniu()
    {
        var vm = await CreateAsync();
        Assert.False(vm.IsEmpty);

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.True(vm.IsEmpty);
        Assert.Equal("pl:Timetable_HiddenEmpty", vm.EmptyMessage);
    }

    [Fact]
    public async Task Przywrocenie_UsuwaRegulePozycjeIPowiadamiaPlan()
    {
        _repository.Rules[Owner] = [Rule(1, HideTarget.ClassType), Rule(2, HideTarget.Course)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);
        var changed = 0;
        _rules.Changed += (_, _) => changed++;

        await vm.RestoreCommand.ExecuteAsync(vm.Items[0]);

        Assert.Equal(2, Assert.Single(vm.Items).Rule.Id);
        Assert.Equal(2, Assert.Single(_repository.Rules[Owner]).Id);
        Assert.Equal(1, changed);
    }

    [Fact]
    public async Task ZmianaJezyka_OpisyPoAngielsku()
    {
        _repository.Rules[Owner] = [Rule(1, HideTarget.Course)];
        var vm = await CreateAsync();
        await vm.LoadCommand.ExecuteAsync(null);

        _localization.SetLanguage(AppLanguage.English);

        Assert.Equal("Platforma .NET (EN), od 7 Oct", Assert.Single(vm.Items).Description);
    }

    [Fact]
    public async Task BezSesji_PustaListaBezBledu()
    {
        var vm = new HiddenRulesViewModel(_rules, _localization);

        await vm.LoadCommand.ExecuteAsync(null);

        Assert.True(vm.IsEmpty);
        Assert.False(vm.HasError);
    }
}
