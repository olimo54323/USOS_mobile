using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Tests.Timetable;

public class UsosParitySignalsTests
{
    private static TimetableActivity Activity(DateTime start, ActivityFrequency frequency, ActivityKind kind = ActivityKind.ClassGroup) =>
        new(kind, start, start.AddMinutes(90), new LocalizedText("Zajęcia", "Class")) { Frequency = frequency };

    [Theory]
    [InlineData(ActivityFrequency.EveryFortnightOdd, WeekParity.Odd)]
    [InlineData(ActivityFrequency.EveryFortnightEven, WeekParity.Even)]
    public void From_ZajeciaCoDwaTygodnie_SygnalDlaPoniedzialku(ActivityFrequency frequency, WeekParity expected)
    {
        // Środa 7.10.2026 → tydzień od poniedziałku 5.10.2026.
        var signals = UsosParitySignals.From([Activity(new DateTime(2026, 10, 7, 14, 0, 0), frequency)]);

        Assert.Equal(new[] { new UsosParitySignal(new DateOnly(2026, 10, 5), expected) }, signals);
    }

    [Theory]
    [InlineData(ActivityFrequency.EveryWeek)]
    [InlineData(ActivityFrequency.EveryFortnight)]
    [InlineData(ActivityFrequency.Other)]
    [InlineData(ActivityFrequency.Unknown)]
    public void From_InneCzestotliwosci_BezSygnalu(ActivityFrequency frequency)
    {
        Assert.Empty(UsosParitySignals.From([Activity(new DateTime(2026, 10, 7, 14, 0, 0), frequency)]));
    }

    [Fact]
    public void From_KilkaZajecWTymSamymTygodniu_JedenSygnal()
    {
        var signals = UsosParitySignals.From(
        [
            Activity(new DateTime(2026, 10, 5, 8, 0, 0), ActivityFrequency.EveryFortnightOdd),
            Activity(new DateTime(2026, 10, 9, 12, 0, 0), ActivityFrequency.EveryFortnightOdd),
            Activity(new DateTime(2026, 10, 19, 8, 0, 0), ActivityFrequency.EveryFortnightOdd),
        ]);

        Assert.Equal(
            new[]
            {
                new UsosParitySignal(new DateOnly(2026, 10, 5), WeekParity.Odd),
                new UsosParitySignal(new DateOnly(2026, 10, 19), WeekParity.Odd),
            },
            signals);
    }

    [Fact]
    public void From_DaneZUsos_WyznaczajaParzystoscSemestru()
    {
        // Laboratorium „nieparzyste” w tygodniu 2 → semestr zaczyna się od tygodnia parzystego.
        var signals = UsosParitySignals.From([Activity(new DateTime(2026, 10, 7, 14, 0, 0), ActivityFrequency.EveryFortnightOdd)]);

        var week1 = WeekParityResolver.Resolve(new DateOnly(2026, 10, 1), ParitySetting.Auto, signals);

        Assert.Equal((WeekParity.Even, ParitySource.Usos), (week1.Parity, week1.Source));
    }
}
