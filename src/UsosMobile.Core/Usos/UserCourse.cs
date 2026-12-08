namespace UsosMobile.Core.Usos;

/// <summary>Przedmiot, na który zapisany jest użytkownik (<c>services/courses/user</c>).</summary>
/// <param name="CourseId">Identyfikator przedmiotu.</param>
/// <param name="Name">Nazwa przedmiotu.</param>
/// <param name="TermId">Cykl dydaktyczny, np. <c>2026/2027-Z</c>.</param>
public sealed record UserCourse(string CourseId, LocalizedText Name, string TermId);
