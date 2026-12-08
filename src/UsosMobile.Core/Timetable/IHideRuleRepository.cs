namespace UsosMobile.Core.Timetable;

/// <summary>
/// Trwały zapis reguł ukrycia. Reguły należą do użytkownika (<c>ownerKey</c> = uczelnia/identyfikator
/// użytkownika) i zostają po wylogowaniu – wracają po ponownym zalogowaniu tej samej osoby.
/// </summary>
public interface IHideRuleRepository
{
    /// <summary>Reguły użytkownika w kolejności utworzenia.</summary>
    /// <param name="ownerKey">Właściciel.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<IReadOnlyList<HideRule>> GetAsync(string ownerKey, CancellationToken cancellationToken = default);

    /// <summary>Zapisuje regułę i zwraca ją z nadanym <see cref="HideRule.Id"/>.</summary>
    /// <param name="ownerKey">Właściciel.</param>
    /// <param name="rule">Reguła.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task<HideRule> AddAsync(string ownerKey, HideRule rule, CancellationToken cancellationToken = default);

    /// <summary>Usuwa regułę użytkownika (cudzej nie usuwa; brak reguły – nic się nie dzieje).</summary>
    /// <param name="ownerKey">Właściciel.</param>
    /// <param name="id">Identyfikator reguły.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    Task RemoveAsync(string ownerKey, long id, CancellationToken cancellationToken = default);
}
