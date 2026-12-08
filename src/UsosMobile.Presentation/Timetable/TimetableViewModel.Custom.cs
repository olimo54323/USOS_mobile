using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Timetable;

namespace UsosMobile.Presentation.Timetable;

// Zajęcia własne i zmiany terminów: „+” (dodaj), „Modyfikuj” / „Edytuj” (formularz), „Usuń”, „Przywróć oryginał”.
public sealed partial class TimetableViewModel
{
    private readonly CustomTimetableService _customTimetable;
    private readonly ActivityFormViewModel _form;
    private CustomTimetable _custom = CustomTimetable.Empty;
    private volatile bool _customStale = true;

    /// <summary>Otwiera formularz nowych zajęć własnych (dzień: wybrany w trybie dnia, inaczej dziś lub poniedziałek).</summary>
    public IAsyncRelayCommand AddActivityCommand { get; }

    /// <summary>Otwiera formularz dla zajęć w szczegółach: „Edytuj” (własne) albo „Modyfikuj” (z USOS).</summary>
    public IAsyncRelayCommand EditSelectedCommand { get; }

    /// <summary>Usuwa zajęcia własne w szczegółach (po potwierdzeniu).</summary>
    public IAsyncRelayCommand DeleteSelectedCommand { get; }

    /// <summary>Usuwa zmianę zajęć w szczegółach – wraca oryginał z USOS lub serii.</summary>
    public IAsyncRelayCommand RestoreOriginalCommand { get; }

    /// <summary>Otwiera link zajęć zdalnych w przeglądarce.</summary>
    public IAsyncRelayCommand OpenRemoteLinkCommand { get; }

    private async Task AddActivityAsync()
    {
        var day = IsDayMode || WeekStart.Of(_selectedDay) == _weekMonday ? _selectedDay : _weekMonday;
        _form.StartAdd(day, _custom, PlanActivities());
        await _navigation.GoToAsync(TimetableRoutes.ActivityForm);
    }

    private async Task EditSelectedAsync()
    {
        if (_selectedItem is not { } item)
        {
            return;
        }

        if (item.Activity.CustomActivityId is { } id)
        {
            if (_custom.Activities.FirstOrDefault(a => a.Id == id) is not { } activity)
            {
                return;
            }

            _form.StartEdit(activity, item.Activity, item.Original, item.ModifiedBy, _custom, PlanActivities());
        }
        else
        {
            _form.StartModify(item.Activity, item.Original, item.ModifiedBy, _custom, PlanActivities());
        }

        SelectedItem = null;
        await _navigation.GoToAsync(TimetableRoutes.ActivityForm);
    }

    private async Task DeleteSelectedAsync()
    {
        if (_selectedItem?.Activity.CustomActivityId is not { } id)
        {
            return;
        }

        var confirmed = await _navigation.ConfirmAsync(
            _localization["Timetable_FormDeleteTitle"],
            string.Format(Culture, _localization["Timetable_FormDeleteMessage"], _selectedItem.Title),
            _localization["Timetable_FormDelete"],
            _localization["Common_Cancel"]);
        if (!confirmed)
        {
            return;
        }

        SelectedItem = null;
        try
        {
            await _customTimetable.RemoveActivityAsync(id);
            await ReloadCustomAsync();
        }
        catch (Exception)
        {
            // Zajęcia zostały w bazie – plan bez zmian.
        }
    }

    private async Task RestoreOriginalAsync()
    {
        if (_selectedItem?.ModifiedBy is not { } change)
        {
            return;
        }

        SelectedItem = null;
        try
        {
            await _customTimetable.RemoveOverrideAsync(change.Id);
            await ReloadCustomAsync();
        }
        catch (Exception)
        {
            // Zmiana została w bazie – plan bez zmian.
        }
    }

    private async Task OpenRemoteLinkAsync()
    {
        if (_selectedItem?.RemoteUrl is { } url)
        {
            await _browser.OpenAsync(url, CancellationToken.None);
        }
    }

    // Zajęcia własne i zmiany z bazy przy pierwszym ładowaniu i po zmianie (formularz, usunięcie, inna osoba).
    private async Task EnsureCustomAsync(CancellationToken ct)
    {
        if (!_customStale)
        {
            return;
        }

        try
        {
            _customStale = false;
            _custom = await _customTimetable.GetAsync(ct);
            if (_week is not null)
            {
                Recompose();
            }
        }
        catch (Exception)
        {
            // Plan z USOS pokaże się i bez nich; spróbujemy przy następnym ładowaniu.
            _customStale = true;
        }
    }

    private async Task ReloadCustomAsync()
    {
        _customStale = true;
        await EnsureCustomAsync(CancellationToken.None);
    }

    // Zajęcia pokazanego tygodnia (podpowiedzi przedmiotów i sal w formularzu bez sieci).
    private List<TimetableActivity> PlanActivities() => [.. _items.Select(i => i.Activity)];
}
