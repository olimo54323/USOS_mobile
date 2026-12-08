using System.Globalization;
using System.Windows.Input;
using UsosMobile.Presentation.Theming;
using UsosMobile.Presentation.Timetable;

namespace UsosMobile.App.Controls;

// Siatka planu rysowana na płótnie (GraphicsView): nagłówki dni, godziny, bloki zajęć i linia „teraz”.
// Geometrię i trafienie palcem liczy WeekGeometry (Presentation, testowane) – tu tylko rysowanie i dotyk.
//
// Kolory przychodzą jako właściwości ustawiane w XAML przez {DynamicResource <rola>}: podmiana słownika
// kolorów przy zmianie motywu zmienia te właściwości, a każda zmiana przerysowuje płótno (Invalidate).
public sealed class WeekTimetableView : GraphicsView, IDrawable
{
	// Ruch palca krótszy niż to to dotknięcie; poziomy i dłuższy niż SwipeDistance – przesunięcie.
	private const float TapTolerance = 12;
	private const float SwipeDistance = 60;
	private const float HiddenAlpha = 0.35f;
	private const float MarkerSize = 8;

	private WeekGeometry? _geometry;
	private PointF? _touchStart;

	public WeekTimetableView()
	{
		Drawable = this;
		StartInteraction += OnStartInteraction;
		EndInteraction += OnEndInteraction;
		CancelInteraction += (_, _) => _touchStart = null;
	}

	public static readonly BindableProperty LayoutResultProperty = BindableProperty.Create(
		nameof(LayoutResult), typeof(WeekLayoutResult), typeof(WeekTimetableView), propertyChanged: OnLayoutChanged);

	public static readonly BindableProperty NowProperty = Redraw(nameof(Now), typeof(DateTime), default(DateTime));

	public static readonly BindableProperty ItemTappedCommandProperty = BindableProperty.Create(
		nameof(ItemTappedCommand), typeof(ICommand), typeof(WeekTimetableView));

	public static readonly BindableProperty DayTappedCommandProperty = BindableProperty.Create(
		nameof(DayTappedCommand), typeof(ICommand), typeof(WeekTimetableView));

	public static readonly BindableProperty SwipeLeftCommandProperty = BindableProperty.Create(
		nameof(SwipeLeftCommand), typeof(ICommand), typeof(WeekTimetableView));

	public static readonly BindableProperty SwipeRightCommandProperty = BindableProperty.Create(
		nameof(SwipeRightCommand), typeof(ICommand), typeof(WeekTimetableView));

	public static readonly BindableProperty LectureColorProperty = Redraw(nameof(LectureColor), typeof(Color), Colors.Gray);
	public static readonly BindableProperty LabColorProperty = Redraw(nameof(LabColor), typeof(Color), Colors.Gray);
	public static readonly BindableProperty ExerciseColorProperty = Redraw(nameof(ExerciseColor), typeof(Color), Colors.Gray);
	public static readonly BindableProperty SeminarColorProperty = Redraw(nameof(SeminarColor), typeof(Color), Colors.Gray);
	public static readonly BindableProperty OtherColorProperty = Redraw(nameof(OtherColor), typeof(Color), Colors.Gray);
	public static readonly BindableProperty OnClassColorProperty = Redraw(nameof(OnClassColor), typeof(Color), Colors.White);
	public static readonly BindableProperty TextColorProperty = Redraw(nameof(TextColor), typeof(Color), Colors.Black);
	public static readonly BindableProperty SecondaryTextColorProperty = Redraw(nameof(SecondaryTextColor), typeof(Color), Colors.Gray);
	public static readonly BindableProperty GridColorProperty = Redraw(nameof(GridColor), typeof(Color), Colors.LightGray);
	public static readonly BindableProperty HighlightColorProperty = Redraw(nameof(HighlightColor), typeof(Color), Colors.Blue);
	public static readonly BindableProperty NowColorProperty = Redraw(nameof(NowColor), typeof(Color), Colors.Red);

	public WeekLayoutResult? LayoutResult
	{
		get => (WeekLayoutResult?)GetValue(LayoutResultProperty);
		set => SetValue(LayoutResultProperty, value);
	}

	public DateTime Now
	{
		get => (DateTime)GetValue(NowProperty);
		set => SetValue(NowProperty, value);
	}

	// Parametr: dotknięty TimetableItemViewModel.
	public ICommand? ItemTappedCommand
	{
		get => (ICommand?)GetValue(ItemTappedCommandProperty);
		set => SetValue(ItemTappedCommandProperty, value);
	}

	// Parametr: DateOnly dnia, którego nagłówek dotknięto.
	public ICommand? DayTappedCommand
	{
		get => (ICommand?)GetValue(DayTappedCommandProperty);
		set => SetValue(DayTappedCommandProperty, value);
	}

