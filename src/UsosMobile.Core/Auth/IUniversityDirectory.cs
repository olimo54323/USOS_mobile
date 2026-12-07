namespace UsosMobile.Core.Auth;

/// <summary>Uczelnia na liście wyboru przy logowaniu.</summary>
/// <param name="Id">Stały identyfikator, np. <c>polsl</c> (zapamiętywany jako wybór użytkownika).</param>
/// <param name="Name">Nazwa wyświetlana, np. „Politechnika Śląska w Gliwicach”.</param>
public sealed record UniversityChoice(string Id, string Name);

/// <summary>
/// Uczelnie, na które można się zalogować (w aplikacji: z konfiguracji USOS wbudowanej w aplikację).
/// </summary>
public interface IUniversityDirectory
{
    /// <summary>Czy konfiguracja USOS (klucz konsumenta) jest poprawna; bez niej logowanie jest niemożliwe.</summary>
    bool IsConfigured { get; }

    /// <summary>Uczelnie w kolejności z konfiguracji; puste, gdy <see cref="IsConfigured"/> jest fałszywe.</summary>
    IReadOnlyList<UniversityChoice> Universities { get; }

    /// <summary>Identyfikator uczelni zaznaczonej, zanim użytkownik coś wybierze; <see langword="null"/> bez konfiguracji.</summary>
    string? DefaultUniversityId { get; }
}
