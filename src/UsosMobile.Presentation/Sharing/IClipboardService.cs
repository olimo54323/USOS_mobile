namespace UsosMobile.Presentation.Sharing;

/// <summary>Schowek systemowy (w aplikacji: MAUI <c>Clipboard</c>).</summary>
public interface IClipboardService
{
    /// <summary>Kopiuje tekst do schowka.</summary>
    /// <param name="text">Tekst.</param>
    Task SetTextAsync(string text);
}
