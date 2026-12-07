using UsosMobile.Core.Auth;

namespace UsosMobile.Core.Tests.Auth;

public class SecretTokenStoreTests
{
    private static readonly UsosSession Session = new("polsl", new AccessToken("TOKEN-X", "SEKRET-X"));

    private readonly InMemorySecretStore _secrets = new();

    private SecretTokenStore Store() => new(_secrets);

    [Fact]
    public async Task ZapisIOdczyt_TaSamaSesja()
    {
        await Store().SaveAsync(Session);

        Assert.Equal(Session, await Store().LoadAsync());
    }

    [Fact]
    public async Task Zapis_JedenWpisPodStalymKluczem()
    {
        await Store().SaveAsync(Session);
        await Store().SaveAsync(Session with { UniversityId = "inna" });

        var entry = Assert.Single(_secrets.Values);
        Assert.Equal(SecretTokenStore.SessionKey, entry.Key);
        Assert.Equal("inna", (await Store().LoadAsync())!.UniversityId);
    }

    [Fact]
    public async Task BrakWpisu_Null()
    {
        Assert.Null(await Store().LoadAsync());
    }

    [Fact]
    public async Task PustyWpis_Null()
    {
        _secrets.Values[SecretTokenStore.SessionKey] = "";

        Assert.Null(await Store().LoadAsync());
    }

    [Theory]
    [InlineData("{ to nie jest json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"version":1,"universityId":"polsl","token":"T"}""")]
    [InlineData("""{"version":2,"universityId":"polsl","token":"T","secret":"S"}""")]
    public async Task UszkodzonyWpis_InvalidDataException(string raw)
    {
        _secrets.Values[SecretTokenStore.SessionKey] = raw;

        await Assert.ThrowsAsync<InvalidDataException>(() => Store().LoadAsync());
    }

    [Fact]
    public async Task Bezpieczenstwo_WyjatekNieZawieraZapisanychDanych()
    {
        // Ucięty wpis: poprawny początek z tokenem i sekretem, potem koniec danych.
        _secrets.Values[SecretTokenStore.SessionKey] = """{"version":1,"universityId":"polsl","token":"TOKEN-X","secret":"SEKRET-X" """;

        var ex = await Assert.ThrowsAsync<InvalidDataException>(() => Store().LoadAsync());

        Assert.DoesNotContain("TOKEN-X", ex.ToString());
        Assert.DoesNotContain("SEKRET-X", ex.ToString());
        Assert.Null(ex.InnerException);
    }

    [Fact]
    public async Task Clear_UsuwaWpis()
    {
        await Store().SaveAsync(Session);

        await Store().ClearAsync();

        Assert.Empty(_secrets.Values);
        Assert.Null(await Store().LoadAsync());
    }

    [Fact]
    public async Task ZAuthService_UszkodzonyWpis_BrakSesjiIWpisUsuniety()
    {
        _secrets.Values[SecretTokenStore.SessionKey] = "śmieci";
        var auth = new AuthService(Store(), new FakeAuthorizationFlow());

        await auth.InitializeAsync();

        Assert.False(auth.IsSignedIn);
        Assert.Empty(_secrets.Values);
    }
}
