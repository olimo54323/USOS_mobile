namespace UsosMobile.Api.Data;

/// <summary>Odpowiedź <c>users/user</c> dla pól <c>id|first_name|last_name|student_number</c>.</summary>
/// <param name="Id">Identyfikator użytkownika.</param>
/// <param name="FirstName">Imię.</param>
/// <param name="LastName">Nazwisko.</param>
/// <param name="StudentNumber">Numer albumu (może być <c>null</c>).</param>
internal sealed record UserDto(string Id, string FirstName, string LastName, string? StudentNumber);

/// <summary>Typ <c>LangDict</c> USOS: tekst po polsku i angielsku (każdy może być <c>null</c>).</summary>
/// <param name="Pl">Tekst po polsku.</param>
/// <param name="En">Tekst po angielsku.</param>
internal sealed record LangDictDto(string? Pl, string? En);

/// <summary>Element odpowiedzi <c>terms/terms_index</c>; daty w formacie <c>yyyy-mm-dd</c>.</summary>
/// <param name="Id">Identyfikator cyklu.</param>
/// <param name="Name">Nazwa cyklu.</param>
/// <param name="StartDate">Data rozpoczęcia.</param>
/// <param name="EndDate">Data zakończenia zajęć.</param>
/// <param name="FinishDate">Data zakończenia cyklu.</param>
/// <param name="IsActive">Czy cykl jest aktywny.</param>
internal sealed record TermDto(
    string Id,
    LangDictDto? Name,
    string StartDate,
    string EndDate,
    string FinishDate,
    bool IsActive);
