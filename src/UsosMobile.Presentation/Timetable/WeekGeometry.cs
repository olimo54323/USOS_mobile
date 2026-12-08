namespace UsosMobile.Presentation.Timetable;

/// <summary>Prostokąt w jednostkach widoku (MAUI: niezależne od gęstości ekranu).</summary>
/// <param name="X">Lewa krawędź.</param>
/// <param name="Y">Górna krawędź.</param>
/// <param name="Width">Szerokość.</param>
/// <param name="Height">Wysokość.</param>
public readonly record struct ViewRect(double X, double Y, double Width, double Height)
{
    /// <summary>Czy punkt leży w prostokącie (krawędzie włącznie).</summary>
    /// <param name="x">Współrzędna pozioma.</param>
    /// <param name="y">Współrzędna pionowa.</param>
    public bool Contains(double x, double y) => x >= X && x <= X + Width && y >= Y && y <= Y + Height;
}

/// <summary>Blok zajęć z położeniem na ekranie.</summary>
/// <param name="Block">Blok z <see cref="WeekLayoutResult"/>.</param>
/// <param name="Bounds">Prostokąt do narysowania.</param>
public sealed record PositionedBlock(PlacedBlock Block, ViewRect Bounds);

/// <summary>
/// Przeliczenie siatki <see cref="WeekLayoutResult"/> na współrzędne widoku: u góry wiersz nagłówków dni,
/// z lewej kolumna godzin, dalej kolumny dni o równej szerokości. Bez MAUI – rysuje i obsługuje dotyk
/// widok w App, a tu jest cała matematyka (testowana).
/// </summary>
public sealed class WeekGeometry
{
    /// <summary>Wysokość jednej godziny.</summary>
    public const double HourHeight = 56;

    /// <summary>Szerokość kolumny godzin.</summary>
    public const double TimeColumnWidth = 40;

    /// <summary>Wysokość wiersza nagłówków dni.</summary>
    public const double HeaderHeight = 36;

    /// <summary>Odstęp między sąsiednimi blokami (poziomo i pionowo).</summary>
    public const double BlockGap = 2;

    /// <summary>Liczy położenia dla podanej szerokości widoku.</summary>
    /// <param name="layout">Siatka planu.</param>
    /// <param name="width">Szerokość widoku.</param>
    public WeekGeometry(WeekLayoutResult layout, double width)
    {
        ArgumentNullException.ThrowIfNull(layout);

        Layout = layout;
        Width = Math.Max(0, width);
        DayWidth = layout.Days.Count == 0 ? 0 : Math.Max(0, Width - TimeColumnWidth) / layout.Days.Count;
        Height = HeaderHeight + (layout.LastHour - layout.FirstHour) * HourHeight;
        Blocks = [.. layout.Blocks.Select(block => new PositionedBlock(block, BoundsOf(block)))];
    }

    /// <summary>Siatka planu.</summary>
    public WeekLayoutResult Layout { get; }

    /// <summary>Szerokość widoku.</summary>
    public double Width { get; }

    /// <summary>Potrzebna wysokość widoku (nagłówki i wszystkie godziny osi).</summary>
    public double Height { get; }

    /// <summary>Szerokość kolumny dnia.</summary>
    public double DayWidth { get; }

    /// <summary>Bloki z prostokątami, w kolejności z <see cref="WeekLayoutResult.Blocks"/>.</summary>
    public IReadOnlyList<PositionedBlock> Blocks { get; }

    /// <summary>Lewa krawędź kolumny dnia.</summary>
    /// <param name="dayIndex">Indeks w <see cref="WeekLayoutResult.Days"/>.</param>
    public double DayX(int dayIndex) => TimeColumnWidth + dayIndex * DayWidth;

    /// <summary>Pozycja pionowa pełnej godziny na osi.</summary>
    /// <param name="hour">Godzina z zakresu osi.</param>
    public double HourY(int hour) => HeaderHeight + (hour - Layout.FirstHour) * HourHeight;

    /// <summary>Blok pod punktem albo <see langword="null"/>; przy nachodzeniu wygrywa blok narysowany później.</summary>
    /// <param name="x">Współrzędna pozioma.</param>
    /// <param name="y">Współrzędna pionowa.</param>
    public PlacedBlock? HitTest(double x, double y)
    {
        for (var i = Blocks.Count - 1; i >= 0; i--)
        {
            if (Blocks[i].Bounds.Contains(x, y))
            {
                return Blocks[i].Block;
            }
        }

        return null;
    }

    /// <summary>Dzień, którego nagłówek leży pod punktem, albo <see langword="null"/>.</summary>
    /// <param name="x">Współrzędna pozioma.</param>
    /// <param name="y">Współrzędna pionowa.</param>
    public DateOnly? DayHeaderAt(double x, double y)
    {
        if (y < 0 || y > HeaderHeight || x < TimeColumnWidth || DayWidth <= 0)
        {
            return null;
        }

        var index = (int)((x - TimeColumnWidth) / DayWidth);
        return index < Layout.Days.Count ? Layout.Days[index] : null;
    }

    /// <summary>
    /// Linia „teraz”: kolumna dnia i pozycja pionowa albo <see langword="null"/>, gdy chwila leży poza
    /// pokazanymi dniami lub poza osią godzin.
    /// </summary>
    /// <param name="now">Bieżąca chwila (czas lokalny).</param>
    public (int DayIndex, double Y)? NowLine(DateTime now)
    {
        var dayIndex = IndexOfDay(DateOnly.FromDateTime(now));
        var minutes = now.Hour * 60 + now.Minute - Layout.FirstHour * 60;
        if (dayIndex < 0 || minutes < 0 || minutes > (Layout.LastHour - Layout.FirstHour) * 60)
        {
            return null;
        }

        return (dayIndex, HeaderHeight + minutes / 60.0 * HourHeight);
    }

    private int IndexOfDay(DateOnly day)
    {
        for (var i = 0; i < Layout.Days.Count; i++)
        {
            if (Layout.Days[i] == day)
            {
                return i;
            }
        }

        return -1;
    }

    // Pod-kolumna = szerokość dnia / liczba pod-kolumn; odstęp po połowie z każdej strony, żeby sąsiednie
    // bloki (także stykające się w czasie) nie zlewały się w jeden.
    private ViewRect BoundsOf(PlacedBlock block)
    {
        var axisHeight = (Layout.LastHour - Layout.FirstHour) * HourHeight;
        var laneWidth = DayWidth / Math.Max(1, block.LaneCount);
        var half = BlockGap / 2;

        return new ViewRect(
            DayX(block.DayIndex) + block.Lane * laneWidth + half,
            HeaderHeight + block.Top * axisHeight + half,
            Math.Max(0, laneWidth - BlockGap),
            Math.Max(0, block.Height * axisHeight - BlockGap));
    }
}
