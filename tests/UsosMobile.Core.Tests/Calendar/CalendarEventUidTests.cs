using UsosMobile.Core.Calendar;
using UsosMobile.Core.Timetable;
using static UsosMobile.Core.Tests.Timetable.CustomTestData;
using static UsosMobile.Core.Tests.Timetable.HideTestData;

namespace UsosMobile.Core.Tests.Calendar;

public class CalendarEventUidTests
{
    [Fact]
    public void Of_StalyFormat()
    {
        var uid = CalendarEventUid.Of(Class());

        Assert.Matches("^[0-9a-f]{32}@usosmobile$", uid);
        Assert.Equal(uid, CalendarEventUid.Of(Class()));
    }

    [Fact]
    public void Of_ZajeciaGrupy_JednostkaGrupaIPoczatek()
    {
        var uid = CalendarEventUid.Of(Class());

        // classgroup i classgroup2 tego samego terminu to te same zajęcia; sala i notatka nie mają znaczenia.
        Assert.Equal(uid, CalendarEventUid.Of(Class(kind: ActivityKind.ClassGroupConfirmed)));
        Assert.Equal(uid, CalendarEventUid.Of(Class() with { RoomNumber = "335", Note = "x" }));
        Assert.NotEqual(uid, CalendarEventUid.Of(Class(group: "2")));
        Assert.NotEqual(uid, CalendarEventUid.Of(Class(unit: "201")));
        Assert.NotEqual(uid, CalendarEventUid.Of(Class(start: Wednesday10.AddDays(7))));
    }

    [Fact]
    public void Of_ZajeciaWlasne_IdentyfikatorIDzien()
    {
        var weekly = Consultation(RepeatKind.Weekly);
        var uid = CalendarEventUid.Of(weekly.ToActivity(Wednesday));

        // Zmiana godzin całych zajęć własnych nie zmienia identyfikatora terminu.
        Assert.Equal(uid, CalendarEventUid.Of((weekly with { StartTime = new TimeOnly(14, 0), EndTime = new TimeOnly(15, 0) }).ToActivity(Wednesday)));
        Assert.NotEqual(uid, CalendarEventUid.Of(weekly.ToActivity(Wednesday.AddDays(7))));
        Assert.NotEqual(uid, CalendarEventUid.Of((weekly with { Id = 6 }).ToActivity(Wednesday)));
    }

    [Fact]
    public void Of_InneZajecia_RodzajPrzedmiotINazwa()
    {
        var meeting = Meeting(Wednesday10);

        Assert.Equal(CalendarEventUid.Of(meeting), CalendarEventUid.Of(Meeting(Wednesday10)));
        Assert.NotEqual(CalendarEventUid.Of(meeting), CalendarEventUid.Of(Meeting(Wednesday10, "Zebranie")));
        Assert.NotEqual(CalendarEventUid.Of(meeting), CalendarEventUid.Of(Meeting(Wednesday10.AddHours(2))));
    }

    [Fact]
    public void PrzeniesionyTermin_ZachowujeIdentyfikator()
    {
        var original = Class();
        var moved = ActivityOverride.ForOccurrence(original, original with { Start = Wednesday10.AddDays(1), End = Wednesday10.AddDays(1).AddMinutes(90) });

        var week = TimetableComposer.ComposeWeek(Monday, [original], [], [moved], [], Parity);

        var shown = Assert.Single(week);
        Assert.Equal(Wednesday10.AddDays(1), shown.Activity.Start);
        Assert.Equal(CalendarEventUid.Of(original), CalendarEventUid.Of(shown.Original));
    }
}
