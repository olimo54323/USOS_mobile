using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Presentation.Modularity;

namespace UsosMobile.Presentation.Tests.Modularity;

// Moduł testowy: deklaruje podane pozycje i rejestruje jedną usługę-znacznik (samego siebie).
internal sealed class FakeModule(string id, params NavigationEntry[] entries) : IFeatureModule
{
    public string Id { get; } = id;

    public IReadOnlyList<NavigationEntry> NavigationEntries { get; } = entries;

    public void RegisterServices(IServiceCollection services) =>
        services.Add(ServiceDescriptor.Singleton(typeof(FakeModule), this));

    public static NavigationEntry Tab(string route, int order = 0, bool requiresSignIn = false) =>
        new(route, "Key_" + route, typeof(object), NavigationPlacement.Tab, order, RequiresSignIn: requiresSignIn);

    // Nie "More": ta nazwa koliduje z przestrzeniami nazw UsosMobile.Presentation(.Tests).More.
    public static NavigationEntry MoreEntry(string route, int order = 0, bool requiresSignIn = false) =>
        new(route, "Key_" + route, typeof(object), NavigationPlacement.More, order, RequiresSignIn: requiresSignIn);

    public static NavigationEntry RouteOnly(string route) =>
        new(route, "Key_" + route, typeof(object), NavigationPlacement.RouteOnly, 0);
}

// Najprostsza IServiceCollection: lista deskryptorów, bez pełnego kontenera DI.
internal sealed class TestServiceCollection : List<ServiceDescriptor>, IServiceCollection;
