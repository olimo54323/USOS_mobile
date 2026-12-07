using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsosMobile.Core.Abstractions;
using UsosMobile.Core.Auth;
using UsosMobile.Core.Settings;
using UsosMobile.Presentation.Localization;

namespace UsosMobile.Presentation.Auth;

/// <summary>
/// Ekran logowania: wybór uczelni, logowanie przez przeglądarkę albo kodem PIN, komunikaty.
/// </summary>
/// <remarks>
/// Singleton: nasłuchuje zmian logowania (komunikat „Sesja wygasła”) i języka przez cały czas życia aplikacji.
/// Przejście do aplikacji po zalogowaniu robi <see cref="AuthGate"/>.
/// </remarks>
public sealed class LoginViewModel : ObservableObject
{
    private readonly SignInCoordinator _coordinator;
    private readonly ISettingsStore _settings;
    private readonly ILocalizationService _localization;
    private AuthorizationRequest? _pinRequest;
    private bool _isBusy;
    private bool _isPinMode;
    private string _pin = string.Empty;
    private string? _messageKey;
    private UniversityChoice? _selectedUniversity;

    /// <summary>Tworzy ViewModel z listą uczelni i zapamiętanym wyborem.</summary>
    public LoginViewModel(
        SignInCoordinator coordinator,
        IUniversityDirectory universities,
        ISettingsStore settings,
        AuthService auth,
        ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(coordinator);
        ArgumentNullException.ThrowIfNull(universities);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(auth);
        ArgumentNullException.ThrowIfNull(localization);

        _coordinator = coordinator;
        _settings = settings;
        _localization = localization;

        IsConfigured = universities.IsConfigured;
        Universities = universities.Universities.ToList();

        // Zapamiętana uczelnia, a gdy jej nie ma (lub zniknęła z konfiguracji) – domyślna (Politechnika Śląska).
        _selectedUniversity = Find(settings.GetString(SettingsKeys.University))
            ?? Find(universities.DefaultUniversityId)
            ?? Universities.FirstOrDefault();

        SignInCommand = new AsyncRelayCommand(SignInAsync, CanStartSignIn);
        StartPinCommand = new AsyncRelayCommand(StartPinAsync, CanStartSignIn);
        ConfirmPinCommand = new AsyncRelayCommand(ConfirmPinAsync, CanConfirmPin);
        CancelPinCommand = new RelayCommand(CancelPin, () => IsPinMode && !IsBusy);

        SetMessage(IsConfigured ? null : "Login_NotConfigured");

        auth.StateChanged += OnAuthStateChanged;
        _localization.PropertyChanged += OnLanguageChanged;
    }

    /// <summary>Czy aplikacja ma klucz USOS; bez niego zamiast przycisków jest komunikat.</summary>
    public bool IsConfigured { get; }

    /// <summary>Uczelnie do wyboru (lista rozwijana).</summary>
    public IReadOnlyList<UniversityChoice> Universities { get; }

    /// <summary>Wybrana uczelnia (element listy; binding dwukierunkowy z listą rozwijaną).</summary>
    public UniversityChoice? SelectedUniversity
    {
        get => _selectedUniversity;
        set
        {
            if (SetProperty(ref _selectedUniversity, value))
            {
                OnPropertyChanged(nameof(SelectedUniversityId));
                RefreshCommands();
            }
        }
    }

    /// <summary>Identyfikator wybranej uczelni.</summary>
    public string? SelectedUniversityId => _selectedUniversity?.Id;

