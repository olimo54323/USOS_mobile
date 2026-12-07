using Microsoft.Extensions.DependencyInjection;

namespace UsosMobile.Presentation.Modularity;

/// <summary>
/// Zbiór modułów aplikacji. Sprawdza konfigurację już w konstruktorze, więc błąd (np. powtórzona trasa)
/// wychodzi przy starcie aplikacji i w testach, a nie dopiero po wejściu w daną zakładkę.
/// </summary>
public sealed class ModuleCatalog
{
    /// <summary>Najmniejsza liczba zakładek na dolnym pasku.</summary>
    public const int MinTabs = 1;

    /// <summary>Największa liczba zakładek na dolnym pasku (wytyczne Material 3: 3–5).</summary>
    public const int MaxTabs = 5;

    /// <summary>Tworzy katalog i sprawdza jego poprawność.</summary>
    /// <param name="modules">Moduły aplikacji.</param>
    /// <exception cref="InvalidOperationException">Konfiguracja modułów jest błędna; komunikat wymienia wszystkie problemy.</exception>
    public ModuleCatalog(IEnumerable<IFeatureModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        Modules = modules.ToList();

        var errors = Validate(Modules);
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Błędna konfiguracja modułów:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }

        var entries = Modules.SelectMany(m => m.NavigationEntries).ToList();
        Tabs = Ordered(entries, NavigationPlacement.Tab);
        MoreEntries = Ordered(entries, NavigationPlacement.More);
        RouteOnlyEntries = Ordered(entries, NavigationPlacement.RouteOnly);
    }

    /// <summary>Moduły w kolejności przekazania.</summary>
    public IReadOnlyList<IFeatureModule> Modules { get; }

    /// <summary>Zakładki dolnego paska, uporządkowane.</summary>
    public IReadOnlyList<NavigationEntry> Tabs { get; }

    /// <summary>Pozycje zakładki „Więcej”, uporządkowane.</summary>
    public IReadOnlyList<NavigationEntry> MoreEntries { get; }

    /// <summary>Ekrany bez pozycji na pasku i liście (tylko trasa), uporządkowane.</summary>
    public IReadOnlyList<NavigationEntry> RouteOnlyEntries { get; }

    /// <summary>Wywołuje rejestrację usług każdego modułu.</summary>
    /// <param name="services">Kolekcja usług aplikacji.</param>
    public void RegisterServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        foreach (var module in Modules)
        {
            module.RegisterServices(services);
        }
    }

    // Zbiera wszystkie problemy naraz, żeby jedna poprawka nie odsłaniała kolejnego błędu.
    private static List<string> Validate(IReadOnlyList<IFeatureModule> modules)
    {
        var errors = new List<string>();

        if (modules.Any(m => m is null))
        {
            errors.Add("Lista modułów zawiera null.");
            return errors;
        }

        foreach (var id in Duplicates(modules.Select(m => m.Id)))
        {
            errors.Add($"Powtórzony identyfikator modułu: '{id}'.");
        }

        var entries = modules.SelectMany(m => m.NavigationEntries).ToList();

        foreach (var route in Duplicates(entries.Select(e => e.Route)))
        {
            errors.Add($"Powtórzona trasa: '{route}'.");
        }

        // Shell używa '/' jako separatora w trasach złożonych, więc trasa pozycji nie może go zawierać.
        foreach (var entry in entries.Where(e => string.IsNullOrWhiteSpace(e.Route) || e.Route.Contains('/')))
        {
            errors.Add($"Nieprawidłowa trasa: '{entry.Route}' (pusta albo zawiera '/').");
        }

        var tabCount = entries.Count(e => e.Placement == NavigationPlacement.Tab);
        if (tabCount is < MinTabs or > MaxTabs)
        {
            errors.Add($"Liczba zakładek: {tabCount}; dozwolone od {MinTabs} do {MaxTabs}.");
        }

        return errors;
    }

    private static IEnumerable<string> Duplicates(IEnumerable<string> values) =>
        values.GroupBy(v => v, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key);

    // Przy równym Order decyduje trasa – kolejność nie zależy od kolejności modułów na liście.
    private static List<NavigationEntry> Ordered(IEnumerable<NavigationEntry> entries, NavigationPlacement placement) =>
        entries
            .Where(e => e.Placement == placement)
            .OrderBy(e => e.Order)
            .ThenBy(e => e.Route, StringComparer.Ordinal)
            .ToList();
}
