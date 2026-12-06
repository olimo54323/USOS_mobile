namespace UsosMobile.Api.Configuration;

/// <summary>
/// Konfiguracja USOS: uczelnie, na które można się zalogować, i uczelnia wybrana domyślnie.
/// </summary>
/// <param name="Universities">Uczelnie w kolejności z pliku (co najmniej jedna, unikalne <c>Id</c>).</param>
/// <param name="DefaultUniversity">Uczelnia zaznaczona na liście, zanim użytkownik coś wybierze.</param>
public sealed record UsosOptions(IReadOnlyList<UsosUniversity> Universities, UsosUniversity DefaultUniversity)
{
    /// <summary>Uczelnia o podanym <c>Id</c> (wielkość liter bez znaczenia) albo domyślna, gdy takiej nie ma.</summary>
    /// <param name="id">Identyfikator, np. zapamiętany wybór użytkownika; <c>null</c> daje uczelnię domyślną.</param>
    /// <remarks>Zapamiętana uczelnia mogła zniknąć z pliku w nowej wersji aplikacji – wtedy wracamy do domyślnej.</remarks>
    public UsosUniversity Find(string? id) =>
        Universities.FirstOrDefault(u => string.Equals(u.Id, id, StringComparison.OrdinalIgnoreCase))
        ?? DefaultUniversity;

    /// <summary>Opis z identyfikatorami i adresami uczelni, bez kluczy i sekretów.</summary>
    public override string ToString() =>
        $"UsosOptions {{ DefaultUniversity = {DefaultUniversity.Id}, Universities = [{string.Join(", ", Universities.Select(u => $"{u.Id} ({u.BaseUrl})"))}] }}";
}
