namespace UsosMobile.Core.Timetable;

/// <summary>Wyciąga z planu USOS informację, które tygodnie USOS uważa za nieparzyste, a które za parzyste.</summary>
/// <remarks>
/// Planiści przypisują grupom częstotliwość „co dwa tygodnie, nieparzyste/parzyste”, a USOS generuje
/// z niej daty zajęć. Tydzień z takimi zajęciami mówi więc, jaką parzystość ma według USOS. Czy USOS PolSl
/// zwraca pole <c>frequency</c> – do sprawdzenia na żywym API; bez niego sygnałów nie ma i działa zasada
/// domyślna.
/// </remarks>
public static class UsosParitySignals
{
    /// <summary>Sygnały parzystości bez powtórzeń, w kolejności pierwszego wystąpienia.</summary>
    /// <param name="activities">Zajęcia z USOS.</param>
    public static IReadOnlyList<UsosParitySignal> From(IEnumerable<TimetableActivity> activities)
    {
        ArgumentNullException.ThrowIfNull(activities);

        var seen = new HashSet<UsosParitySignal>();
        var signals = new List<UsosParitySignal>();
        foreach (var activity in activities)
        {
            WeekParity? parity = activity.Frequency switch
            {
                ActivityFrequency.EveryFortnightOdd => WeekParity.Odd,
                ActivityFrequency.EveryFortnightEven => WeekParity.Even,
                _ => null,
            };

            if (parity is { } value)
            {
                var signal = new UsosParitySignal(WeekStart.Of(DateOnly.FromDateTime(activity.Start)), value);
                if (seen.Add(signal))
                {
                    signals.Add(signal);
                }
            }
        }

        return signals;
    }
}
