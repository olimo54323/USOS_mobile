using UsosMobile.Core.Settings;

namespace UsosMobile.Core.Tests.Settings;

public class SettingsServiceTests
{
    private readonly InMemorySettingsStore _store = new();
    private readonly SettingsService _service;

    public SettingsServiceTests()
    {
        _service = new SettingsService(_store);
    }

    [Fact]
    public void Load_EmptyStore_ReturnsDefaults()
    {
        var settings = _service.Load();

        Assert.Equal(ThemeMode.System, settings.Theme);
        Assert.Equal(AppLanguage.System, settings.Language);
    }

    [Theory]
    [InlineData(ThemeMode.System)]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void SaveThenLoad_RoundTripsTheme(ThemeMode theme)
    {
        _service.Save(new AppSettings { Theme = theme });

        Assert.Equal(theme, _service.Load().Theme);
    }

    [Theory]
    [InlineData(AppLanguage.System)]
    [InlineData(AppLanguage.Polish)]
    [InlineData(AppLanguage.English)]
    public void SaveThenLoad_RoundTripsLanguage(AppLanguage language)
    {
        _service.Save(new AppSettings { Language = language });

        Assert.Equal(language, _service.Load().Language);
    }

    // Wartości, które mogą trafić do magazynu np. z innej wersji aplikacji.
    // "5" – Enum.TryParse przyjmuje liczbę spoza enuma; "dark" – zapisujemy tylko dokładne nazwy.
    [Theory]
    [InlineData("Purple")]
    [InlineData("5")]
    [InlineData("")]
    [InlineData("dark")]
    public void Load_InvalidStoredValue_ReturnsDefault(string raw)
    {
        _store.Values[SettingsKeys.Theme] = raw;
        _store.Values[SettingsKeys.Language] = raw;

        var settings = _service.Load();

        Assert.Equal(ThemeMode.System, settings.Theme);
        Assert.Equal(AppLanguage.System, settings.Language);
    }

    [Fact]
    public void Save_StoresEnumNames()
    {
        _service.Save(new AppSettings { Theme = ThemeMode.Dark, Language = AppLanguage.English });

        Assert.Equal("Dark", _store.Values[SettingsKeys.Theme]);
        Assert.Equal("English", _store.Values[SettingsKeys.Language]);
    }

    [Fact]
    public void Save_LeavesOtherKeysUntouched()
    {
        _store.Values["other.key"] = "value";

        _service.Save(new AppSettings());

        Assert.Equal("value", _store.Values["other.key"]);
        Assert.Equal(3, _store.Values.Count);
    }
}
