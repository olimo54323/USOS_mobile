namespace UsosMobile.Presentation.Sharing;

/// <summary>Udostępnianie pliku przez systemowe „Udostępnij” (w aplikacji: plik w katalogu cache i MAUI <c>Share</c>).</summary>
public interface IFileSharer
{
    /// <summary>Zapisuje tekst do pliku i otwiera okno udostępniania.</summary>
    /// <param name="fileName">Nazwa pliku, np. <c>plan-2026-Z.ics</c>.</param>
    /// <param name="content">Treść (UTF-8).</param>
    /// <param name="contentType">Typ MIME, np. <c>text/calendar</c>.</param>
    /// <param name="title">Tytuł okna udostępniania.</param>
    Task ShareAsync(string fileName, string content, string contentType, string title);
}
