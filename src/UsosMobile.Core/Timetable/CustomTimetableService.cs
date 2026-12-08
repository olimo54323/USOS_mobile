using UsosMobile.Core.Auth;

namespace UsosMobile.Core.Timetable;

/// <summary>Zajęcia własne i zmiany terminów osoby (stan w pamięci).</summary>
/// <param name="Activities">Zajęcia własne.</param>
/// <param name="Overrides">Zmiany terminów.</param>
public sealed record CustomTimetable(IReadOnlyList<CustomActivity> Activities, IReadOnlyList<ActivityOverride> Overrides)
{
    /// <summary>Brak zajęć własnych i zmian.</summary>
    public static CustomTimetable Empty { get; } = new([], []);
}

/// <summary>
/// Zajęcia własne i zmiany terminów zalogowanej osoby: odczyt z pamięci po pierwszym wczytaniu, zapis, usuwanie
/// i zdarzenie <see cref="Changed"/> – wspólne dla ekranu planu i formularza.
/// </summary>
/// <remarks>
/// <para>Usunięcie zajęć własnych usuwa też ich zmiany terminów (w bazie) i reguły ukrycia (przez
/// <see cref="HideRuleService"/>, żeby lista ukrytych nie pokazywała reguł bez zajęć).</para>
/// <para>Zmiana logowania zapomina wczytane dane (następna osoba ma swoje).</para>
/// </remarks>
public sealed class CustomTimetableService
{
    private readonly ICustomTimetableRepository _repository;
    private readonly CurrentUserKey _userKey;
    private readonly HideRuleService _hideRules;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _owner;
    private List<CustomActivity>? _activities;
    private List<ActivityOverride>? _overrides;

    /// <summary>Tworzy usługę i zaczyna śledzić logowanie.</summary>
    /// <param name="repository">Zapis zajęć własnych i zmian.</param>
    /// <param name="userKey">Właściciel danych.</param>
    /// <param name="hideRules">Reguły ukrycia (usuwane razem z zajęciami własnymi).</param>
    /// <param name="auth">Sesja.</param>
    public CustomTimetableService(ICustomTimetableRepository repository, CurrentUserKey userKey, HideRuleService hideRules, AuthService auth)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(userKey);
        ArgumentNullException.ThrowIfNull(hideRules);
        ArgumentNullException.ThrowIfNull(auth);

