using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Settings;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Theming;

namespace UsosMobile.Presentation.Tests.Settings;

public class SettingsViewModelTests
{
    private readonly InMemorySettingsStore _store = new();
    private readonly FakeThemeService _theme = new();
    private readonly FakeLocalizationService _localization = new();

    private SettingsViewModel CreateViewModel() =>
        new(new SettingsService(_store), _theme, _localization);

    private static string SelectedKey(IReadOnlyList<SelectableOption> options) =>
        Assert.Single(options, o => o.IsSelected).TitleKey;

    [Fact]
    public void Constructor_NothingSaved_SelectsDefaults()
    {
        var vm = CreateViewModel();

        Assert.Equal("Theme_System", SelectedKey(vm.ThemeOptions));
        Assert.Equal("Language_System", SelectedKey(vm.LanguageOptions));
        Assert.Equal(ColorPresets.Default.NameKey, SelectedKey(vm.PresetOptions));
    }

    [Fact]
    public void Constructor_SelectsSavedValues()
    {
        new SettingsService(_store).Save(new AppSettings
        {
            Theme = ThemeMode.Dark,
            Language = AppLanguage.English,
            ColorPresetId = ColorPresets.GreenId,
        });

        var vm = CreateViewModel();

        Assert.Equal("Theme_Dark", SelectedKey(vm.ThemeOptions));
        Assert.Equal("Language_English", SelectedKey(vm.LanguageOptions));
        Assert.Equal(ColorPresets.Find(ColorPresets.GreenId).NameKey, SelectedKey(vm.PresetOptions));
    }

    // Otwarcie ekranu niczego nie zapisuje i nie przełącza – dopiero wybór użytkownika.
    [Fact]
    public void Constructor_DoesNotSaveOrApply()
    {
        CreateViewModel();

        Assert.Empty(_store.Values);
        Assert.Empty(_theme.Calls);
        Assert.Empty(_localization.Calls);
    }

    [Fact]
    public void Options_ContainAllValues()
    {
        var vm = CreateViewModel();

        Assert.Equal(Enum.GetValues<ThemeMode>().Length, vm.ThemeOptions.Count);
        Assert.Equal(Enum.GetValues<AppLanguage>().Length, vm.LanguageOptions.Count);
        Assert.Equal(ColorPresets.All.Select(p => p.NameKey), vm.PresetOptions.Select(o => o.TitleKey));
    }

    [Fact]
    public void SelectingTheme_SavesAndAppliesThemeAndDeselectsOthers()
    {
        var vm = CreateViewModel();

        vm.ThemeOptions[(int)ThemeMode.Dark].IsSelected = true;

        Assert.Equal(ThemeMode.Dark, new SettingsService(_store).Load().Theme);
        Assert.Equal((ThemeMode.Dark, (string?)null), Assert.Single(_theme.Calls));
        Assert.Equal("Theme_Dark", SelectedKey(vm.ThemeOptions));
    }

    [Fact]
    public void SelectingPreset_SavesAndAppliesTheme()
    {
        var vm = CreateViewModel();
        var greenIndex = ColorPresets.All.ToList().FindIndex(p => p.Id == ColorPresets.GreenId);

        vm.PresetOptions[greenIndex].IsSelected = true;

        Assert.Equal(ColorPresets.GreenId, new SettingsService(_store).Load().ColorPresetId);
        Assert.Equal((ThemeMode.System, ColorPresets.GreenId), Assert.Single(_theme.Calls));
    }

    [Fact]
    public void SelectingLanguage_SavesAndSetsLanguage()
    {
        var vm = CreateViewModel();

        vm.LanguageOptions[(int)AppLanguage.English].IsSelected = true;

        Assert.Equal(AppLanguage.English, new SettingsService(_store).Load().Language);
        Assert.Equal(AppLanguage.English, Assert.Single(_localization.Calls));
    }

    [Fact]
    public void LanguageChange_UpdatesOptionTitles()
    {
        var vm = CreateViewModel();
        Assert.Equal("pl:Theme_Dark", vm.ThemeOptions[(int)ThemeMode.Dark].Title);

        vm.LanguageOptions[(int)AppLanguage.English].IsSelected = true;

        Assert.Equal("en:Theme_Dark", vm.ThemeOptions[(int)ThemeMode.Dark].Title);
        Assert.Equal("en:Language_English", vm.LanguageOptions[(int)AppLanguage.English].Title);
    }
}
