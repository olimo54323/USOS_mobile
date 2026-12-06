using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Modularity;
using UsosMobile.Presentation.More;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Tests.Modularity;
using static UsosMobile.Presentation.Tests.Modularity.FakeModule;

namespace UsosMobile.Presentation.Tests.More;

public class MoreViewModelTests
{
    private readonly FakeLocalizationService _localization = new();
    private readonly FakeNavigationService _navigation = new();

    private MoreViewModel CreateViewModel() =>
        new(new ModuleCatalog(
            [
                new FakeModule("tabs", Tab("tab")),
                new FakeModule("b", MoreEntry("second", order: 20)),
                new FakeModule("a", MoreEntry("first", order: 10)),
            ]),
            _localization,
            _navigation);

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
    }
}
