namespace UsosMobile.Core.Timetable;

/// <summary>
/// Plan zajęć w trybie „najpierw cache”: odczyt z bazy na telefonie jest natychmiastowy i działa bez sieci,
/// a odświeżenie pobiera tydzień z USOS i zapisuje go w bazie (implementacja w projekcie Storage).
/// </summary>
/// <remarks>
/// Cache należy do bieżącej sesji: wylogowanie i wygaśnięcie sesji go czyszczą, więc inna osoba logująca
/// się na tym telefonie nie zobaczy cudzego planu.
/// </remarks>
public interface ITimetableRepository
{
    /// <summary>Tydzień z bazy albo <see langword="null"/>, gdy go nie pobrano (bez sieci).</summary>
    /// <param name="monday">Dowolny dzień tygodnia; liczy się jego poniedziałek.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<CachedWeek?> GetCachedWeekAsync(DateOnly monday, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pobiera tydzień z USOS (poniedziałek–niedziela), zapisuje go w bazie i zwraca. Przy błędzie wyjątek
    /// idzie do wywołującego, a zapisany wcześniej tydzień zostaje bez zmian.
    /// </summary>
    /// <param name="monday">Dowolny dzień tygodnia; liczy się jego poniedziałek.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Użytkownik nie jest zalogowany.</exception>
    Task<CachedWeek> RefreshWeekAsync(DateOnly monday, CancellationToken cancellationToken = default);

    /// <summary>Usuwa cały zapisany plan.</summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task ClearAsync(CancellationToken cancellationToken = default);
}
