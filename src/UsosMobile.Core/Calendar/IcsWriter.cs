using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace UsosMobile.Core.Calendar;

/// <summary>
/// Zapis wydarzeń w formacie iCalendar (RFC 5545) do importu w Kalendarzu Google i innych kalendarzach.
/// </summary>
/// <remarks>
/// Czasy są lokalne z <c>TZID=Europe/Warsaw</c> i definicją strefy w pliku (<c>VTIMEZONE</c>), więc zmiana czasu
/// na letni i zimowy nie przesuwa zajęć. Wiersze kończą się CRLF i są zawijane do 75 oktetów UTF-8 bez dzielenia
/// znaków wielobajtowych.
/// </remarks>
public static class IcsWriter
{
    /// <summary>Strefa czasowa zajęć.</summary>
    public const string TimeZoneId = "Europe/Warsaw";

    private const int MaxLineOctets = 75;
    private const string LocalTimeFormat = "yyyyMMdd'T'HHmmss";

    // Strefa Europe/Warsaw według reguł UE (od 1996): czas letni od ostatniej niedzieli marca do ostatniej
    // niedzieli października.
    private static readonly string[] TimeZoneLines =
    [
        "BEGIN:VTIMEZONE",
        "TZID:" + TimeZoneId,
        "BEGIN:DAYLIGHT",
        "TZOFFSETFROM:+0100",
        "TZOFFSETTO:+0200",
        "TZNAME:CEST",
        "DTSTART:19700329T020000",
        "RRULE:FREQ=YEARLY;BYMONTH=3;BYDAY=-1SU",
        "END:DAYLIGHT",
        "BEGIN:STANDARD",
        "TZOFFSETFROM:+0200",
        "TZOFFSETTO:+0100",
        "TZNAME:CET",
        "DTSTART:19701025T030000",
        "RRULE:FREQ=YEARLY;BYMONTH=10;BYDAY=-1SU",
        "END:STANDARD",
        "END:VTIMEZONE",
    ];

    /// <summary>Plik kalendarza z wydarzeniami w podanej kolejności.</summary>
    /// <param name="events">Wydarzenia.</param>
    /// <param name="calendarName">Nazwa kalendarza (<c>X-WR-CALNAME</c>).</param>
    /// <param name="stamp">Chwila utworzenia pliku (<c>DTSTAMP</c>).</param>
    public static string Write(IEnumerable<CalendarEvent> events, string calendarName, DateTimeOffset stamp)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(calendarName);

        var builder = new StringBuilder();
        void Line(string text) => AppendFolded(builder, text);

        Line("BEGIN:VCALENDAR");
        Line("VERSION:2.0");
        Line("PRODID:-//UsosMobile//Plan zajec//PL");
        Line("CALSCALE:GREGORIAN");
        Line("METHOD:PUBLISH");
        Line("X-WR-CALNAME:" + Escape(calendarName));
        Line("X-WR-TIMEZONE:" + TimeZoneId);
        foreach (var line in TimeZoneLines)
        {
            Line(line);
        }

        var dtStamp = stamp.UtcDateTime.ToString(LocalTimeFormat, CultureInfo.InvariantCulture) + "Z";
        foreach (var calendarEvent in events)
        {
            Line("BEGIN:VEVENT");
            Line("UID:" + Escape(calendarEvent.Uid));
            Line("DTSTAMP:" + dtStamp);
            Line($"DTSTART;TZID={TimeZoneId}:" + calendarEvent.Start.ToString(LocalTimeFormat, CultureInfo.InvariantCulture));
            Line($"DTEND;TZID={TimeZoneId}:" + calendarEvent.End.ToString(LocalTimeFormat, CultureInfo.InvariantCulture));
            Line("SUMMARY:" + Escape(calendarEvent.Summary));
            if (!string.IsNullOrWhiteSpace(calendarEvent.Location))
            {
                Line("LOCATION:" + Escape(calendarEvent.Location));
            }

            if (!string.IsNullOrWhiteSpace(calendarEvent.Description))
            {
                Line("DESCRIPTION:" + Escape(calendarEvent.Description));
            }

            if (calendarEvent.Url is { } url)
            {
                // Wartość typu URI – bez ucieczki tekstu.
                Line("URL:" + url.AbsoluteUri);
            }

            Line("END:VEVENT");
        }

        Line("END:VCALENDAR");
        return builder.ToString();
    }

    /// <summary>
    /// Skrót treści kalendarza bez chwili utworzenia: ten sam plan daje ten sam skrót (przypomnienie o ponownym
    /// eksporcie po zmianie planu).
    /// </summary>
    /// <param name="events">Wydarzenia.</param>
    /// <param name="calendarName">Nazwa kalendarza.</param>
    public static string Fingerprint(IEnumerable<CalendarEvent> events, string calendarName)
    {
        var content = Write(events, calendarName, DateTimeOffset.UnixEpoch);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }

    // Tekst według RFC 5545 3.3.11: \ ; , ze znakiem ucieczki, końce wierszy jako \n, inne znaki sterujące pominięte.
    internal static string Escape(string text)
    {
        var builder = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            switch (c)
            {
                case '\\':
                    builder.Append(@"\\");
                    break;
                case ';':
                    builder.Append(@"\;");
                    break;
                case ',':
                    builder.Append(@"\,");
                    break;
                case '\r':
                    if (i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    builder.Append(@"\n");
                    break;
                case '\n':
                    builder.Append(@"\n");
                    break;
                default:
                    if (!char.IsControl(c) || c == '\t')
                    {
                        builder.Append(c);
                    }

                    break;
            }
        }

        return builder.ToString();
    }

    // Zawijanie (RFC 5545 3.1): najwyżej 75 oktetów w wierszu, kontynuacja zaczyna się spacją (liczoną do limitu).
    internal static void AppendFolded(StringBuilder builder, string line)
    {
        var octets = 0;
        foreach (var rune in line.EnumerateRunes())
        {
            var size = rune.Utf8SequenceLength;
            if (octets + size > MaxLineOctets)
            {
                builder.Append("\r\n ");
                octets = 1;
            }

            builder.Append(rune.ToString());
            octets += size;
        }

        builder.Append("\r\n");
    }
}
