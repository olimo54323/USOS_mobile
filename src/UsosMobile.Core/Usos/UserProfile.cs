namespace UsosMobile.Core.Usos;

/// <summary>Dane zalogowanego użytkownika z USOS (<c>services/users/user</c>).</summary>
/// <param name="Id">Identyfikator użytkownika w USOS.</param>
/// <param name="FirstName">Imię.</param>
/// <param name="LastName">Nazwisko.</param>
/// <param name="StudentNumber">Numer albumu; <see langword="null"/>, gdy użytkownik nie jest studentem lub USOS go nie udostępnia.</param>
public sealed record UserProfile(string Id, string FirstName, string LastName, string? StudentNumber)
{
    /// <summary>Imię i nazwisko do wyświetlenia.</summary>
    public string FullName => $"{FirstName} {LastName}".Trim();
}
