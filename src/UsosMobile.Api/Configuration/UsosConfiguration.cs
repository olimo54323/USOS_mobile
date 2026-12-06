using System.Diagnostics.CodeAnalysis;

namespace UsosMobile.Api.Configuration;

/// <summary>
/// Wynik odczytu konfiguracji USOS: poprawne <see cref="UsosOptions"/> albo lista błędów.
/// </summary>
/// <remarks>
/// Brak konfiguracji nie jest wyjątkiem: aplikacja działa dalej, a ekran logowania (E3)
/// pokaże, że bez klucza nie da się połączyć z USOS.
/// </remarks>
public sealed class UsosConfiguration
{
    private UsosConfiguration(UsosOptions? options, IReadOnlyList<string> errors)
    {
        Options = options;
        Errors = errors;
    }

    /// <summary>Opcje; <c>null</c>, gdy konfiguracja jest niepełna lub błędna.</summary>
    public UsosOptions? Options { get; }

    /// <summary>Opisy błędów (puste, gdy konfiguracja jest poprawna).</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Czy konfiguracja jest poprawna (wtedy <see cref="Options"/> nie jest <c>null</c>).</summary>
    [MemberNotNullWhen(true, nameof(Options))]
    public bool IsValid => Options is not null;

    /// <summary>Poprawna konfiguracja.</summary>
    /// <param name="options">Sprawdzone opcje.</param>
    public static UsosConfiguration Valid(UsosOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new UsosConfiguration(options, []);
    }

    /// <summary>Błędna konfiguracja z co najmniej jednym błędem.</summary>
    /// <param name="errors">Opisy błędów.</param>
    public static UsosConfiguration Invalid(IReadOnlyList<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count == 0)
        {
            throw new ArgumentException("Błędna konfiguracja musi mieć co najmniej jeden błąd.", nameof(errors));
        }

        return new UsosConfiguration(null, errors);
    }
}
