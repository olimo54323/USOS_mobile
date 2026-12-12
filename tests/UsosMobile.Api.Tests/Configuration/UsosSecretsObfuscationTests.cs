using System.Text;
using UsosMobile.Api.Configuration;

namespace UsosMobile.Api.Tests.Configuration;

public class UsosSecretsObfuscationTests
{
    private const string Key = "klucz-testowy";
    private const string Secret = "sekret-testowy";

    // Stała maska 1, 2, …, 32: wynik testów nie zależy od losowania (każdy bajt treści się zmienia).
    private static readonly byte[] FixedMask = [.. Enumerable.Range(1, UsosSecretsObfuscation.MaskLength).Select(i => (byte)i)];

    // To samo co krok „Zaciemnienie sekretów USOS” w release.yml: wersja, maska, treść XOR maska[i % 32].
    private static byte[] Obfuscate(byte[] json, byte[] mask, byte version = UsosSecretsObfuscation.FormatVersion)
    {
        var result = new byte[1 + mask.Length + json.Length];
        result[0] = version;
        mask.CopyTo(result, 1);
        for (var i = 0; i < json.Length; i++)
        {
            result[1 + mask.Length + i] = (byte)(json[i] ^ mask[i % mask.Length]);
        }

        return result;
    }

    private static byte[] Reveal(byte[] obfuscated)
    {
        using var revealed = UsosSecretsObfuscation.Reveal(new MemoryStream(obfuscated));
        return revealed.ToArray();
    }

    private static string ExampleWithKeys() =>
        File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "UsosMobile.App", "appsettings.secrets.example.json"))
            .Replace("\"ConsumerKey\": \"\"", $"\"ConsumerKey\": \"{Key}\"")
            .Replace("\"ConsumerSecret\": \"\"", $"\"ConsumerSecret\": \"{Secret}\"");

    [Fact]
    public void Reveal_ObfuscatedWithRandomMask_ReturnsSameJson()
    {
        var json = Encoding.UTF8.GetBytes(ExampleWithKeys());
        var mask = new byte[UsosSecretsObfuscation.MaskLength];
        Random.Shared.NextBytes(mask);

        Assert.Equal(json, Reveal(Obfuscate(json, mask)));
    }

    // Kontrakt z krokiem w release.yml, policzony ręcznie: 'A' (0x41) ^ 0x01 = 0x40, 'B' (0x42) ^ 0x02 = 0x40,
    // a 34. bajt treści znowu używa pierwszego bajtu maski: 'C' (0x43) ^ 0x01 = 0x42.
    [Fact]
    public void Reveal_FixedVector_MatchesWorkflowFormat()
    {
        var payload = new byte[34];
        payload[0] = 0x40;
        payload[1] = 0x40;
        for (var i = 2; i < 32; i++)
        {
            payload[i] = (byte)('x' ^ (i + 1));
        }

        payload[32] = 0x42;
        payload[33] = (byte)('D' ^ 0x02);
        byte[] file = [0x01, .. FixedMask, .. payload];

        Assert.Equal("AB" + new string('x', 30) + "CD", Encoding.ASCII.GetString(Reveal(file)));
    }

    [Fact]
    public void Obfuscated_DoesNotContainKeyOrSecretAsText()
    {
        var obfuscated = Obfuscate(Encoding.UTF8.GetBytes(ExampleWithKeys()), FixedMask);

        Assert.Equal(-1, obfuscated.AsSpan().IndexOf(Encoding.UTF8.GetBytes(Key)));
        Assert.Equal(-1, obfuscated.AsSpan().IndexOf(Encoding.UTF8.GetBytes(Secret)));
    }

    [Fact]
    public void Read_ObfuscatedExample_ReturnsValidConfiguration()
    {
        var obfuscated = Obfuscate(Encoding.UTF8.GetBytes(ExampleWithKeys()), FixedMask);

        var result = UsosSecretsObfuscation.Read(new MemoryStream(obfuscated));

        Assert.True(result.IsValid);
        Assert.Equal("polsl", result.Options.DefaultUniversity.Id);
        Assert.Equal(Key, result.Options.DefaultUniversity.ConsumerKey);
        Assert.Equal(Secret, result.Options.DefaultUniversity.ConsumerSecret);
    }

    [Fact]
    public void Read_UnknownVersion_ReturnsInvalid()
    {
        var obfuscated = Obfuscate(Encoding.UTF8.GetBytes(ExampleWithKeys()), FixedMask, version: 2);

        var result = UsosSecretsObfuscation.Read(new MemoryStream(obfuscated));

        Assert.False(result.IsValid);
        Assert.Equal(UsosSecretsObfuscation.UnknownVersionError, Assert.Single(result.Errors));
    }

    [Fact]
    public void Read_ShorterThanHeader_ReturnsInvalid()
    {
        byte[] file = [UsosSecretsObfuscation.FormatVersion, .. FixedMask[..10]];

        var result = UsosSecretsObfuscation.Read(new MemoryStream(file));

        Assert.Equal(UsosSecretsObfuscation.TooShortError, Assert.Single(result.Errors));
    }

    [Fact]
    public void Read_EmptyStream_ReturnsInvalid()
    {
        var result = UsosSecretsObfuscation.Read(new MemoryStream());

        Assert.Equal(UsosSecretsObfuscation.TooShortError, Assert.Single(result.Errors));
    }

    [Fact]
    public void Read_GarbageAfterHeader_ReturnsJsonErrorWithoutContent()
    {
        var obfuscated = Obfuscate(Encoding.UTF8.GetBytes("nie-json " + Key), FixedMask);

        var result = UsosSecretsObfuscation.Read(new MemoryStream(obfuscated));

        Assert.False(result.IsValid);
        Assert.DoesNotContain(Key, Assert.Single(result.Errors));
    }

    // Katalog z USOS_mobile.slnx, szukany w górę od katalogu z testami (bin/...).
    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "USOS_mobile.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (USOS_mobile.slnx).");
    }
}
