using System.Text.Json.Serialization;

namespace UsosMobile.Api.Tests.Client;

/// <summary>Przykładowa odpowiedź <c>users/user</c> – tylko do testów klienta (właściwe modele od E3.6).</summary>
public sealed record TestUser(string Id, string FirstName, string LastName, string? StudentNumber);

/// <summary>Kontekst JSON testów, z tą samą regułą nazw co w kliencie (<c>first_name</c> → <c>FirstName</c>).</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(TestUser))]
internal sealed partial class TestJsonContext : JsonSerializerContext
{
}
