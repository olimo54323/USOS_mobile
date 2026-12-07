# Przewodnik dewelopera

Stan na koniec etapu E3 (klient USOS i logowanie). Wymagania, konfiguracja klucza USOS i komendy
budowania są w [README](../README.md).

## 1. Struktura solucji

```
USOS_mobile.slnx
├─ src/
│  ├─ UsosMobile.Core          domena i logika, bez MAUI, HTTP i SQLite (ustawienia, sesja, modele USOS)
│  ├─ UsosMobile.Api           klient USOS API: konfiguracja, podpis OAuth1, logowanie, dane użytkownika
│  ├─ UsosMobile.Storage       SQLite: AppDatabase i migracje
│  ├─ UsosMobile.Presentation  ViewModele, kontrakt modułów, interfejsy usług UI, motywy, lokalizacja, logowanie
│  └─ UsosMobile.App           aplikacja MAUI: strony, moduły, implementacje usług na MAUI
└─ tests/
   ├─ UsosMobile.Core.Tests          ustawienia, sesja (AuthService, magazyn), teksty dwujęzyczne
   ├─ UsosMobile.Api.Tests           konfiguracja, podpis OAuth1, klient, logowanie, dane (fixtures JSON)
   ├─ UsosMobile.Presentation.Tests  katalog modułów, motywy, lokalizacja, logowanie, ViewModele
   └─ UsosMobile.Integration.Tests   baza i migracje na pliku tymczasowym, scenariusze e2e na fałszywym USOS
```

Zależności: `App → Presentation, Api, Storage → Core`. Projekty testowe odwołują się tylko do
testowanych projektów.

**ViewModele poza MAUI (decyzja D9).** `Presentation` nie zależy od MAUI, więc ViewModele testuje się
w xUnit bez emulatora. Wszystko, co wymaga MAUI (Shell, `Preferences`, zasoby, kolory), jest za
interfejsem z `Presentation` lub `Core` i ma implementację w `App`:

| Interfejs | Implementacja w App |
|---|---|
| `ISettingsStore` (Core) | `PreferencesSettingsStore` |
| `IThemeService` | `MauiThemeService` |
| `ILocalizationService` | `LocalizationService` (Presentation) na `ResourceManager` z `Strings.resx` |
| `INavigationService` | `ShellNavigationService` |
| `ISecretStore` (Core) | `MauiSecretStore` na `SecureStorage` |
| `IExternalBrowser` | `MauiExternalBrowser` na `Browser` i `BrowserAuthSession` |

Wspólne ustawienia budowania są w `Directory.Build.props`: `Nullable`, `ImplicitUsings`
i `TreatWarningsAsErrors`, więc każde ostrzeżenie przerywa build. Wersje pakietów są tylko
w `Directory.Packages.props` (Central Package Management).

## 2. Moduły

Każda funkcja aplikacji (Plan, Oceny, Sale, Więcej, Ustawienia) jest modułem `IFeatureModule`:

- `Id`: unikalny identyfikator;
- `NavigationEntries`: pozycje nawigacji (`NavigationEntry`): trasa, klucz tekstu, typ strony,
  miejsce (`Tab` – dolny pasek albo `More` – lista w zakładce „Więcej”), kolejność, opcjonalna ikona;
- `RegisterServices`: rejestracja stron i ViewModeli w DI.

`AppModules.Create()` to jedyne miejsce z listą modułów. `ModuleCatalog` sprawdza ją już w konstruktorze,
więc błąd zatrzymuje aplikację przy starcie i wychodzi w testach. Wymagania:
- unikalne `Id` i trasy;
- trasa niepusta i bez `/`;
- od 1 do 5 zakładek na dolnym pasku.

`AppShell` buduje dolny pasek z `ModuleCatalog.Tabs`, a trasy pozycji „Więcej” rejestruje przez
`Routing.RegisterRoute`. Strony tworzy DI, więc mogą przyjmować zależności w konstruktorze.

**Dodanie modułu:**
1. W `src/UsosMobile.App/Modules/<Nazwa>/` utwórz stronę i klasę `<Nazwa>Module : IFeatureModule`
   (wzorzec: `TimetableModule` dla zakładki, `SettingsModule` dla pozycji „Więcej”).
