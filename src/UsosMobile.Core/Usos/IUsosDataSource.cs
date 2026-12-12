using UsosMobile.Core.Timetable;

namespace UsosMobile.Core.Usos;

/// <summary>
/// Dane z USOS dla zalogowanego użytkownika (implementacja w projekcie Api). Każde wywołanie idzie do USOS;
/// cache jest warstwę wyżej, w repozytoriach.
/// </summary>
/// <remarks>
/// Zapytania podpisuje sesja z <see cref="Auth.AuthService"/>. Odrzucony token (401) kończy sesję
/// (<see cref="Auth.AuthService.HandleUnauthorizedAsync"/>), a wyjątek idzie dalej do wywołującego.
/// </remarks>
public interface IUsosDataSource
{
    /// <summary>Dane zalogowanego użytkownika.</summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Użytkownik nie jest zalogowany.</exception>
    Task<UserProfile> GetCurrentUserAsync(CancellationToken cancellationToken = default);

    /// <summary>Cykle dydaktyczne w kolejności z USOS (od najstarszego).</summary>
    /// <param name="activeOnly">Tylko aktywne cykle.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Użytkownik nie jest zalogowany.</exception>
    Task<IReadOnlyList<AcademicTerm>> GetTermsAsync(bool activeOnly, CancellationToken cancellationToken = default);

    /// <summary>
    /// Plan zajęć studenta (<c>services/tt/student</c>) od dnia <paramref name="start"/> przez
    /// <paramref name="days"/> dni, w kolejności z USOS.
    /// </summary>
    /// <param name="start">Pierwszy dzień.</param>
    /// <param name="days">Liczba dni, od 1 do 7 (USOS nie przyjmuje więcej).</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="days"/> poza zakresem 1–7.</exception>
    /// <exception cref="InvalidOperationException">Użytkownik nie jest zalogowany.</exception>
    Task<IReadOnlyList<TimetableActivity>> GetStudentTimetableAsync(
        DateOnly start,
        int days,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Przedmioty użytkownika z aktywnych cykli (<c>services/courses/user</c>), bez powtórzeń, w kolejności z USOS.
    /// </summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Użytkownik nie jest zalogowany.</exception>
    Task<IReadOnlyList<UserCourse>> GetUserCoursesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Adres subskrypcji kalendarza z najbliższymi zajęciami (<c>services/tt/upcoming_share</c>, schemat <c>webcal</c>).
    /// Adres zawiera sekretny klucz: kto go ma, widzi plan – nie zapisujemy go ani nie logujemy.
    /// </summary>
    /// <param name="language">Język kalendarza: <c>pl</c> albo <c>en</c>.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Użytkownik nie jest zalogowany albo USOS nie zwrócił adresu.</exception>
    Task<Uri> GetTimetableShareUrlAsync(string language, CancellationToken cancellationToken = default);
}
