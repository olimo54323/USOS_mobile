using System.ComponentModel;
using Syncfusion.Maui.Toolkit.BottomSheet;
using UsosMobile.Presentation.Localization;
using UsosMobile.Presentation.Timetable;

namespace UsosMobile.App.Modules.Timetable;

// Kod strony to tylko spięcie kontrolek z ViewModelem tam, gdzie binding nie wystarcza: przełącznik
// tydzień/dzień, arkusz szczegółów (otwieranie metodami Show/Close) i zegar linii „teraz”.
public partial class TimetablePage : ContentPage
{
	private readonly TimetableViewModel _viewModel;
	private readonly ILocalizationService _localization;
	private readonly IDispatcherTimer _clock;
	private readonly IDispatcherTimer _undoTimer;
	private bool _syncingMode;

	public TimetablePage(TimetableViewModel viewModel, ILocalizationService localization)
	{
		InitializeComponent();
		BindingContext = _viewModel = viewModel;
		_localization = localization;

#if DEBUG
		DiagnosticLabel.IsVisible = true;
#endif

		// Subskrypcje w kodzie (nie w XAML): wystarczy samo zdarzenie, bez typu jego argumentów.
		ModeSelector.SelectionChanged += (_, _) => OnModeSelected();
		DetailsSheet.StateChanged += (_, _) => OnDetailsStateChanged();

		// Linia „teraz” przesuwa się co minutę, dopóki strona jest widoczna.
		_clock = Dispatcher.CreateTimer();
		_clock.Interval = TimeSpan.FromMinutes(1);
		_clock.Tick += (_, _) => TimetableGrid.Now = _viewModel.Now;

		// Pasek „Cofnij” znika po kilku sekundach od ostatniego ukrycia.
		_undoTimer = Dispatcher.CreateTimer();
		_undoTimer.Interval = TimeSpan.FromSeconds(6);
		_undoTimer.IsRepeating = false;
		_undoTimer.Tick += (_, _) => _viewModel.DismissUndoCommand.Execute(null);
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();

		// ViewModel jest wspólny (singleton), a strona może powstać ponownie – subskrypcja tylko na czas widoczności.
		_viewModel.PropertyChanged += OnViewModelPropertyChanged;

		// Arkusz szczegółów otwarty przy wyjściu z zakładki (szczegóły w ViewModelu są już zamknięte).
		if (DetailsSheet.State != BottomSheetState.Hidden)
		{
			DetailsSheet.Close();
		}

		// Teksty przełącznika w bieżącym języku (język zmienia się na innej zakładce).
		_syncingMode = true;
		ModeSelector.ItemsSource = new[] { _localization["Timetable_Week"], _localization["Timetable_Day"] };
		ModeSelector.SelectedIndex = _viewModel.IsDayMode ? 1 : 0;
		_syncingMode = false;

		TimetableGrid.Now = _viewModel.Now;
		_clock.Start();

		_viewModel.LoadCommand.Execute(null);
	}

	protected override void OnDisappearing()
	{
		_clock.Stop();
		_undoTimer.Stop();
		_viewModel.DismissUndoCommand.Execute(null);
		_viewModel.CancelHideCommand.Execute(null);
		_viewModel.PropertyChanged -= OnViewModelPropertyChanged;

		// Szczegóły, dymek i okienko nie czekają otwarte na powrót do zakładki.
		_viewModel.CloseDetailsCommand.Execute(null);
		_viewModel.CloseMenuCommand.Execute(null);
		_viewModel.CloseParityDetailsCommand.Execute(null);

		// Arkusza nie zamykamy tutaj: Close() animuje, a strona przy zmianie zakładki jest już odpięta od okna
		// (animacja szuka IAnimationManager w kontenerze głównym i rzuca wyjątek). Zamyka go OnAppearing.

		base.OnDisappearing();
	}

	private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		switch (e.PropertyName)
		{
			case nameof(TimetableViewModel.Mode):
				_syncingMode = true;
				ModeSelector.SelectedIndex = _viewModel.IsDayMode ? 1 : 0;
				_syncingMode = false;
				break;

			case nameof(TimetableViewModel.LastHidden):
				_undoTimer.Stop();
				if (_viewModel.IsUndoVisible)
				{
					_undoTimer.Start();
				}

				break;

			case nameof(TimetableViewModel.SelectedItem):
				if (_viewModel.SelectedItem is { } item)
				{
					DetailsPanel.BindingContext = item;
					DetailsSheet.Show();
				}
				else
				{
					DetailsSheet.Close();
				}

				break;
		}
	}

	private void OnModeSelected()
	{
		if (_syncingMode)
		{
			return;
		}

		var command = ModeSelector.SelectedIndex == 1 ? _viewModel.ShowDayCommand : _viewModel.ShowWeekCommand;
		command.Execute(null);
	}

	// Arkusz ściągnięty gestem w dół zatrzymuje się w stanie Collapsed (pasek przy dolnej krawędzi, którego nie da
	// się ściągnąć niżej) – traktujemy to jak zamknięcie. Hidden: dotknięcie poza arkuszem albo Close().
	private void OnDetailsStateChanged()
	{
		if (DetailsSheet.State is not (BottomSheetState.Collapsed or BottomSheetState.Hidden))
		{
			return;
		}

		if (_viewModel.IsDetailsOpen)
		{
			// Zmiana SelectedItem na null wywoła Close() w OnViewModelPropertyChanged.
			_viewModel.CloseDetailsCommand.Execute(null);
		}
		else if (DetailsSheet.State == BottomSheetState.Collapsed)
		{
			DetailsSheet.Close();
		}
	}

	private async void OnOpenInUsosClicked(object? sender, EventArgs e) =>
		await _viewModel.OpenInUsosCommand.ExecuteAsync(null);

	// Przyciski arkusza mają BindingContext = zajęcia, więc komendy strony wywołujemy z kodu.
	private void OnHideClicked(object? sender, EventArgs e) =>
		_viewModel.StartHideCommand.Execute(null);

	private async void OnRestoreClicked(object? sender, EventArgs e) =>
		await _viewModel.RestoreSelectedCommand.ExecuteAsync(null);

	private async void OnOpenRemoteLinkClicked(object? sender, EventArgs e) =>
		await _viewModel.OpenRemoteLinkCommand.ExecuteAsync(null);

	private async void OnEditClicked(object? sender, EventArgs e) =>
		await _viewModel.EditSelectedCommand.ExecuteAsync(null);

	private async void OnRestoreOriginalClicked(object? sender, EventArgs e) =>
		await _viewModel.RestoreOriginalCommand.ExecuteAsync(null);

	private async void OnDeleteClicked(object? sender, EventArgs e) =>
		await _viewModel.DeleteSelectedCommand.ExecuteAsync(null);
}
