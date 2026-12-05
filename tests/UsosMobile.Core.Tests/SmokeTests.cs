using System.Reflection;

namespace UsosMobile.Core.Tests;

// Test dymny: potwierdza, że projekt testowy się uruchamia, a referencja do Core działa.
// Zostanie zastąpiony prawdziwymi testami logiki w kolejnych podetapach.
public class SmokeTests
{
    [Fact]
    public void CoreAssembly_IsLoadable()
    {
        var assembly = Assembly.Load("UsosMobile.Core");

        Assert.Equal("UsosMobile.Core", assembly.GetName().Name);
    }
}
