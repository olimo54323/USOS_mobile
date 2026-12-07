using UsosMobile.Api.Configuration;
using UsosMobile.Core.Auth;

namespace UsosMobile.Api.Auth;

/// <summary>Lista uczelni do logowania z konfiguracji USOS – bez kluczy i adresów.</summary>
public sealed class UsosUniversityDirectory : IUniversityDirectory
{
    /// <summary>Tworzy listę z konfiguracji.</summary>
    /// <param name="configuration">Konfiguracja USOS.</param>
    public UsosUniversityDirectory(UsosConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (configuration.IsValid)
        {
            IsConfigured = true;
            Universities = configuration.Options.Universities.Select(u => new UniversityChoice(u.Id, u.Name)).ToList();
            DefaultUniversityId = configuration.Options.DefaultUniversity.Id;
        }
        else
        {
            Universities = [];
        }
    }

    /// <inheritdoc />
    public bool IsConfigured { get; }

    /// <inheritdoc />
    public IReadOnlyList<UniversityChoice> Universities { get; }

    /// <inheritdoc />
    public string? DefaultUniversityId { get; }
}
