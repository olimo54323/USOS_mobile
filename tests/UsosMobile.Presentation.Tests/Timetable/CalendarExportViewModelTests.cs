using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Sharing;
using UsosMobile.Presentation.Tests.Auth;
using UsosMobile.Presentation.Tests.Fakes;
using UsosMobile.Presentation.Tests.More;
using UsosMobile.Presentation.Timetable;

namespace UsosMobile.Presentation.Tests.Timetable;

public class CalendarExportViewModelTests
{
    private readonly FakeUsosDataSource _usos = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly FakeExternalBrowser _browser = new();
    private readonly FakeLocalizationService _localization = new();

    private CalendarExportViewModel New() => new(_usos, _clipboard, _browser, _localization);

    [Fact]
    public async Task KopiujLink_LinkWSchowku_WJezykuAplikacji()
    {
        _localization.SetLanguage(AppLanguage.English);
        var vm = New();

        await vm.CopyLinkCommand.ExecuteAsync(null);

        Assert.Equal(new[] { _usos.ShareUrl.ToString() }, _clipboard.Texts);
        Assert.Equal(new[] { "en" }, _usos.ShareLanguages);
        Assert.True(vm.IsCopied);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task KopiujLink_BladUsos_KomunikatIPustySchowek()
    {
        _usos.ShareError = new HttpRequestException("offline");
        var vm = New();

        await vm.CopyLinkCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
        Assert.False(vm.IsCopied);
        Assert.Empty(_clipboard.Texts);

        // Ponowna próba po powrocie sieci czyści błąd.
        _usos.ShareError = null;
        await vm.CopyLinkCommand.ExecuteAsync(null);

        Assert.False(vm.HasError);
        Assert.True(vm.IsCopied);
    }

    [Fact]
    public async Task KopiujLink_BladSchowka_Komunikat()
    {
        _clipboard.Error = new InvalidOperationException("schowek");
        var vm = New();

        await vm.CopyLinkCommand.ExecuteAsync(null);

        Assert.True(vm.HasError);
        Assert.False(vm.IsCopied);
    }

    [Fact]
    public async Task Reset_CzysciKomunikaty()
    {
        var vm = New();
        await vm.CopyLinkCommand.ExecuteAsync(null);

        vm.Reset();

        Assert.False(vm.IsCopied);
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task OtworzKalendarzGoogle_StronaZAdresuUrl()
    {
        var vm = New();

        await vm.OpenGoogleCalendarCommand.ExecuteAsync(null);

        Assert.Equal(new[] { CalendarExportViewModel.GoogleCalendarAddByUrl }, _browser.Opened);
        Assert.Empty(_usos.ShareLanguages);
    }

    // Schowek w pamięci.
    private sealed class FakeClipboard : IClipboardService
    {
        public List<string> Texts { get; } = [];

        public Exception? Error { get; set; }

        public Task SetTextAsync(string text)
        {
            if (Error is { } error)
            {
                return Task.FromException(error);
            }

            Texts.Add(text);
            return Task.CompletedTask;
        }
    }
}
