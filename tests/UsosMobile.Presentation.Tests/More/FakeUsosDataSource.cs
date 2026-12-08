using UsosMobile.Core.Timetable;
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

    /// <summary>Zajęcia zwracane przez <see cref="GetStudentTimetableAsync"/> (bez filtrowania po datach).</summary>
    public IReadOnlyList<TimetableActivity> Timetable { get; set; } = [];

    public Task<IReadOnlyList<TimetableActivity>> GetStudentTimetableAsync(
        DateOnly start,
        int days,
        CancellationToken cancellationToken = default) =>
        Error is null ? Task.FromResult(Timetable) : Task.FromException<IReadOnlyList<TimetableActivity>>(Error);

    /// <summary>Przedmioty zwracane przez <see cref="GetUserCoursesAsync"/>.</summary>
    public IReadOnlyList<UserCourse> Courses { get; set; } = [];

    /// <summary>Błąd pobrania przedmiotów (osobno od <see cref="Error"/>, żeby profil dalej działał).</summary>
    public Exception? CoursesError { get; set; }

    public Task<IReadOnlyList<UserCourse>> GetUserCoursesAsync(CancellationToken cancellationToken = default) =>
        CoursesError is null ? Task.FromResult(Courses) : Task.FromException<IReadOnlyList<UserCourse>>(CoursesError);
}
