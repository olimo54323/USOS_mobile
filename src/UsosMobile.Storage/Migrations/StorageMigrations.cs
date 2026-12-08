namespace UsosMobile.Storage.Migrations;

/// <summary>Jedno miejsce z listą migracji aplikacji – nową migrację dopisuje się na końcu.</summary>
public static class StorageMigrations
{
    /// <summary>Wszystkie migracje w kolejności wersji.</summary>
    public static IReadOnlyList<IMigration> All { get; } =
    [
        new Migration001Initial(),
        new Migration002TimetableCache(),
        new Migration003HideRules(),
        new Migration004CustomTimetable(),
        new Migration005PlacesCatalog(),
    ];
}
