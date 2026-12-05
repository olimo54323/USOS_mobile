using Microsoft.Extensions.DependencyInjection;

namespace UsosMobile.Presentation.Modularity;

/// <summary>
/// Moduł funkcji aplikacji (np. plan zajęć, oceny). Nowa funkcja = nowy moduł + wpis w <c>AppModules</c>,
/// bez zmian w powłoce i w innych modułach.
/// </summary>
public interface IFeatureModule
{
    /// <summary>Unikalny identyfikator modułu, np. <c>timetable</c>.</summary>
    string Id { get; }

    /// <summary>Pozycje nawigacji, które moduł dodaje do powłoki.</summary>
    IReadOnlyList<NavigationEntry> NavigationEntries { get; }

    /// <summary>Rejestruje w DI usługi, ViewModele i strony modułu.</summary>
    /// <param name="services">Kolekcja usług aplikacji.</param>
    void RegisterServices(IServiceCollection services);
}
