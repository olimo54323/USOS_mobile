using System.Reflection;

namespace UsosMobile.Api.Tests;

// Test dymny: potwierdza, że projekt testowy się uruchamia, a referencja do Api działa.
// Zostanie zastąpiony prawdziwymi testami klienta USOS w E3.
public class SmokeTests
{
    [Fact]
    public void ApiAssembly_IsLoadable()
    {
        var assembly = Assembly.Load("UsosMobile.Api");

        Assert.Equal("UsosMobile.Api", assembly.GetName().Name);
    }
}
