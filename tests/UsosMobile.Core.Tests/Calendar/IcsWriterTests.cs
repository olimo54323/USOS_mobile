using System.Text;
using UsosMobile.Core.Calendar;

namespace UsosMobile.Core.Tests.Calendar;

public class IcsWriterTests
{
    private static readonly DateTimeOffset Stamp = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static CalendarEvent Lab() =>
        new("abc@usosmobile", new DateTime(2026, 10, 7, 10, 15, 0), new DateTime(2026, 10, 7, 11, 45, 0), "Platforma .NET (Laboratorium)")
        {
            Location = "334, Budynek A (BU/0022)",
            Description = "Laboratorium\nGrupa 2",
            Url = new Uri("https://teams.example/x"),
        };

    // Wiersz pola po rozwinięciu zawijania.
    private static string Field(string ics, string name) =>
        ics.Replace("\r\n ", "", StringComparison.Ordinal)
            .Split("\r\n")
            .Single(line => line.StartsWith(name + ":", StringComparison.Ordinal) || line.StartsWith(name + ";", StringComparison.Ordinal));

    [Fact]
    public void Write_CalyPlik()
    {
        var expected = string.Join("\r\n", new[]
        {
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//UsosMobile//Plan zajec//PL",
            "CALSCALE:GREGORIAN",
            "METHOD:PUBLISH",
            "X-WR-CALNAME:Plan zajęć (USOS)",
            "X-WR-TIMEZONE:Europe/Warsaw",
            "BEGIN:VTIMEZONE",
            "TZID:Europe/Warsaw",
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
            "BEGIN:VEVENT",
            "UID:abc@usosmobile",
            "DTSTAMP:20261212T100000Z",
            "DTSTART;TZID=Europe/Warsaw:20261007T101500",
            "DTEND;TZID=Europe/Warsaw:20261007T114500",
            "SUMMARY:Platforma .NET (Laboratorium)",
            @"LOCATION:334\, Budynek A (BU/0022)",
            @"DESCRIPTION:Laboratorium\nGrupa 2",
            "URL:https://teams.example/x",
            "END:VEVENT",
            "END:VCALENDAR",
        }) + "\r\n";

        Assert.Equal(expected, IcsWriter.Write([Lab()], "Plan zajęć (USOS)", Stamp));
    }

    [Fact]
    public void Write_BezPolOpcjonalnych()
    {
        var ics = IcsWriter.Write([Lab() with { Location = " ", Description = null, Url = null }], "Plan", Stamp);

        Assert.DoesNotContain("LOCATION", ics);
        Assert.DoesNotContain("DESCRIPTION", ics);
        Assert.DoesNotContain("URL:", ics);
    }

    [Fact]
    public void Write_ZnakiSpecjalneZUcieczka()
    {
        var ics = IcsWriter.Write([Lab() with { Summary = "a,b;c\\d\r\ne\nf\rg\u0007h\ti" }], "Plan; zimowy, 2026", Stamp);

        Assert.Equal(@"SUMMARY:a\,b\;c\\d\ne\nf\ngh" + "\ti", Field(ics, "SUMMARY"));
        Assert.Equal(@"X-WR-CALNAME:Plan\; zimowy\, 2026", Field(ics, "X-WR-CALNAME"));
    }

    [Fact]
    public void Write_WierszeCrlf()
    {
        var ics = IcsWriter.Write([Lab()], "Plan", Stamp);

        Assert.EndsWith("\r\n", ics);
        Assert.DoesNotContain('\n', ics.Replace("\r\n", "", StringComparison.Ordinal));
        Assert.DoesNotContain('\r', ics.Replace("\r\n", "", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("ż", 100)]
    [InlineData("😀", 40)]
    [InlineData("a", 200)]
    public void Write_ZawijanieDo75OktetowBezDzieleniaZnakow(string character, int count)
    {
        var summary = string.Concat(Enumerable.Repeat(character, count));

        var ics = IcsWriter.Write([Lab() with { Summary = summary }], "Plan", Stamp);

        var lines = ics.Split("\r\n");
        Assert.All(lines, line => Assert.True(Encoding.UTF8.GetByteCount(line) <= 75, line));
        Assert.Contains(lines, line => line.StartsWith(' '));
        Assert.DoesNotContain('�', ics);
        Assert.Equal("SUMMARY:" + summary, Field(ics, "SUMMARY"));
    }

    [Fact]
    public void Write_ZmianaCzasu_GodzinyLokalneZeStrefa()
    {
        // 25.10.2026 koniec czasu letniego: zajęcia o 8:15 przed i po zmianie zostają o 8:15 czasu Warszawy.
        var before = Lab() with { Start = new DateTime(2026, 10, 23, 8, 15, 0), End = new DateTime(2026, 10, 23, 9, 45, 0) };
        var after = Lab() with { Uid = "def@usosmobile", Start = new DateTime(2026, 10, 26, 8, 15, 0), End = new DateTime(2026, 10, 26, 9, 45, 0) };

        var ics = IcsWriter.Write([before, after], "Plan", Stamp);

        Assert.Contains("\r\nDTSTART;TZID=Europe/Warsaw:20261023T081500\r\n", ics);
        Assert.Contains("\r\nDTSTART;TZID=Europe/Warsaw:20261026T081500\r\n", ics);
        Assert.Single(ics.Split("\r\n"), line => line == "BEGIN:VTIMEZONE");
    }

    [Fact]
    public void Fingerprint_NiezaleznyOdChwiliZalezyOdTresci()
    {
        Assert.NotEqual(IcsWriter.Write([Lab()], "Plan", Stamp), IcsWriter.Write([Lab()], "Plan", Stamp.AddDays(1)));
        Assert.Equal(IcsWriter.Fingerprint([Lab()], "Plan"), IcsWriter.Fingerprint([Lab()], "Plan"));
        Assert.NotEqual(IcsWriter.Fingerprint([Lab()], "Plan"), IcsWriter.Fingerprint([Lab() with { Location = "335" }], "Plan"));
        Assert.NotEqual(IcsWriter.Fingerprint([Lab()], "Plan"), IcsWriter.Fingerprint([], "Plan"));
    }
}
