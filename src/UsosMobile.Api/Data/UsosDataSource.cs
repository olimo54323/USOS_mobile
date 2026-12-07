using System.Globalization;
using System.Text.Json.Serialization.Metadata;
using UsosMobile.Api.Client;
using UsosMobile.Api.Configuration;
using UsosMobile.Api.OAuth;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Usos;

namespace UsosMobile.Api.Data;

/// <summary>
/// Dane z USOS dla zalogowanego użytkownika: zapytania podpisane sesją z <see cref="AuthService"/>,
/// odpowiedzi przepisane z DTO na modele Core.
/// </summary>
/// <remarks>
/// <para>Odrzucony token (401) kończy sesję przez <see cref="AuthService.HandleUnauthorizedAsync"/>,
/// a wyjątek idzie dalej do wywołującego.</para>
/// <para>Bez <c>ConfigureAwait(false)</c>: zdarzenie wygaśnięcia sesji ma przyjść na wątku wywołującego (UI).</para>
/// </remarks>
public sealed class UsosDataSource : IUsosDataSource
{
    private const string UserMethod = "users/user";
    private const string TermsMethod = "terms/terms_index";
    private const string UserFields = "id|first_name|last_name|student_number";
    private const string DateFormat = "yyyy-MM-dd";

    private readonly UsosConfiguration _configuration;
    private readonly AuthService _auth;
    private readonly UsosClientFactory _clients;

    /// <summary>Tworzy źródło danych.</summary>
    /// <param name="configuration">Konfiguracja USOS (adresy i klucze konsumenta uczelni).</param>
    /// <param name="auth">Bieżąca sesja użytkownika.</param>
    /// <param name="httpClientFactory">Fabryka klientów HTTP.</param>
    /// <param name="signer">Podpis OAuth 1.0a.</param>
    /// <param name="limiter">Wspólny limit zapytań.</param>
    public UsosDataSource(
        UsosConfiguration configuration,
        AuthService auth,
        IHttpClientFactory httpClientFactory,
        OAuthSigner signer,
        UsosRequestLimiter limiter)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(auth);

        _configuration = configuration;
        _auth = auth;
        _clients = new UsosClientFactory(httpClientFactory, signer, limiter);
    }

    /// <inheritdoc />
    public async Task<UserProfile> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var user = await CallAsync(
            UserMethod,
            [new("fields", UserFields)],
            UsosJsonContext.Default.UserDto,
            cancellationToken);

        return new UserProfile(
            user.Id,
            user.FirstName,
            user.LastName,
            string.IsNullOrWhiteSpace(user.StudentNumber) ? null : user.StudentNumber);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AcademicTerm>> GetTermsAsync(
        bool activeOnly,
        CancellationToken cancellationToken = default)
    {
        var terms = await CallAsync(
            TermsMethod,
            [new("active_only", activeOnly ? "true" : "false")],
            UsosJsonContext.Default.ListTermDto,
            cancellationToken);

        return [.. terms.Select(ToTerm)];
    }

    private async Task<T> CallAsync<T>(
        string method,
        IEnumerable<KeyValuePair<string, string>> arguments,
        JsonTypeInfo<T> responseType,
        CancellationToken cancellationToken)
    {
        var session = _auth.Session
            ?? throw new InvalidOperationException("Użytkownik nie jest zalogowany do USOS.");
        var university = FindUniversity(session.UniversityId);

        var credentials = new OAuthCredentials(
            university.ConsumerKey,
            university.ConsumerSecret,
            session.AccessToken.Token,
            session.AccessToken.Secret);

        try
        {
            return await _clients.Create().CallAsync(
                university.BaseUrl,
                method,
                arguments,
                credentials,
                responseType,
                cancellationToken);
        }
        catch (UsosApiException ex) when (ex.Kind == UsosErrorKind.Unauthorized)
        {
            // Token cofnięty w USOS lub wygasły: kończymy tę sesję (nie nowszą) i oddajemy błąd wywołującemu.
            await _auth.HandleUnauthorizedAsync(session);
            throw;
        }
    }

    private UsosUniversity FindUniversity(string universityId)
    {
        if (!_configuration.IsValid)
        {
            throw new InvalidOperationException("Brak poprawnej konfiguracji USOS (klucza konsumenta).");
        }

        return _configuration.Options.Universities.FirstOrDefault(
                   u => string.Equals(u.Id, universityId, StringComparison.OrdinalIgnoreCase))
               ?? throw new InvalidOperationException($"Uczelni sesji nie ma w konfiguracji USOS: {universityId}.");
    }

    private static AcademicTerm ToTerm(TermDto term) =>
        new(
            term.Id,
            new LocalizedText(term.Name?.Pl ?? "", term.Name?.En ?? ""),
            ParseDate(term.StartDate),
            ParseDate(term.EndDate),
            ParseDate(term.FinishDate),
            term.IsActive);

    private static DateOnly ParseDate(string? value) =>
        DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new UsosApiException(
                UsosErrorKind.InvalidResponse,
                TermsMethod,
                usosMessage: $"Niepoprawna data w odpowiedzi: {value}.");
}