	public ICommand? SwipeLeftCommand
	{
		get => (ICommand?)GetValue(SwipeLeftCommandProperty);
		set => SetValue(SwipeLeftCommandProperty, value);
	}

	public ICommand? SwipeRightCommand
	{
		get => (ICommand?)GetValue(SwipeRightCommandProperty);
		set => SetValue(SwipeRightCommandProperty, value);
	}

	public Color LectureColor { get => (Color)GetValue(LectureColorProperty); set => SetValue(LectureColorProperty, value); }
	public Color LabColor { get => (Color)GetValue(LabColorProperty); set => SetValue(LabColorProperty, value); }
	public Color ExerciseColor { get => (Color)GetValue(ExerciseColorProperty); set => SetValue(ExerciseColorProperty, value); }
	public Color SeminarColor { get => (Color)GetValue(SeminarColorProperty); set => SetValue(SeminarColorProperty, value); }
	public Color OtherColor { get => (Color)GetValue(OtherColorProperty); set => SetValue(OtherColorProperty, value); }
	public Color OnClassColor { get => (Color)GetValue(OnClassColorProperty); set => SetValue(OnClassColorProperty, value); }
	public Color TextColor { get => (Color)GetValue(TextColorProperty); set => SetValue(TextColorProperty, value); }
	public Color SecondaryTextColor { get => (Color)GetValue(SecondaryTextColorProperty); set => SetValue(SecondaryTextColorProperty, value); }
	public Color GridColor { get => (Color)GetValue(GridColorProperty); set => SetValue(GridColorProperty, value); }
	public Color HighlightColor { get => (Color)GetValue(HighlightColorProperty); set => SetValue(HighlightColorProperty, value); }
	public Color NowColor { get => (Color)GetValue(NowColorProperty); set => SetValue(NowColorProperty, value); }

	public void Draw(ICanvas canvas, RectF dirtyRect)
	{
		if (LayoutResult is not { } layout)
		{
			return;
		}

		var geometry = _geometry = new WeekGeometry(layout, Width > 0 ? Width : dirtyRect.Width);
		var today = DateOnly.FromDateTime(Now);

		DrawHours(canvas, geometry);
		DrawDayHeaders(canvas, geometry, today);
		DrawBlocks(canvas, geometry);
		DrawNowLine(canvas, geometry);
	}

	private void DrawHours(ICanvas canvas, WeekGeometry geometry)
	{
		var layout = geometry.Layout;
		canvas.StrokeColor = GridColor;
		canvas.StrokeSize = 1;
		canvas.FontSize = 11;
		canvas.FontColor = SecondaryTextColor;

		for (var hour = layout.FirstHour; hour <= layout.LastHour; hour++)
		{
			var y = (float)geometry.HourY(hour);
			canvas.DrawLine((float)WeekGeometry.TimeColumnWidth, y, (float)geometry.Width, y);
			if (hour < layout.LastHour)
			{
				canvas.DrawString(
					string.Create(CultureInfo.InvariantCulture, $"{hour}:00"),
					0, y + 2, (float)WeekGeometry.TimeColumnWidth - 4, 14,
					HorizontalAlignment.Right, VerticalAlignment.Top);
			}
		}

		// Pionowe linie między dniami (także przed pierwszym).
		var bottom = (float)geometry.Height;
		for (var i = 0; i <= layout.Days.Count; i++)
		{
			var x = (float)geometry.DayX(i);
			canvas.DrawLine(x, (float)WeekGeometry.HeaderHeight, x, bottom);
		}
	}

	// Nagłówek dnia: skrót dnia tygodnia i data w języku aplikacji (kultura procesu); dziś – kolorem wyróżnienia.
	private void DrawDayHeaders(ICanvas canvas, WeekGeometry geometry, DateOnly today)
	{
		var culture = CultureInfo.CurrentCulture;
		for (var i = 0; i < geometry.Layout.Days.Count; i++)
		{
			var day = geometry.Layout.Days[i];
			var isToday = day == today;
			canvas.FontSize = 12;
			canvas.FontColor = isToday ? HighlightColor : TextColor;
			canvas.Font = isToday ? Microsoft.Maui.Graphics.Font.DefaultBold : Microsoft.Maui.Graphics.Font.Default;
			canvas.DrawString(
				$"{day.ToString("ddd", culture)}\n{day.ToString("d.MM", culture)}",
				(float)geometry.DayX(i), 2, (float)geometry.DayWidth, (float)WeekGeometry.HeaderHeight - 4,
				HorizontalAlignment.Center, VerticalAlignment.Center);
		}

		canvas.Font = Microsoft.Maui.Graphics.Font.Default;
	}