2. W `RegisterServices` zarejestruj stronę (`AddTransient`) i ViewModel. ViewModel, który subskrybuje
   zmianę języka, rejestruj jako `AddSingleton`, żeby nie zostawiał subskrypcji przy każdym wejściu.
3. Dodaj klucz nazwy do obu plików `.resx` (rozdział 4) i ikonę SVG do `Resources/Images`.
   Ikony pochodzą z Material Symbols, w rozmiarze 24. Kolor nie ma znaczenia, bo Shell koloruje ikony zakładek.
4. Dopisz moduł w `AppModules.Create()`.

## 3. Motywy

Kolory są danymi, nie zasobami XAML:
- `ColorRole`: role wzorowane na Material 3 (Primary, OnPrimary, Surface, SurfaceContainer…) oraz kolory
  typów zajęć;
- `ColorScheme`: komplet ról;
- `ColorPreset`: wariant jasny i ciemny;
- `ColorPresets`: katalog presetów: niebieski (domyślny), zielony, fioletowy.

`ThemeResolver` wybiera wariant (tryb „Systemowy” idzie za ustawieniem telefonu).

`MauiThemeService` buduje z wybranego schematu `ResourceDictionary` i podmienia go w zasobach aplikacji.
Style w `Resources/Styles/Styles.xaml` odwołują się do kolorów wyłącznie przez `{DynamicResource <rola>}`,
dzięki czemu zmiana motywu przemalowuje interfejs od razu. W nowych widokach też używaj tylko
`DynamicResource` z nazwą roli, bez kolorów wpisanych na sztywno.

**Dodanie presetu:**
1. Wygeneruj schemat w Material Theme Builder z wybranego koloru źródłowego i wyeksportuj JSON
   (`light` i `dark`).
2. Dopisz preset w `ColorPresets.All`: stałą z `Id`, klucz nazwy `Preset_<Nazwa>` i wartości ról.
3. Dodaj klucz nazwy do obu plików `.resx`.
4. Uruchom testy: `ColorPresetsTests` sprawdzają komplet ról i kontrast tekstu do tła (WCAG AA, ≥ 4,5:1).

## 4. Lokalizacja

Teksty są w `src/UsosMobile.App/Resources/Strings/`:
- `Strings.resx`: polski, język domyślny (`NeutralLanguage=pl`);
- `Strings.en.resx`: angielski.

W XAML używa się `Text="{loc:Translate Klucz}"`, a w kodzie `LocalizedBinding.Create(localization, klucz)`
(np. nazwy zakładek w `AppShell`). ViewModele pobierają teksty z indeksatora `ILocalizationService` i
odświeżają je w obsłudze `PropertyChanged`. `LocalizationService.SetLanguage` zgłasza zmianę wszystkich
tekstów naraz, więc język przełącza się bez restartu.

Ustawienie „Systemowy”: telefon po polsku daje polski, każdy inny język angielski (`LanguageResolver`;
kultury `pl-PL` i `en-GB`).

**Dodanie tekstu:** dopisz klucz do **obu** plików `.resx`. `AppStringsResxTests` porównuje zestawy
kluczy, więc brak tłumaczenia wychodzi w testach, a nie na ekranie.

## 5. Ustawienia

`AppSettings` (Core) przechowuje:
- tryb motywu;
- język;
- preset kolorów (`null` oznacza domyślny).

`SettingsService` zapisuje je w `ISettingsStore` (na telefonie: MAUI `Preferences`) pod kluczami
z `SettingsKeys`. Enumy są zapisywane jako nazwy, nie liczby, więc zmiana kolejności w enumie nie zmienia
znaczenia zapisanych danych. Brakująca lub nieprawidłowa wartość w magazynie daje wartość domyślną,
nigdy wyjątek.

Przy starcie `App.CreateWindow` najpierw ustawia język, potem motyw. `SettingsViewModel` zapisuje
i stosuje wybór od razu. Samo otwarcie ekranu niczego nie zapisuje.

## 6. Konfiguracja USOS

