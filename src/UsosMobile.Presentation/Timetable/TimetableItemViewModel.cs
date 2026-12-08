using System.Globalization;
using UsosMobile.Core.Timetable;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Theming;

namespace UsosMobile.Presentation.Timetable;

/// <summary>
/// Blok zajęć w planie: teksty w bieżącym języku i kolor z motywu. Niezmienny – po zmianie języka
/// <see cref="TimetableViewModel"/> tworzy bloki od nowa.
/// </summary>
public sealed class TimetableItemViewModel
{
    /// <summary>Tworzy blok dla zajęć.</summary>
    /// <param name="activity">Zajęcia z USOS.</param>
    /// <param name="localization">Teksty i bieżący język.</param>
    /// <param name="hiddenBy">Reguła, która ukrywa zajęcia, albo <see langword="null"/>.</param>
    /// <param name="original">Zajęcia przed zmianą („Modyfikuj”); <see langword="null"/> – bez zmiany.</param>
    /// <param name="modifiedBy">Zmiana, która dotyczy zajęć, albo <see langword="null"/>.</param>
    public TimetableItemViewModel(
        TimetableActivity activity,
        ILocalizationService localization,
        HideRule? hiddenBy = null,
        TimetableActivity? original = null,
        ActivityOverride? modifiedBy = null)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(localization);

        var language = localization.CurrentLanguageCode;
        Activity = activity;
        HiddenBy = hiddenBy;
        Original = original ?? activity;
        ModifiedBy = modifiedBy;
        Title = activity.CourseName?.Get(language) is { Length: > 0 } course ? course : activity.Name.Get(language);
        ClassTypeText = activity.CustomType is { } customType
            ? localization["Timetable_CustomType_" + customType]
            : activity.ClassTypeName?.Get(language) is { Length: > 0 } typeName ? typeName : activity.ClassTypeId ?? "";
        Details = BuildDetails(activity, language, localization, ClassTypeText);
        TimeRange = string.Create(CultureInfo.InvariantCulture, $"{activity.Start:H:mm}–{activity.End:H:mm}");
        DateText = activity.Start.ToString("dddd, d MMMM", CultureOf(language));
        GroupText = activity.GroupNumber is { Length: > 0 } groupNumber ? Format(localization["Timetable_Group"], groupNumber) : "";
        LocationText = BuildLocation(activity, language, localization);
        NoteText = activity.Note ?? "";
        Url = Uri.TryCreate(activity.Url, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps ? url : null;
        RemoteUrl = activity.LocationKind == LocationKind.Remote
            && Uri.TryCreate(activity.LocationText?.Trim(), UriKind.Absolute, out var remote)
            && (remote.Scheme == Uri.UriSchemeHttps || remote.Scheme == Uri.UriSchemeHttp)
                ? remote
                : null;
        DiagnosticText = string.Create(
            CultureInfo.InvariantCulture,
            $"{activity.Kind} · type={activity.ClassTypeId ?? "-"} · {activity.Frequency} · unit={activity.UnitId ?? "-"} · group={activity.GroupNumber ?? "-"} · room={activity.RoomId ?? "-"}");
        Category = activity.CustomType is { } type
            ? CustomActivityTypes.CategoryOf(type)
            : ClassTypeCategories.FromClassTypeId(activity.ClassTypeId);
        ColorRole = Category switch
        {
            ClassTypeCategory.Lecture => ColorRole.ClassLecture,
            ClassTypeCategory.Lab => ColorRole.ClassLab,
            ClassTypeCategory.Exercise => ColorRole.ClassExercise,
            ClassTypeCategory.Seminar => ColorRole.ClassSeminar,
            _ => ColorRole.ClassOther,
        };
    }

    /// <summary>Zajęcia, z których powstał blok.</summary>
    public TimetableActivity Activity { get; }

    /// <summary>Reguła, która ukrywa zajęcia, albo <see langword="null"/>.</summary>
    public HideRule? HiddenBy { get; }

    /// <summary>Czy zajęcia są ukryte (widoczne tylko przy „Pokaż ukryte”, półprzezroczyste).</summary>
    public bool IsHidden => HiddenBy is not null;

    /// <summary>Czy można ukryć zajęcia (nie są już ukryte) – widoczność przycisku „Ukryj…”.</summary>
    public bool CanHide => HiddenBy is null;

    /// <summary>Zajęcia przed zmianą (klucz dla kolejnej zmiany); bez zmiany – <see cref="Activity"/>.</summary>
    public TimetableActivity Original { get; }

    /// <summary>Zmiana, która dotyczy zajęć, albo <see langword="null"/>.</summary>
    public ActivityOverride? ModifiedBy { get; }

    /// <summary>Czy to zajęcia własne (przyciski „Edytuj” i „Usuń”).</summary>
    public bool IsCustom => Activity.CustomActivityId is not null;

    /// <summary>Czy to zajęcia z USOS (przycisk „Modyfikuj”).</summary>
    public bool CanModify => !IsCustom;

    /// <summary>Czy termin jest zmieniony (przycisk „Przywróć oryginał”).</summary>
    public bool IsModified => ModifiedBy is not null;

    /// <summary>Czy na bloku narysować znacznik (zajęcia własne albo zmienione).</summary>
    public bool HasMarker => IsCustom || IsModified;

    /// <summary>Notatka użytkownika (pusta – brak).</summary>
    public string NoteText { get; }

