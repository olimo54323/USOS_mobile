using UsosMobile.Core.Auth;

namespace UsosMobile.Core.Timetable;

/// <summary>
/// Reguły ukrycia zalogowanej osoby: odczyt z pamięci po pierwszym wczytaniu, dodawanie, usuwanie i zdarzenie
/// <see cref="Changed"/> – wspólne dla ekranu planu i listy ukrytych.
/// </summary>
/// <remarks>Zmiana logowania zapomina wczytane reguły (następna osoba ma swoje).</remarks>
public sealed class HideRuleService
{
    private readonly IHideRuleRepository _repository;
    private readonly CurrentUserKey _userKey;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _owner;
    private List<HideRule>? _rules;

    /// <summary>Tworzy usługę i zaczyna śledzić logowanie.</summary>
    /// <param name="repository">Zapis reguł.</param>
    /// <param name="userKey">Właściciel reguł.</param>
    /// <param name="auth">Sesja.</param>
    public HideRuleService(IHideRuleRepository repository, CurrentUserKey userKey, AuthService auth)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(userKey);
        ArgumentNullException.ThrowIfNull(auth);

        _repository = repository;
        _userKey = userKey;
        auth.StateChanged += (_, _) => Forget();
    }

    /// <summary>Reguły się zmieniły (dodanie, usunięcie, inna osoba).</summary>
    public event EventHandler? Changed;

    /// <summary>Reguły zalogowanej osoby; bez sesji – pusta lista.</summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    public async Task<IReadOnlyList<HideRule>> GetAsync(CancellationToken cancellationToken = default)
    {
        var owner = await _userKey.GetAsync(cancellationToken).ConfigureAwait(false);
        if (owner is null)
        {
            return [];
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_rules is null || _owner != owner)
            {
                _rules = [.. await _repository.GetAsync(owner, cancellationToken).ConfigureAwait(false)];
                _owner = owner;
            }

            return [.. _rules];
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Zapisuje regułę i zwraca ją z identyfikatorem.</summary>
    /// <param name="rule">Reguła.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Brak sesji.</exception>
    public async Task<HideRule> AddAsync(HideRule rule, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rule);

        var owner = await _userKey.GetAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Ukrywanie zajęć wymaga zalogowania.");

        HideRule saved;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            saved = await _repository.AddAsync(owner, rule, cancellationToken).ConfigureAwait(false);
            if (_rules is not null && _owner == owner)
            {
                _rules.Add(saved);
            }
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return saved;
    }

    /// <summary>Usuwa regułę (przywraca ukryte nią zajęcia).</summary>
    /// <param name="rule">Reguła z <see cref="HideRule.Id"/>.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    public async Task RemoveAsync(HideRule rule, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rule);

        var owner = await _userKey.GetAsync(cancellationToken).ConfigureAwait(false);
        if (owner is null)
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _repository.RemoveAsync(owner, rule.Id, cancellationToken).ConfigureAwait(false);
            _rules?.RemoveAll(r => r.Id == rule.Id);
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Forget()
    {
        // Bez blokady: przypisania są atomowe, a GetAsync i tak porównuje właściciela.
        _rules = null;
        _owner = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
