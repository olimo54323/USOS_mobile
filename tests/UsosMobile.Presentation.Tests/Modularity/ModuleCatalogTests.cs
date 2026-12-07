using UsosMobile.Presentation.Modularity;
using static UsosMobile.Presentation.Tests.Modularity.FakeModule;

namespace UsosMobile.Presentation.Tests.Modularity;

public class ModuleCatalogTests
{
    [Fact]
    public void Constructor_ValidModules_SplitsTabsAndMoreEntries()
    {
        var catalog = new ModuleCatalog(
        [
            new FakeModule("a", Tab("tab-a"), MoreEntry("more-a")),
            new FakeModule("b", Tab("tab-b")),
        ]);

        Assert.Equal(new[] { "tab-a", "tab-b" }, catalog.Tabs.Select(e => e.Route));
        Assert.Equal(new[] { "more-a" }, catalog.MoreEntries.Select(e => e.Route));
    }

    [Fact]
    public void Constructor_RouteOnlyEntries_SeparateFromTabsAndMore()
    {
        var catalog = new ModuleCatalog(
        [
            new FakeModule("a", Tab("tab-a"), MoreEntry("more-a")),
            new FakeModule("auth", RouteOnly("login")),
        ]);

        Assert.Equal(new[] { "login" }, catalog.RouteOnlyEntries.Select(e => e.Route));
        Assert.Equal(new[] { "tab-a" }, catalog.Tabs.Select(e => e.Route));
        Assert.Equal(new[] { "more-a" }, catalog.MoreEntries.Select(e => e.Route));
    }

    [Fact]
    public void NavigationEntry_DomyslnieNieWymagaLogowania()
    {
        Assert.False(Tab("tab-a").RequiresSignIn);
        Assert.True(Tab("tab-a", requiresSignIn: true).RequiresSignIn);
    }

    [Fact]
    public void Tabs_AreOrderedByOrderThenRoute()
    {
        var catalog = new ModuleCatalog(
        [
            new FakeModule("a", Tab("c", order: 20)),
            new FakeModule("b", Tab("b", order: 10)),
            new FakeModule("c", Tab("a", order: 20)),
        ]);

        Assert.Equal(new[] { "b", "a", "c" }, catalog.Tabs.Select(e => e.Route));
    }

    [Fact]
    public void Constructor_DuplicateModuleId_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new ModuleCatalog(
        [
            new FakeModule("same", Tab("a")),
            new FakeModule("same", Tab("b")),
        ]));

        Assert.Contains("'same'", ex.Message);
    }

    [Fact]
    public void Constructor_DuplicateRouteAcrossModules_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new ModuleCatalog(
        [
            new FakeModule("a", Tab("route")),
            new FakeModule("b", MoreEntry("route")),
        ]));

        Assert.Contains("'route'", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a/b")]
    public void Constructor_InvalidRoute_Throws(string route)
    {
        Assert.Throws<InvalidOperationException>(() => new ModuleCatalog(
        [
            new FakeModule("a", Tab("ok"), MoreEntry(route)),
        ]));
    }

    [Fact]
    public void Constructor_NoTabs_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => new ModuleCatalog(
        [
            new FakeModule("a", MoreEntry("more")),
        ]));
    }

    [Fact]
    public void Constructor_TooManyTabs_Throws()
    {
        var modules = Enumerable.Range(1, ModuleCatalog.MaxTabs + 1)
            .Select(i => new FakeModule($"m{i}", Tab($"t{i}")));

        Assert.Throws<InvalidOperationException>(() => new ModuleCatalog(modules));
    }

    [Fact]
    public void Constructor_MaxTabs_IsAccepted()
    {
        var modules = Enumerable.Range(1, ModuleCatalog.MaxTabs)
            .Select(i => new FakeModule($"m{i}", Tab($"t{i}")));

        var catalog = new ModuleCatalog(modules);

        Assert.Equal(ModuleCatalog.MaxTabs, catalog.Tabs.Count);
    }

    // Wszystkie problemy w jednym komunikacie: jedna poprawka nie odsłania kolejnego błędu.
    [Fact]
    public void Constructor_SeveralProblems_ReportsAllOfThem()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new ModuleCatalog(
        [
            new FakeModule("same", Tab("a/b")),
            new FakeModule("same", Tab("c")),
        ]));

        Assert.Contains("'same'", ex.Message);
        Assert.Contains("'a/b'", ex.Message);
    }

    [Fact]
    public void RegisterServices_CallsEveryModule()
    {
        var first = new FakeModule("a", Tab("a"));
        var second = new FakeModule("b", Tab("b"));
        var catalog = new ModuleCatalog([first, second]);
        var services = new TestServiceCollection();

        catalog.RegisterServices(services);

        Assert.Equal(2, services.Count);
        Assert.Same(first, services[0].ImplementationInstance);
        Assert.Same(second, services[1].ImplementationInstance);
    }
}
