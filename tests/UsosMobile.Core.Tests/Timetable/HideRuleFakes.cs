using UsosMobile.Core.Timetable;
using UsosMobile.Core.Usos;

namespace UsosMobile.Core.Tests.Timetable;

// Zajęcia do testów reguł ukrycia: domyślnie wykład „Obliczenia równoległe II” (WYK, gr. 1) w środę 9.12.2026.
internal static class HideTestData
{
    public static readonly DateTime Wednesday10 = new(2026, 12, 9, 10, 0, 0);

    public static TimetableActivity Class(
        string classTypeId = "WYK",
        string group = "1",
        string unit = "200",
        string course = "OR2",
        DateTime? start = null,
        ActivityKind kind = ActivityKind.ClassGroup)
    {
        var begin = start ?? Wednesday10;
        return new TimetableActivity(kind, begin, begin.AddMinutes(90), new LocalizedText("Obliczenia równoległe II - zajęcia", "Parallel computing II - class"))
        {
            CourseId = course,
            CourseName = new LocalizedText("Obliczenia równoległe II", "Parallel computing II"),
            ClassTypeId = classTypeId,
            ClassTypeName = classTypeId == "LAB" ? new LocalizedText("Laboratorium", "Laboratory") : new LocalizedText("Wykład", "Lecture"),
            UnitId = unit,
            GroupNumber = group,
        };
    }

    public static TimetableActivity Meeting(DateTime start, string name = "Konsultacje") =>
        new(ActivityKind.Meeting, start, start.AddHours(1), new LocalizedText(name, name + " (EN)"));
}

// Reguły w pamięci z numeracją jak w bazie; liczy odczyty, żeby sprawdzić pamięć podręczną usługi.
internal sealed class InMemoryHideRuleRepository : IHideRuleRepository
{
    private long _nextId = 1;

    public Dictionary<string, List<HideRule>> Rules { get; } = new();

    public int GetCount { get; private set; }

    public Exception? AddError { get; set; }

    public Task<IReadOnlyList<HideRule>> GetAsync(string ownerKey, CancellationToken cancellationToken = default)
    {
        GetCount++;
        return Task.FromResult<IReadOnlyList<HideRule>>(Rules.TryGetValue(ownerKey, out var rules) ? [.. rules] : []);
    }

    public Task<HideRule> AddAsync(string ownerKey, HideRule rule, CancellationToken cancellationToken = default)
    {
        if (AddError is { } error)
        {
            return Task.FromException<HideRule>(error);
        }

        var saved = rule with { Id = _nextId++ };
        if (!Rules.TryGetValue(ownerKey, out var rules))
        {
            Rules[ownerKey] = rules = [];
        }

        rules.Add(saved);
        return Task.FromResult(saved);
    }

    public Task RemoveAsync(string ownerKey, long id, CancellationToken cancellationToken = default)
    {
        if (Rules.TryGetValue(ownerKey, out var rules))
        {
            rules.RemoveAll(r => r.Id == id);
        }

        return Task.CompletedTask;
    }
}

// Profil z USOS bez sieci: identyfikator ustawiany przez test, licznik wywołań, opcjonalne czekanie i błąd.
internal sealed class ProfileUsosDataSource : IUsosDataSource
{
    public string UserId { get; set; } = "1001";

    public Exception? Error { get; set; }

    public TaskCompletionSource? Gate { get; set; }

    public int Calls { get; private set; }

    public async Task<UserProfile> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        Calls++;
        if (Gate is { } gate)
        {
            await gate.Task;
        }

        return Error is null ? new UserProfile(UserId, "Jan", "Kowalski", "300001") : throw Error;
    }

    public Task<IReadOnlyList<AcademicTerm>> GetTermsAsync(bool activeOnly, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AcademicTerm>>([]);

    public Task<IReadOnlyList<TimetableActivity>> GetStudentTimetableAsync(DateOnly start, int days, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TimetableActivity>>([]);

    // Przedmioty dla UserCoursesService; CoursesCalls – liczba pobrań, CoursesError – błąd sieci.
    public IReadOnlyList<UserCourse> Courses { get; set; } = [];

    public Exception? CoursesError { get; set; }

    public int CoursesCalls { get; private set; }

    public Task<IReadOnlyList<UserCourse>> GetUserCoursesAsync(CancellationToken cancellationToken = default)
    {
        CoursesCalls++;
        return CoursesError is { } error ? Task.FromException<IReadOnlyList<UserCourse>>(error) : Task.FromResult(Courses);
    }

    public Task<Uri> GetTimetableShareUrlAsync(string language, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
