namespace UsosMobile.Core.Usos;

/// <summary>Cykl dydaktyczny (semestr lub rok akademicki) z USOS (<c>services/terms/terms_index</c>).</summary>
/// <param name="Id">Identyfikator cyklu, np. <c>2025Z</c>.</param>
/// <param name="Name">Nazwa w dwóch językach.</param>
/// <param name="StartDate">Pierwszy dzień cyklu.</param>
/// <param name="EndDate">Ostatni dzień zajęć.</param>
/// <param name="FinishDate">Ostatni dzień cyklu (po sesji).</param>
/// <param name="IsActive">Czy cykl jest aktywny w USOS.</param>
public sealed record AcademicTerm(
    string Id,
    LocalizedText Name,
    DateOnly StartDate,
    DateOnly EndDate,
    DateOnly FinishDate,
    bool IsActive);
