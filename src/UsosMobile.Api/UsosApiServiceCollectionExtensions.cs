using Microsoft.Extensions.DependencyInjection;
using UsosMobile.Api.Client;
using UsosMobile.Api.OAuth;

namespace UsosMobile.Api;

/// <summary>Rejestracja klienta USOS API w kontenerze DI.</summary>
public static class UsosApiServiceCollectionExtensions
{
    /// <summary>Limit czasu jednego zapytania do USOS.</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Rejestruje <see cref="OAuthSigner"/>, wspólny <see cref="UsosRequestLimiter"/> i <see cref="UsosClient"/>
    /// z <c>HttpClient</c> z <c>IHttpClientFactory</c>.
    /// </summary>
    /// <param name="services">Kontener usług.</param>
    public static IServiceCollection AddUsosApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<OAuthSigner>(_ => new OAuthSigner());
        services.AddSingleton<UsosRequestLimiter>(_ => new UsosRequestLimiter());
        services.AddHttpClient<UsosClient>(client => client.Timeout = RequestTimeout);

        return services;
    }
}