        _repository = repository;
        _userKey = userKey;
        _hideRules = hideRules;
        auth.StateChanged += (_, _) => Forget();
    }

    /// <summary>Zajęcia własne lub zmiany się zmieniły (zapis, usunięcie, inna osoba).</summary>
    public event EventHandler? Changed;

    /// <summary>Zajęcia własne i zmiany zalogowanej osoby; bez sesji – pusty stan.</summary>
    /// <param name="cancellationToken">Anulowanie.</param>
    public async Task<CustomTimetable> GetAsync(CancellationToken cancellationToken = default)
    {
        var owner = await _userKey.GetAsync(cancellationToken).ConfigureAwait(false);
        if (owner is null)
        {
            return CustomTimetable.Empty;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (activities, overrides) = await EnsureLoadedAsync(owner, cancellationToken).ConfigureAwait(false);
            return new CustomTimetable([.. activities], [.. overrides]);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Dodaje albo zapisuje zajęcia własne; zwraca je z identyfikatorem.</summary>
    /// <param name="activity">Zajęcia.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Brak sesji.</exception>
    public async Task<CustomActivity> SaveActivityAsync(CustomActivity activity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(activity);

        var owner = await OwnerAsync(cancellationToken).ConfigureAwait(false);
        CustomActivity saved;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (activities, _) = await EnsureLoadedAsync(owner, cancellationToken).ConfigureAwait(false);
            saved = await _repository.SaveActivityAsync(owner, activity, cancellationToken).ConfigureAwait(false);
            activities.RemoveAll(a => a.Id == saved.Id);
            activities.Add(saved);
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return saved;
    }

    /// <summary>Usuwa zajęcia własne z ich zmianami terminów i regułami ukrycia.</summary>
    /// <param name="id">Identyfikator zajęć.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    public async Task RemoveActivityAsync(long id, CancellationToken cancellationToken = default)
    {
        var owner = await _userKey.GetAsync(cancellationToken).ConfigureAwait(false);
        if (owner is null)
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (activities, overrides) = await EnsureLoadedAsync(owner, cancellationToken).ConfigureAwait(false);
            await _repository.RemoveActivityAsync(owner, id, cancellationToken).ConfigureAwait(false);
            activities.RemoveAll(a => a.Id == id);
            overrides.RemoveAll(o => o.CustomActivityId == id);
        }
        finally
        {
            _gate.Release();
        }

        foreach (var rule in (await _hideRules.GetAsync(cancellationToken).ConfigureAwait(false)).Where(r => r.CustomActivityId == id))
        {
            await _hideRules.RemoveAsync(rule, cancellationToken).ConfigureAwait(false);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Dodaje albo zapisuje zmianę terminu; zwraca ją z identyfikatorem.</summary>
    /// <param name="change">Zmiana.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    /// <exception cref="InvalidOperationException">Brak sesji.</exception>
    public async Task<ActivityOverride> SaveOverrideAsync(ActivityOverride change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);

        var owner = await OwnerAsync(cancellationToken).ConfigureAwait(false);
        ActivityOverride saved;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (_, overrides) = await EnsureLoadedAsync(owner, cancellationToken).ConfigureAwait(false);
            saved = await _repository.SaveOverrideAsync(owner, change, cancellationToken).ConfigureAwait(false);
            overrides.RemoveAll(o => o.Id == saved.Id);
            overrides.Add(saved);
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return saved;
    }

    /// <summary>Usuwa zmianę terminu (przywraca oryginał).</summary>
    /// <param name="id">Identyfikator zmiany.</param>
    /// <param name="cancellationToken">Anulowanie.</param>
    public async Task RemoveOverrideAsync(long id, CancellationToken cancellationToken = default)
    {
        var owner = await _userKey.GetAsync(cancellationToken).ConfigureAwait(false);
        if (owner is null)
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var (_, overrides) = await EnsureLoadedAsync(owner, cancellationToken).ConfigureAwait(false);
            await _repository.RemoveOverrideAsync(owner, id, cancellationToken).ConfigureAwait(false);
            overrides.RemoveAll(o => o.Id == id);
        }
        finally
        {
            _gate.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task<string> OwnerAsync(CancellationToken cancellationToken) =>
        await _userKey.GetAsync(cancellationToken).ConfigureAwait(false)
        ?? throw new InvalidOperationException("Zajęcia własne wymagają zalogowania.");

    // Wywoływane pod blokadą. Zwraca listy (a nie pola), bo wylogowanie może je wyzerować w trakcie zapisu.
    private async Task<(List<CustomActivity> Activities, List<ActivityOverride> Overrides)> EnsureLoadedAsync(
        string owner,
        CancellationToken cancellationToken)
    {
        if (_activities is { } cachedActivities && _overrides is { } cachedOverrides && _owner == owner)
        {
            return (cachedActivities, cachedOverrides);
        }

        List<CustomActivity> activities = [.. await _repository.GetActivitiesAsync(owner, cancellationToken).ConfigureAwait(false)];
        List<ActivityOverride> overrides = [.. await _repository.GetOverridesAsync(owner, cancellationToken).ConfigureAwait(false)];
        _activities = activities;
        _overrides = overrides;
        _owner = owner;
        return (activities, overrides);
    }

    private void Forget()
    {
        // Bez blokady: przypisania są atomowe, a odczyt i tak porównuje właściciela.
        _activities = null;
        _overrides = null;
        _owner = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
