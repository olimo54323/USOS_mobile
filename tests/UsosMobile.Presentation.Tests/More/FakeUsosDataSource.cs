using UsosMobile.Core.Usos;

namespace UsosMobile.Presentation.Tests.More;

/// <summary>Dane z USOS bez sieci: zwraca <see cref="Profile"/> albo rzuca <see cref="Error"/>, liczy wywołania.</summary>
internal sealed class FakeUsosDataSource : IUsosDataSource
{
    public UserProfile Profile { get; set; } = new("123456", "Jan", "Kowalski", "300001");

    public Exception? Error { get; set; }

    /// <summary>Gdy ustawione – odpowiedź czeka, aż test zakończy to zadanie (sprawdzenie wywołań w trakcie).</summary>
    public TaskCompletionSource? Pending { get; set; }

    public int CallCount { get; private set; }

    public async Task<UserProfile> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        CallCount++;

        if (Pending is { } pending)
        {
            await pending.Task;
        }

        return Error is null ? Profile : throw Error;
    }

    public Task<IReadOnlyList<AcademicTerm>> GetTermsAsync(bool activeOnly, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AcademicTerm>>([]);
}