	// Blok: zaokrąglony prostokąt w kolorze kategorii, a w nim (przycięte do bloku) przedmiot, godziny i opis.
	private void DrawBlocks(ICanvas canvas, WeekGeometry geometry)
	{
		foreach (var positioned in geometry.Blocks)
		{
			var item = positioned.Block.Item;
			var bounds = positioned.Bounds;
			var rect = new RectF((float)bounds.X, (float)bounds.Y, (float)bounds.Width, (float)bounds.Height);
			if (rect.Width <= 0 || rect.Height <= 0)
			{
				continue;
			}

			// Ukryte zajęcia (tylko przy „Pokaż ukryte”) półprzezroczyste.
			var alpha = item.IsHidden ? HiddenAlpha : 1f;
			canvas.FillColor = ColorFor(item.ColorRole).WithAlpha(alpha);
			canvas.FillRoundedRectangle(rect, 4);

			canvas.SaveState();
			canvas.ClipRectangle(rect);
			canvas.FontColor = OnClassColor.WithAlpha(alpha);
			canvas.FontSize = 10;
			canvas.DrawString(
				$"{item.Title}\n{item.TimeRange}\n{item.Details}",
				rect.X + 3, rect.Y + 2, rect.Width - 6, rect.Height - 4,
				HorizontalAlignment.Left, VerticalAlignment.Top, TextFlow.ClipBounds);

			// Zajęcia dodane albo zmienione przez użytkownika: mały trójkąt w prawym górnym rogu.
			if (item.HasMarker && rect.Width > MarkerSize * 2 && rect.Height > MarkerSize * 2)
			{
				var path = new PathF();
				path.MoveTo(rect.Right - MarkerSize, rect.Top);
				path.LineTo(rect.Right, rect.Top);
				path.LineTo(rect.Right, rect.Top + MarkerSize);
				path.Close();
				canvas.FillColor = OnClassColor.WithAlpha(alpha);
				canvas.FillPath(path);
			}

			canvas.RestoreState();
		}
	}

	private void DrawNowLine(ICanvas canvas, WeekGeometry geometry)
	{
		if (geometry.NowLine(Now) is not { } line)
		{
			return;
		}

		var left = (float)geometry.DayX(line.DayIndex);
		var y = (float)line.Y;
		canvas.StrokeColor = NowColor;
		canvas.StrokeSize = 2;
		canvas.DrawLine(left, y, left + (float)geometry.DayWidth, y);
		canvas.FillColor = NowColor;
		canvas.FillCircle(left, y, 4);
	}

	private Color ColorFor(ColorRole role) => role switch
	{
		ColorRole.ClassLecture => LectureColor,
		ColorRole.ClassLab => LabColor,
		ColorRole.ClassExercise => ExerciseColor,
		ColorRole.ClassSeminar => SeminarColor,
		_ => OtherColor,
	};

	private void OnStartInteraction(object? sender, TouchEventArgs e) =>
		_touchStart = e.Touches.Length > 0 ? e.Touches[0] : null;

	// Krótki ruch = dotknięcie (blok → szczegóły, nagłówek dnia → widok dnia); wyraźnie poziomy = przesunięcie.
	private void OnEndInteraction(object? sender, TouchEventArgs e)
	{
		if (_touchStart is not { } start || e.Touches.Length == 0)
		{
			return;
		}

		_touchStart = null;
		var end = e.Touches[0];
		var dx = end.X - start.X;
		var dy = end.Y - start.Y;

		if (Math.Abs(dx) >= SwipeDistance && Math.Abs(dx) > 2 * Math.Abs(dy))
		{
			Execute(dx < 0 ? SwipeLeftCommand : SwipeRightCommand, null);
			return;
		}

		if (Math.Abs(dx) > TapTolerance || Math.Abs(dy) > TapTolerance || _geometry is not { } geometry)
		{
			return;
		}

		if (geometry.HitTest(end.X, end.Y) is { } block)
		{
			Execute(ItemTappedCommand, block.Item);
		}
		else if (geometry.DayHeaderAt(end.X, end.Y) is { } day)
		{
			Execute(DayTappedCommand, day);
		}
	}

	private static void Execute(ICommand? command, object? parameter)
	{
		if (command?.CanExecute(parameter) == true)
		{
			command.Execute(parameter);
		}
	}

	// Wysokość zależy tylko od zakresu godzin, więc ustawiamy ją od razu (widok stoi w ScrollView).
	private static void OnLayoutChanged(BindableObject bindable, object oldValue, object newValue)
	{
		var view = (WeekTimetableView)bindable;
		if (newValue is WeekLayoutResult layout)
		{
			view.HeightRequest = new WeekGeometry(layout, 0).Height;
		}

		view.Invalidate();
	}

	private static BindableProperty Redraw(string name, Type type, object defaultValue) =>
		BindableProperty.Create(name, type, typeof(WeekTimetableView), defaultValue,
			propertyChanged: (bindable, _, _) => ((GraphicsView)bindable).Invalidate());
}
