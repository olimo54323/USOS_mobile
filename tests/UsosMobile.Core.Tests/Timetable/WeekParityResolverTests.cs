using UsosMobile.Core.Timetable;

namespace UsosMobile.Core.Tests.Timetable;

public class WeekParityResolverTests
{
    // Semestr zimowy 2026/2027: tydzień 1 = 28.09–4.10.2026, tydzień 2 od 5.10, tydzień 3 od 12.10, tydzień 4 od 19.10.
    private static readonly DateOnly Week1 = new(2026, 10, 1);
    private static readonly DateOnly Week2Monday = new(2026, 10, 5);
    private static readonly DateOnly Week3Monday = new(2026, 10, 12);
    private static readonly DateOnly Week4Monday = new(2026, 10, 19);

    private static UsosParitySignal Signal(DateOnly day, WeekParity parity) => new(day, parity);

    [Fact]
    public void Resolve_BezDanych_Tydzien1Nieparzysty()
    {
        var week1 = WeekParityResolver.Resolve(Week1, ParitySetting.Auto, []);
        var week2 = WeekParityResolver.Resolve(Week2Monday, ParitySetting.Auto, []);

        Assert.Equal((1, WeekParity.Odd, ParitySource.Default), (week1.Number, week1.Parity, week1.Source));
        Assert.Equal((2, WeekParity.Even, ParitySource.Default), (week2.Number, week2.Parity, week2.Source));
        Assert.Equal(new DateOnly(2026, 9, 28), week1.Monday);
        Assert.Equal("2026-Z", week1.Semester.Id);
    }

    [Fact]
    public void Resolve_UsosZgodnyZDomyslna_ZrodloUsos()
    {
        var week = WeekParityResolver.Resolve(Week1, ParitySetting.Auto, [Signal(Week2Monday, WeekParity.Even)]);

        Assert.Equal((WeekParity.Odd, ParitySource.Usos), (week.Parity, week.Source));
    }

    [Fact]
    public void Resolve_UsosWidziTydzien2JakoNieparzysty_SemestrOdParzystego()
    {
        // Dzień w środku tygodnia też wskazuje cały tydzień.
        var signals = new[] { Signal(Week2Monday.AddDays(2), WeekParity.Odd) };

        var week1 = WeekParityResolver.Resolve(Week1, ParitySetting.Auto, signals);
        var week2 = WeekParityResolver.Resolve(Week2Monday, ParitySetting.Auto, signals);

        Assert.Equal((WeekParity.Even, ParitySource.Usos), (week1.Parity, week1.Source));
        Assert.Equal(WeekParity.Odd, week2.Parity);
    }

    [Fact]
    public void Resolve_SprzeczneDane_WygrywaWiekszosc()
    {
        var signals = new[]
        {
            Signal(Week2Monday, WeekParity.Odd),   // start od parzystego
            Signal(Week3Monday, WeekParity.Even),  // start od parzystego
            Signal(Week4Monday, WeekParity.Even),  // start od nieparzystego
        };

        var week = WeekParityResolver.Resolve(Week1, ParitySetting.Auto, signals);

        Assert.Equal((WeekParity.Even, ParitySource.Usos), (week.Parity, week.Source));
    }

    [Fact]
    public void Resolve_Remis_ZasadaDomyslna()
    {
        var signals = new[]
        {
            Signal(Week2Monday, WeekParity.Odd),  // start od parzystego
            Signal(Week3Monday, WeekParity.Odd),  // start od nieparzystego
        };

        var week = WeekParityResolver.Resolve(Week1, ParitySetting.Auto, signals);

        Assert.Equal((WeekParity.Odd, ParitySource.Default), (week.Parity, week.Source));
    }

    [Fact]
    public void Resolve_PowtorzonySygnal_LiczonyRaz()
    {
        var signals = new[]
        {
            Signal(Week2Monday, WeekParity.Odd),
            Signal(Week2Monday.AddDays(1), WeekParity.Odd),
            Signal(Week3Monday, WeekParity.Odd),
        };

        var week = WeekParityResolver.Resolve(Week1, ParitySetting.Auto, signals);

        Assert.Equal(ParitySource.Default, week.Source);
    }

    [Fact]
    public void Resolve_SygnalZInnegoSemestru_Pomijany()
    {
        // 1.03.2027 to tydzień 1 semestru letniego – nie dotyczy zimowego.
        var week = WeekParityResolver.Resolve(Week1, ParitySetting.Auto, [Signal(new DateOnly(2027, 3, 1), WeekParity.Even)]);

        Assert.Equal((WeekParity.Odd, ParitySource.Default), (week.Parity, week.Source));
    }

    [Theory]
    [InlineData(ParitySetting.StartsOdd, WeekParity.Odd)]
    [InlineData(ParitySetting.StartsEven, WeekParity.Even)]
    public void Resolve_BezDanychZUsos_UstawienieUzytkownika(ParitySetting setting, WeekParity expectedWeek1)
    {
        var week1 = WeekParityResolver.Resolve(Week1, setting, []);

        Assert.Equal((expectedWeek1, ParitySource.Manual), (week1.Parity, week1.Source));
    }

    [Theory]
    [InlineData(ParitySetting.StartsOdd)]
    [InlineData(ParitySetting.StartsEven)]
    public void Resolve_UsosPrzedUstawieniemUzytkownika(ParitySetting setting)
    {
        // USOS: tydzień 2 nieparzysty, więc semestr od parzystego – niezależnie od ustawienia.
        var week1 = WeekParityResolver.Resolve(Week1, setting, [Signal(Week2Monday, WeekParity.Odd)]);

        Assert.Equal((WeekParity.Even, ParitySource.Usos), (week1.Parity, week1.Source));
    }

    [Fact]
    public void Resolve_RemisWUsos_UstawienieUzytkownika()
    {
        var signals = new[]
        {
            Signal(Week2Monday, WeekParity.Odd),  // start od parzystego
            Signal(Week3Monday, WeekParity.Odd),  // start od nieparzystego
        };

        var week1 = WeekParityResolver.Resolve(Week1, ParitySetting.StartsEven, signals);

        Assert.Equal((WeekParity.Even, ParitySource.Manual), (week1.Parity, week1.Source));
    }

    [Fact]
    public void Resolve_PrzerwyNiePrzesuwajaNumeracji()
    {
        // 7.01.2027 – po przerwie świątecznej: tydzień 15 (od 4.01.2027), nieparzysty.
        var week = WeekParityResolver.Resolve(new DateOnly(2027, 1, 7), ParitySetting.Auto, []);

        Assert.Equal((15, WeekParity.Odd), (week.Number, week.Parity));
    }
}
