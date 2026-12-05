using System.Reflection;

namespace UsosMobile.Integration.Tests;

// Test dymny: potwierdza, że wszystkie projekty bez MAUI ładują się razem w jednym procesie.
// Zostanie zastąpiony testem e2e etapu (E1.10).
public class SmokeTests
{
    [Theory]
    [InlineData("UsosMobile.Core")]
    [InlineData("UsosMobile.Api")]
    [InlineData("UsosMobile.Storage")]
    [InlineData("UsosMobile.Presentation")]
    public void ProjectAssembly_IsLoadable(string assemblyName)
    {
        var assembly = Assembly.Load(assemblyName);

        Assert.Equal(assemblyName, assembly.GetName().Name);
    }
}