Plik `appsettings.secrets.json` (format i instrukcja w README) jest wbudowywany w aplikację jako zasób,
tylko jeśli istnieje. Odczytuje go `UsosOptionsReader` (Api):
- **wynik:** `UsosConfiguration` z `UsosOptions` (lista `UsosUniversity` i uczelnia domyślna) albo z listą błędów;
- **walidacja:** https, adres bezwzględny zakończony `/`, niepuste pola, unikalne `Id`, istniejąca
  uczelnia domyślna;
- **błędy:** zbierane wszystkie naraz, a komunikaty nie zawierają wartości z pliku;
- **sekrety:** `ToString()` obu rekordów maskuje klucz i sekret, więc obiekt można bezpiecznie logować;
- **wybór uczelni:** `UsosOptions.Find(id)` zwraca uczelnię domyślną, gdy zapamiętanej uczelni nie ma już
  w pliku.

`MauiProgram` rejestruje `UsosConfiguration` w DI i zapisuje wynik w logu (w Debug: okno Output).
Brak konfiguracji nie zatrzymuje aplikacji; ekran logowania pokazuje wtedy, że logowanie jest niedostępne.

## 7. Klient USOS API

`UsosClient.CallAsync<T>(baseUrl, method, arguments, credentials, responseType, ct)` (Api):
- wysyła `POST {adres uczelni}services/{metoda}` z parametrami w ciele formularza i podpisem OAuth 1.0a
  w nagłówku `Authorization` (`OAuthSigner`, HMAC-SHA1); sekrety służą tylko do podpisu;
