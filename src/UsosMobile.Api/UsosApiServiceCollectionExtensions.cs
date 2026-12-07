using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Api.Auth;
using UsosMobile.Api.Client;
using UsosMobile.Api.OAuth;
using UsosMobile.Core.Auth;

namespace UsosMobile.Api;

/// <summary>Rejestracja klienta USOS API w kontenerze DI.</summary>
public static class UsosApiServiceCollectionExtensions
{
    /// <summary>Nazwa klienta HTTP dla USOS w <see cref="IHttpClientFactory"/>.</summary>
    public const string HttpClientName = "UsosApi";

    /// <summary>Limit czasu jednego zapytania do USOS.</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Rejestruje <see cref="OAuthSigner"/>, wspólny <see cref="UsosRequestLimiter"/>, <see cref="UsosClient"/>
    /// z <c>HttpClient</c> z <c>IHttpClientFactory</c>, logowanie <see cref="IUsosAuthorizationFlow"/>
    /// i listę uczelni <see cref="IUniversityDirectory"/>.
    /// </summary>
    /// <param name="services">Kontener usług.</param>
    /// <remarks>Wymaga zarejestrowanej <see cref="Configuration.UsosConfiguration"/>.</remarks>
    public static IServiceCollection AddUsosApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<OAuthSigner>(_ => new OAuthSigner());
        services.AddSingleton<UsosRequestLimiter>(_ => new UsosRequestLimiter());
        services.AddHttpClient<UsosClient>(HttpClientName, client => client.Timeout = RequestTimeout);
        services.AddSingleton<IUsosAuthorizationFlow, UsosAuthenticator>();
        services.AddSingleton<IUniversityDirectory, UsosUniversityDirectory>();

        return services;
    }
}