    /// <summary>Czy jest notatka.</summary>
    public bool HasNote => NoteText.Length > 0;

    /// <summary>Link do zajęć zdalnych (http/https) albo <see langword="null"/>.</summary>
    public Uri? RemoteUrl { get; }

    /// <summary>Czy jest link do zajęć zdalnych.</summary>
    public bool HasRemoteUrl => RemoteUrl is not null;

    /// <summary>Dzień zajęć.</summary>
    public DateOnly Day => DateOnly.FromDateTime(Activity.Start);

    /// <summary>Początek (czas lokalny Warszawy).</summary>
    public DateTime Start => Activity.Start;

    /// <summary>Koniec (czas lokalny Warszawy).</summary>
    public DateTime End => Activity.End;

    /// <summary>Nazwa przedmiotu, a bez niej ogólna nazwa zajęć.</summary>
    public string Title { get; }

    /// <summary>Opis jak w USOSweb, np. „LAB, gr. 1 (427, bud. BU/0022)”; brakujące części są pomijane.</summary>
    public string Details { get; }

    /// <summary>Godziny, np. „13:30–16:45”.</summary>
    public string TimeRange { get; }

    /// <summary>Dzień w szczegółach, np. „środa, 7 października”.</summary>
    public string DateText { get; }

    /// <summary>Typ zajęć w bieżącym języku (np. „Laboratorium”), a bez nazwy – skrót z USOS.</summary>
    public string ClassTypeText { get; }

    /// <summary>Grupa, np. „gr. 1”; pusty, gdy USOS jej nie podał.</summary>
    public string GroupText { get; }

    /// <summary>Sala i budynek, np. „427, Wydział Automatyki (BU/0022)”; pusty, gdy brak obu.</summary>
    public string LocationText { get; }

    /// <summary>Strona zajęć w USOSweb (tylko https) albo <see langword="null"/>.</summary>
    public Uri? Url { get; }

    /// <summary>Czy jest strona zajęć w USOSweb.</summary>
    public bool HasUrl => Url is not null;

    /// <summary>
    /// Surowe wartości z USOS (rodzaj, typ, częstotliwość, jednostka, grupa, sala) – do sprawdzania, co zwraca
    /// uczelnia; widok pokazuje je tylko w wersji deweloperskiej.
    /// </summary>
    public string DiagnosticText { get; }

    /// <summary>Kategoria typu zajęć.</summary>
    public ClassTypeCategory Category { get; }

    /// <summary>Rola koloru bloku w motywie.</summary>
    public ColorRole ColorRole { get; }

    private static string BuildDetails(TimetableActivity activity, string language, ILocalizationService localization, string classTypeText)
    {
        var what = new List<string>();
        if ((activity.CustomType is not null ? classTypeText : activity.ClassTypeId ?? activity.ClassTypeName?.Get(language)) is { Length: > 0 } type)
        {
            what.Add(type);
        }

        if (activity.LocationKind != LocationKind.Room)
        {
            // Zdalnie albo inne miejsce: krótko, bez linku (link w szczegółach).
            var place = activity.LocationKind == LocationKind.Remote
                ? localization["Timetable_Remote"]
                : activity.LocationText ?? "";
            what.Add(place);
            return string.Join(", ", what.Where(w => w.Length > 0));
        }

        if (activity.GroupNumber is { Length: > 0 } group)
        {
            what.Add(Format(localization["Timetable_Group"], group));
        }

        var where = new List<string>();
        if (activity.RoomNumber is { Length: > 0 } room)
        {
            where.Add(room);
        }

        if (activity.BuildingId is { Length: > 0 } building)
        {
            where.Add(Format(localization["Timetable_Building"], building));
        }

        var whatText = string.Join(", ", what);
        var whereText = string.Join(", ", where);
        return (whatText.Length, whereText.Length) switch
        {
            (0, _) => whereText,
            (_, 0) => whatText,
            _ => $"{whatText} ({whereText})",
        };
    }

    // Sala, potem nazwa budynku z identyfikatorem w nawiasie; bez nazwy – „bud. <id>” jak w opisie bloku.
    private static string BuildLocation(TimetableActivity activity, string language, ILocalizationService localization)
    {
        if (activity.LocationKind == LocationKind.Remote)
        {
            return activity.LocationText is { Length: > 0 } info
                ? $"{localization["Timetable_Remote"]}: {info}"
                : localization["Timetable_Remote"];
        }

        if (activity.LocationKind == LocationKind.Other)
        {
            return activity.LocationText ?? "";
        }

        var parts = new List<string>();
        if (activity.RoomNumber is { Length: > 0 } room)
        {
            parts.Add(room);
        }

        var buildingName = activity.BuildingName?.Get(language);
        var buildingId = activity.BuildingId;
        if (buildingName is { Length: > 0 } name)
        {
            parts.Add(buildingId is { Length: > 0 } ? $"{name} ({buildingId})" : name);
        }
        else if (buildingId is { Length: > 0 })
        {
            parts.Add(Format(localization["Timetable_Building"], buildingId));
        }

        return string.Join(", ", parts);
    }

    private static CultureInfo CultureOf(string language) =>
        CultureInfo.GetCultureInfo(language == "en" ? "en-GB" : "pl-PL");

    private static string Format(string format, string value) => string.Format(CultureInfo.CurrentCulture, format, value);
}
