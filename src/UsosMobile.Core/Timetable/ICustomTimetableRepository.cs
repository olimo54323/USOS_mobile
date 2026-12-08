namespace UsosMobile.Core.Timetable;

/// <summary>
/// Zapis zajęć własnych i zmian terminów osoby (implementacja w Storage). Dane należą do osoby
/// (<c>ownerKey</c> w metodach), nie do sesji – wylogowanie ich nie usuwa.
/// </summary>
public interface ICustomTimetableRepository
{
    /// <summary>Zajęcia własne osoby w kolejności dodania.</summary>
    /// <param name="ownerKey">Klucz osoby (<c>uczelnia/użytkownik</c>).</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<IReadOnlyList<CustomActivity>> GetActivitiesAsync(string ownerKey, CancellationToken cancellationToken = default);

    /// <summary>Dodaje (<see cref="CustomActivity.Id"/> = 0) albo zapisuje zmienione zajęcia; zwraca je z identyfikatorem.</summary>
    /// <param name="ownerKey">Klucz osoby.</param>
    /// <param name="activity">Zajęcia.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<CustomActivity> SaveActivityAsync(string ownerKey, CustomActivity activity, CancellationToken cancellationToken = default);

    /// <summary>Usuwa zajęcia własne razem z ich zmianami terminów.</summary>
    /// <param name="ownerKey">Klucz osoby.</param>
    /// <param name="id">Identyfikator zajęć.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task RemoveActivityAsync(string ownerKey, long id, CancellationToken cancellationToken = default);

    /// <summary>Zmiany terminów osoby w kolejności dodania.</summary>
    /// <param name="ownerKey">Klucz osoby.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<IReadOnlyList<ActivityOverride>> GetOverridesAsync(string ownerKey, CancellationToken cancellationToken = default);

    /// <summary>Dodaje (<see cref="ActivityOverride.Id"/> = 0) albo zapisuje zmienioną zmianę; zwraca ją z identyfikatorem.</summary>
    /// <param name="ownerKey">Klucz osoby.</param>
    /// <param name="change">Zmiana.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<ActivityOverride> SaveOverrideAsync(string ownerKey, ActivityOverride change, CancellationToken cancellationToken = default);

    /// <summary>Usuwa zmianę (przywraca oryginał).</summary>
    /// <param name="ownerKey">Klucz osoby.</param>
    /// <param name="id">Identyfikator zmiany.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task RemoveOverrideAsync(string ownerKey, long id, CancellationToken cancellationToken = default);
}