    /// <summary>Czy trwa logowanie (przyciski nieaktywne, widoczny wskaźnik).</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RefreshCommands();
            }
        }
    }

    /// <summary>Czy widoczne jest pole PIN (strona zgody otwarta w trybie PIN).</summary>
    public bool IsPinMode
    {
        get => _isPinMode;
        private set
        {
            if (SetProperty(ref _isPinMode, value))
            {
                RefreshCommands();
            }
        }
    }

    /// <summary>PIN przepisany ze strony USOS.</summary>
    public string Pin
    {
        get => _pin;
        set
        {
            if (SetProperty(ref _pin, value ?? string.Empty))
            {
                ConfirmPinCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Komunikat (błąd, wygaśnięcie sesji, brak konfiguracji) w bieżącym języku; <see langword="null"/> – brak.</summary>
    public string? Message => _messageKey is null ? null : _localization[_messageKey];

    /// <summary>Czy jest komunikat do pokazania.</summary>
    public bool HasMessage => _messageKey is not null;

    /// <summary>Logowanie przez przeglądarkę z powrotem do aplikacji.</summary>
    public IAsyncRelayCommand SignInCommand { get; }

    /// <summary>Tryb PIN, krok 1: strona zgody w przeglądarce i pole PIN.</summary>
    public IAsyncRelayCommand StartPinCommand { get; }

    /// <summary>Tryb PIN, krok 2: potwierdzenie PIN-u.</summary>
    public IAsyncRelayCommand ConfirmPinCommand { get; }

    /// <summary>Rezygnacja z trybu PIN.</summary>
    public IRelayCommand CancelPinCommand { get; }

    private UniversityChoice? Find(string? id) =>
        id is null ? null : Universities.FirstOrDefault(u => string.Equals(u.Id, id, StringComparison.OrdinalIgnoreCase));

    private bool CanStartSignIn() => IsConfigured && !IsBusy && !IsPinMode && SelectedUniversityId is not null;

    private bool CanConfirmPin() => IsPinMode && !IsBusy && !string.IsNullOrWhiteSpace(Pin);

    private async Task SignInAsync()
    {
        var universityId = SelectedUniversityId;
        if (universityId is null)
        {
            return;
        }

        IsBusy = true;
        SetMessage(null);
        try
        {
            var result = await _coordinator.SignInWithBrowserAsync(universityId);
            switch (result.Status)
            {
                case SignInStatus.Success:
                    _settings.SetString(SettingsKeys.University, universityId);
                    break;
                case SignInStatus.Failed:
                    SetMessage("Login_Error");
                    break;
                default:
                    // Użytkownik zamknął przeglądarkę – to jego decyzja, bez komunikatu.
                    break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task StartPinAsync()
    {
        var universityId = SelectedUniversityId;
        if (universityId is null)
        {
            return;
        }

        IsBusy = true;
        SetMessage(null);
        try
        {
            _pinRequest = await _coordinator.BeginPinSignInAsync(universityId);
            Pin = string.Empty;
            IsPinMode = true;
        }
        catch (Exception)
        {
            SetMessage("Login_Error");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ConfirmPinAsync()
    {
        if (_pinRequest is null)
        {
            return;
        }

        IsBusy = true;
        SetMessage(null);
        try
        {
            var result = await _coordinator.CompletePinSignInAsync(_pinRequest, Pin);
            if (result.Status == SignInStatus.Success)
            {
                _settings.SetString(SettingsKeys.University, _pinRequest.UniversityId);
                ResetPin();
            }
            else
            {
                // Pole PIN zostaje: użytkownik może poprawić kod (request token jest ważny kilka minut).
                SetMessage("Login_PinError");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void CancelPin()
    {
        ResetPin();
        SetMessage(null);
    }

    private void ResetPin()
    {
        _pinRequest = null;
        Pin = string.Empty;
        IsPinMode = false;
    }

    private void SetMessage(string? key)
    {
        _messageKey = key;
        OnPropertyChanged(nameof(Message));
        OnPropertyChanged(nameof(HasMessage));
    }

    private void RefreshCommands()
    {
        SignInCommand.NotifyCanExecuteChanged();
        StartPinCommand.NotifyCanExecuteChanged();
        ConfirmPinCommand.NotifyCanExecuteChanged();
        CancelPinCommand.NotifyCanExecuteChanged();
    }

    private void OnAuthStateChanged(object? sender, AuthStateChangedEventArgs e)
    {
        switch (e.Reason)
        {
            case AuthStateChangeReason.Expired:
                SetMessage("Login_SessionExpired");
                break;
            case AuthStateChangeReason.SignedOut:
                SetMessage(IsConfigured ? null : "Login_NotConfigured");
                break;
            default:
                break;
        }
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e) => OnPropertyChanged(nameof(Message));
}
