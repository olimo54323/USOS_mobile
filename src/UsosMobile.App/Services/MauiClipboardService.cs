using Microsoft.Maui.ApplicationModel.DataTransfer;
using UsosMobile.Presentation.Sharing;

namespace UsosMobile.App.Services;

// Schowek systemowy (MAUI Clipboard).
public sealed class MauiClipboardService : IClipboardService
{
	private readonly IClipboard _clipboard;

	public MauiClipboardService(IClipboard clipboard)
	{
		ArgumentNullException.ThrowIfNull(clipboard);
		_clipboard = clipboard;
	}

	public Task SetTextAsync(string text) => _clipboard.SetTextAsync(text);
}
