namespace UsosMobile.Core.Timetable;

/// <summary>
/// Numer i parzystość tygodnia semestru. Kolejność źródeł: najpierw dane z USOS (większość sygnałów
/// z tego semestru – tak ustalili planiści), gdy ich brak – ustawienie użytkownika, a bez niego zasada
/// domyślna: tydzień 1 nieparzysty.
/// </summary>
/// <remarks>
/// Parzystość jest względna wobec początku semestru, nie wobec numeru tygodnia w kalendarzu: tydzień
/// z 1.10.2026 jest w kalendarzu ISO czterdziesty, a w semestrze pierwszy. Przerwy nie przesuwają numeracji.
/// Zajęć z USOS ta parzystość nie zmienia – ich daty wylicza USOS; służy nagłówkowi planu, regułom
/// ukrycia i zajęciom własnym.
/// </remarks>
public static class WeekParityResolver
{
    /// <summary>Tydzień semestru dla dnia.</summary>
    /// <param name="date">Dowolny dzień.</param>
    /// <param name="setting">Ustawienie parzystości dla semestru tego dnia (działa, gdy USOS nie rozstrzyga).</param>
    /// <param name="usosSignals">Sygnały z USOS (<see cref="UsosParitySignals"/>); z innych semestrów są pomijane.</param>
    public static SemesterWeek Resolve(DateOnly date, ParitySetting setting, IEnumerable<UsosParitySignal> usosSignals)
    {
        ArgumentNullException.ThrowIfNull(usosSignals);

        var semester = SemesterCalendar.For(date);
        var number = semester.WeekNumberOf(date);
        var (startsEven, source) = FromUsos(semester, usosSignals) switch
        {
            { } fromUsos => (fromUsos, ParitySource.Usos),
            null => setting switch
            {
                ParitySetting.StartsOdd => (false, ParitySource.Manual),
                ParitySetting.StartsEven => (true, ParitySource.Manual),
                _ => (false, ParitySource.Default),
            },
        };

        // Przy starcie od nieparzystego tygodnie o numerach nieparzystych są nieparzyste; przy starcie
        // od parzystego – odwrotnie.
        var parity = (number % 2 == 1) != startsEven ? WeekParity.Odd : WeekParity.Even;
        return new SemesterWeek(semester, number, WeekStart.Of(date), parity, source);
    }

    // Czy według USOS semestr zaczyna się od tygodnia parzystego; null, gdy USOS nie rozstrzyga.
    private static bool? FromUsos(Semester semester, IEnumerable<UsosParitySignal> signals)
    {
        var startsEvenVotes = 0;
        var startsOddVotes = 0;
        var normalized = signals.Select(signal => signal with { WeekMonday = WeekStart.Of(signal.WeekMonday) }).Distinct();
        foreach (var signal in normalized)
        {
            if (!semester.Contains(signal.WeekMonday))
            {
                continue;
            }

            // Tydzień o numerze nieparzystym widziany przez USOS jako parzysty (lub odwrotnie)
            // oznacza semestr zaczynający się od tygodnia parzystego.
            var weekNumberIsOdd = semester.WeekNumberOf(signal.WeekMonday) % 2 == 1;
            if ((signal.Parity == WeekParity.Even) == weekNumberIsOdd)
            {
                startsEvenVotes++;
            }
            else
            {
                startsOddVotes++;
            }
        }

        // Sprzeczne dane: wygrywa większość, a remis (także brak danych) nie rozstrzyga.
        if (startsEvenVotes == startsOddVotes)
        {
            return null;
        }

        return startsEvenVotes > startsOddVotes;
    }
}
