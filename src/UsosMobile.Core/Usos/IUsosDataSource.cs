namespace UsosMobile.Core.Usos;

/// <summary>
/// Dane z USOS dla zalogowanego użytkownika (implementacja w projekcie Api; bez cache – cache dochodzi w E4).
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
}
