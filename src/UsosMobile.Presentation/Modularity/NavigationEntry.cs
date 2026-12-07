namespace UsosMobile.Presentation.Modularity;

/// <summary>
/// Pozycja nawigacji zadeklarowana przez moduł.
/// </summary>
/// <param name="Route">Trasa Shell, unikalna w całej aplikacji (bez znaku <c>/</c>).</param>
/// <param name="TitleKey">Klucz tekstu w <c>Strings.resx</c> – nazwa widoczna dla użytkownika.</param>
/// <param name="PageType">
/// Typ strony tworzonej przez DI. Zwykły <see cref="Type"/>, dzięki czemu ten projekt nie zależy od MAUI.
/// </param>
/// <param name="Placement">Pasek dolny albo „Więcej”.</param>
/// <param name="Order">Kolejność wyświetlania (rosnąco).</param>
/// <param name="Icon">Nazwa pliku ikony w zasobach aplikacji, np. <c>calendar_month.png</c>.</param>
/// <param name="RequiresSignIn">
/// Czy pozycja wymaga zalogowania: bez sesji zakładka i pozycja „Więcej” są widoczne, ale nieaktywne.
/// </param>
public sealed record NavigationEntry(
    string Route,
    string TitleKey,
    Type PageType,
    NavigationPlacement Placement,
    int Order,
    string? Icon = null,
    bool RequiresSignIn = false);
