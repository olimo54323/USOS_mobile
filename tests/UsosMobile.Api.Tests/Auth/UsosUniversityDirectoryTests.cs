using UsosMobile.Api.Auth;
using UsosMobile.Api.Configuration;

namespace UsosMobile.Api.Tests.Auth;

public class UsosUniversityDirectoryTests
{
    private static UsosUniversity University(string id, string name) =>
        new(id, name, new Uri($"https://usosapi.{id}.pl/"), "KLUCZ-" + id, "SEKRET-" + id);

    [Fact]
    public void PoprawnaKonfiguracja_UczelnieWKolejnosciIDomyslna()
    {
        var polsl = University("polsl", "Politechnika Śląska w Gliwicach");
        var uw = University("uw", "Uniwersytet Warszawski");

        var directory = new UsosUniversityDirectory(UsosConfiguration.Valid(new UsosOptions([uw, polsl], polsl)));

        Assert.True(directory.IsConfigured);
        Assert.Equal(new[] { "uw", "polsl" }, directory.Universities.Select(u => u.Id));
        Assert.Equal("Politechnika Śląska w Gliwicach", directory.Universities[1].Name);
        Assert.Equal("polsl", directory.DefaultUniversityId);
    }

    [Fact]
    public void BrakKonfiguracji_PustaListaBezDomyslnej()
    {
        var directory = new UsosUniversityDirectory(UsosConfiguration.Invalid(["Brak pliku sekretów."]));

        Assert.False(directory.IsConfigured);
        Assert.Empty(directory.Universities);
        Assert.Null(directory.DefaultUniversityId);
    }
}