- wymaga HTTPS (inaczej `ArgumentException`);
- czeka na wspólny limit równoczesnych zapytań (`UsosRequestLimiter`, 4);
- odczytuje JSON przez kontekst generowany przy kompilacji (`UsosJsonContext`, nazwy `snake_case`
  → właściwości C#), więc działa po przycinaniu kodu w Release;
- błędy zamienia na `UsosApiException` z `Kind`: `Unauthorized` (401), `Forbidden` (403), `BadRequest`,
  `RateLimited` (429), `Server` (5xx), `Network` (brak połączenia, limit czasu 30 s), `InvalidResponse`
  (nieczytelna odpowiedź). Treść błędu USOS (`message`, `error`) trafia do `UsosMessage` i `UsosError`.

`HttpClient` pochodzi z `IHttpClientFactory` (klient nazwany `UsosApi`). Usługi-singletony
(`UsosAuthenticator`, `UsosDataSource`) tworzą `UsosClient` na każde wywołanie przez `UsosClientFactory`.

**Dane dla zalogowanego użytkownika** daje `IUsosDataSource` (Core), implementacja `UsosDataSource` (Api):
- `GetCurrentUserAsync` – `users/user` (`id|first_name|last_name|student_number`);
- `GetTermsAsync(activeOnly)` – `terms/terms_index`.

Zapytanie podpisuje bieżąca sesja z `AuthService` (bez sesji: `InvalidOperationException`). Odpowiedź 401
kończy sesję przez `AuthService.HandleUnauthorizedAsync`, a wyjątek idzie dalej. Teksty dwujęzyczne USOS
(`LangDict`) to `LocalizedText`; `Get(kod języka)` zwraca drugi język, gdy w wybranym tekst jest pusty.

**Dodanie metody USOS:**
1. Sprawdź metodę na stronie USOS API uczelni (`…/developers/api/services/…`): parametry, pola w `fields`
   (podpola podaje się jawnie, np. `path[id|name]`), wymagane scopes.
2. W Api dopisz rekord DTO (`Data/UsosDtos.cs`) i atrybut `[JsonSerializable]` w `UsosJsonContext`.
3. W Core dodaj model i metodę w `IUsosDataSource` (z komentarzem XML – Core generuje dokumentację).
4. W `UsosDataSource` wywołaj metodę przez prywatne `CallAsync` i przepisz DTO na model (daty przez
   `DateOnly.TryParseExact`, błąd → `UsosErrorKind.InvalidResponse`).
5. Dodaj przykładową odpowiedź do `tests/UsosMobile.Api.Tests/Fixtures/` i testy w `UsosDataSourceTests`
   (zapytanie, mapowanie, brakujące pola).

## 8. Logowanie i sesja

- `AuthService` (Core): jedna sesja (`UsosSession`: uczelnia i `AccessToken`), logowanie
  (`BeginSignInAsync`, `CompleteSignInAsync`), `SignOutAsync`, `HandleUnauthorizedAsync`; zdarzenie
  `StateChanged` z powodem `SignedIn`, `SignedOut` albo `Expired`. Bez `ConfigureAwait(false)`, więc
  zdarzenie przychodzi na wątku UI.
- `SecretTokenStore` (Core) zapisuje sesję jako jeden wpis JSON w `ISecretStore` (na telefonie
  `SecureStorage`). Nieczytelny wpis oznacza brak sesji.
- `UsosAuthenticator` (Api): `oauth/request_token` (scopes `UsosAuthenticator.Scopes`) i
  `oauth/access_token`; odpowiedzi tych metod są w formacie formularza, nie JSON.
- `SignInCoordinator` (Presentation): logowanie z adresem powrotu (`AuthCallback.Url`) albo kodem PIN.
  Błędy zwraca w `SignInResult`, a `LoginViewModel` pokazuje komunikat.
- Powrót z przeglądarki: `MauiExternalBrowser` zaczyna oczekiwanie w `BrowserAuthSession` i otwiera kartę
  przez `Browser`. `WebAuthenticationCallbackActivity` (Android) przekazuje adres do
  `BrowserAuthSession.Complete`, a `App` zgłasza powrót okna (`AppResumed`), co bez adresu oznacza
  zamkniętą kartę. Parametry z adresu są tylko w pamięci.
- `AuthGate` (Presentation): zakładki z `RequiresSignIn` są aktywne tylko z sesją; bez sesji ekran
  logowania (`//more/login`), po zalogowaniu pierwsza zakładka.
- „Więcej” (`MoreViewModel`) pobiera profil raz na sesję przy wejściu na ekran; przy błędzie pokazuje
  nazwę uczelni.

## 9. Baza i migracje

`AppDatabase` (Storage) to plik SQLite `usosmobile.db3` w katalogu danych aplikacji (biblioteka
`sqlite-net-pcl`). Pierwsze `GetConnectionAsync()` doprowadza schemat do najnowszej wersji, a równoległe
wywołania czekają na jedną inicjalizację. Nieudana inicjalizacja nie jest zapamiętywana, więc kolejne
wywołanie spróbuje ponownie.

`MigrationRunner`:
- zapisuje wykonane migracje w tabeli `schema_version` (wersja, opis, czas UTC);
- wykonuje każdą migrację razem z jej wpisem w jednej transakcji, więc błąd wycofuje ją w całości;
- sprawdza w konstruktorze, czy wersje tworzą ciąg 1, 2, … N;
- gdy baza ma wersję nowszą niż aplikacja (po cofnięciu wersji), rzuca wyjątek zamiast pracować
  na nieznanym schemacie.

**Dodanie migracji:**
1. Utwórz `Migration00N<Opis> : IMigration` w `src/UsosMobile.Storage/Migrations/` z kolejnym numerem.
   `Apply` dostaje połączenie z otwartą transakcją, więc nie otwieraj własnej.
2. Dopisz ją na końcu `StorageMigrations.All`.
3. Dodaj test w `Integration.Tests/Storage`.

**Migracji wydanej w aplikacji nie zmienia się.** Poprawka schematu to zawsze nowa migracja.

**Natywny SQLite.** `SQLitePCLRaw.lib.e_sqlite3` i `.android` są przypięte w `Directory.Packages.props`
do 2.1.14 (pinning przechodni). Ostatni `bundle_green` (2.1.11) ciągnie natywny SQLite z luką
CVE-2025-6965. Linia SQLitePCLRaw 3.x ma niekompatybilne zmiany, a jej zgodność z `sqlite-net-pcl`
nie została sprawdzona. Do tematu wracamy, gdy `sqlite-net-pcl` wyda wersję pod 3.x.
Wymóg stron 16 KB (Google Play) jest spełniony w wydaniu v0.1.0. Sposób sprawdzenia opisuje
[CI/CD](ci.md) (rozdział „Wymóg stron 16 KB”); powtórz go po zmianie pakietu z biblioteką natywną.

## 10. Testy

```powershell
dotnet test --solution USOS_mobile.slnx
```

- xUnit v3 (projekty testowe są programami, `OutputType Exe`) w trybie Microsoft.Testing.Platform
  ustawionym w `global.json`.
- Fałszywe usługi MAUI (magazyn ustawień w pamięci, motyw, lokalizacja, nawigacja) zapamiętują wywołania.
  Fałszywa lokalizacja zwraca tekst `"<język>:<klucz>"`, np. `"pl:Theme_Dark"`, więc w testach widać,
  w jakim języku powstał tekst.
- Testy bazy działają na pliku w katalogu tymczasowym, osobnym dla każdego testu.
- `FirstRunScenarioTests` (Integration) symuluje pierwsze uruchomienie, zmianę ustawień i restart
  na prawdziwych klasach Core, Presentation, Storage i Api.
- **Bez sieci:** testy Api używają `FakeHttpMessageHandler` (zapamiętuje zapytania, zwraca odpowiedzi
  z testu) i odpowiedzi z `Fixtures/*.json`. Testy Integration mają `FakeUsosServer` – fałszywy USOS
  z logowaniem, `users/user`, `terms/terms_index`, cofnięciem tokenu (401) i trybem bez sieci.
- `SignInFlowTests` i `SignInScenarioTests` (Integration) sprawdzają logowanie, restart z zachowaniem
  sesji, 401, zamknięcie karty i brak sieci na prawdziwych klasach logowania, danych i ViewModeli.
  Przeglądarkę zastępuje atrapa podająca adres powrotu do `BrowserAuthSession`.

**CI:** każdy push i pull request do `main` uruchamia w GitHub Actions build Release i wszystkie testy
(workflow CI). W podsumowaniu przebiegu są artefakty `wyniki-testow` (raporty TRX) i `usosmobile-debug-apk`
(APK do instalacji na emulatorze lub telefonie). Pull request łączymy dopiero przy zielonym CI.
Workflowy, sekrety i wydania opisuje [CI/CD](ci.md).

**Kontener DI** sprawdza sama aplikacja: w Debug `MauiProgram` włącza `ValidateOnBuild` i `ValidateScopes`,
więc brakująca rejestracja zatrzymuje start z czytelnym wyjątkiem. Rejestracje przez fabrykę (lambda)
nie są tak sprawdzane.

**Scenariusz ręczny** (emulator, Debug), do powtórzenia przy zmianach powłoki lub ustawień:
1. Start: 4 zakładki, każda otwiera stronę.
2. Więcej → Ustawienia → ciemny motyw, zielony preset, English: zmiana od razu, łącznie z nazwami zakładek.
3. Zamknięcie aplikacji (usunięcie z ostatnich) i ponowne uruchomienie: ustawienia zachowane.
4. Motyw „Systemowy” i przełączenie trybu ciemnego w Androidzie: aplikacja zmienia motyw.
5. Okno Output: wpis o konfiguracji USOS (informacja albo ostrzeżenie, zależnie od pliku sekretów).

**Scenariusz ręczny logowania** (telefon; emulator Pixel 5 API 34 pada przy pierwszym uruchomieniu Chrome),
do powtórzenia przy zmianach logowania lub „Więcej”:
1. Świeża instalacja: „Niezalogowany”, Plan, Oceny i Sale wyszarzone, ekran logowania.
2. „Zaloguj” → zgoda w karcie Chrome → powrót: zakładki aktywne, w „Więcej” imię i nazwisko, numer albumu
   i uczelnia.
3. Język angielski: „Student ID …”.
4. Restart aplikacji: nadal zalogowany.
5. Tryb samolotowy i restart: sama nazwa uczelni, bez awarii; po włączeniu sieci dane wracają.
6. „Wyloguj” z potwierdzeniem; restart: nadal niezalogowany.
7. „Zaloguj” i strzałka wstecz w karcie: kółko znika, bez komunikatu.
8. Logowanie kodem PIN.
