# Architektura

Dokument żywy: opisuje stan po etapie E3 (klient USOS i logowanie) i kierunek dalszych etapów.
Przy elementach widać, czy są **zrobione**, czy **planowane** (z etapem). Szczegóły kodu i przepisy
„jak dodać” są w [przewodniku dewelopera](developer.md).

Elementy oznaczone *(niezweryfikowane)* wymagają sprawdzenia na żywym USOS API lub w kodzie bibliotek.

## 1. Kontekst systemu

```
                 ┌──────────────────────────────┐
                 │        USOS mobile           │
  użytkownik ───▶│  (Android, później iOS)      │
                 └──┬──────────┬──────────┬─────┘
                    │          │          │
     OAuth 1.0a +   │          │ zapis    │ udostępnianie
     HTTPS          ▼          ▼          ▼
         USOS API uczelni   kalendarz    plik .ics
         (np. usosapi.      w telefonie  (share sheet)
          polsl.pl)

  GitHub: Actions (CI, dokumentacja, wydania) → GitHub Pages (ta strona), Releases (APK)
```

- Jedyny serwer to USOS API. Aplikacja nie ma własnego backendu. To świadoma decyzja: klucz konsumenta
  jest wbudowany w APK, czego dokumentacja USOS nie zaleca przy aplikacjach publicznych, ale dla aplikacji
  prywatnej lub studenckiej jest to akceptowalne.
- **Ryzyko klucza w APK:** klucz i sekret konsumenta da się wyodrębnić z pliku APK. Pozwala to podszyć się
  pod aplikację (np. na stronie zgody USOS), ale nie daje dostępu do niczyjego konta – do tego potrzebny
  jest token użytkownika, który zostaje na jego telefonie. Ograniczenia: osobny klucz tylko dla tej
  aplikacji, poza repozytorium (sekrety GitHub w wydaniach); przy nadużyciu klucz można unieważnić
  w panelu deweloperskim USOS i wydać nową wersję.
- Dane lokalne użytkownika (własne zajęcia, reguły ukrycia, ulubione sale, ustawienia) nie opuszczają
  telefonu, z wyjątkiem eksportu do kalendarza.

## 2. Warstwy i projekty

```
UsosMobile.App  (MAUI: strony, moduły, implementacje usług na MAUI)
   │            │              │
   ▼            ▼              ▼
UsosMobile.Presentation   UsosMobile.Api      UsosMobile.Storage
(ViewModele, moduły,      (USOS przez HTTP,    (SQLite, migracje)
 interfejsy usług UI)      konfiguracja)
   │            │              │
   ▼            ▼              ▼
          UsosMobile.Core  (modele, abstrakcje, logika – bez MAUI, HTTP, SQLite)
```

| Projekt | TFM | Odpowiedzialność | Nie zawiera |
|---|---|---|---|
| `Core` | `net10.0` | modele domenowe, abstrakcje, logika: ustawienia, sesja i logowanie (`AuthService`), modele i interfejs danych USOS (zrobione); plan, parzystość, reguły, średnie, wolne sloty (planowane) | MAUI, HTTP, SQLite, JSON |
| `Api` | `net10.0` | konfiguracja uczelni i klucza, `UsosClient`, podpis OAuth1, kroki logowania, DTO, mapowanie na Core, błędy USOS, limit równoległości (zrobione) | UI, cache |
| `Storage` | `net10.0` | `AppDatabase`, migracje (zrobione); repozytoria cache i danych lokalnych (od E4) | logika biznesowa |
| `Presentation` | `net10.0` | ViewModele, kontrakt modułów, interfejsy usług UI, motywy jako dane, lokalizacja | MAUI |
| `App` | `net10.0-android` (+ `-ios` w E9) | powłoka Shell, moduły i strony, implementacje usług na MAUI (`Preferences`, `SecureStorage`, przeglądarka, zasoby, kolory, nawigacja), odbiór powrotu z logowania | logiki możliwej do przeniesienia niżej |
| `*.Tests` | `net10.0` | xUnit v3: Core, Api, Presentation, Integration (Core + Api + Storage + Presentation na fałszywych usługach i pliku SQLite) | połączeń z siecią |

**Projekt Presentation (D9).** ViewModele nie zależą od MAUI, więc testuje się je w xUnit bez emulatora.
Wszystko, co wymaga MAUI, jest za interfejsem i ma implementację w `App`.

Repozytoria łączące Api i Storage (strategia „najpierw cache”) powstaną w E3/E4. Ich miejsce
(moduł w `App` albo wspólna warstwa danych) zapadnie przy pierwszym repozytorium.

## 3. Moduły

```csharp
public interface IFeatureModule
{
    string Id { get; }
    IReadOnlyList<NavigationEntry> NavigationEntries { get; }  // zakładki i pozycje „Więcej”
    void RegisterServices(IServiceCollection services);        // strony, ViewModele, usługi
}

public sealed record NavigationEntry(
    string Route, string TitleKey, Type PageType,
    NavigationPlacement Placement,   // Tab (dolny pasek), More (lista w „Więcej”) albo RouteOnly (sama trasa)
    int Order, string? Icon = null,
    bool RequiresSignIn = false);    // bez sesji pozycja jest nieaktywna
```

- Lista modułów jest w jednym miejscu (`AppModules`). `ModuleCatalog` sprawdza ją przy starcie: unikalne
  `Id` i trasy, trasy bez `/`, od 1 do 5 zakładek.
- `AppShell` buduje dolny pasek z pozycji `Tab`, a trasy pozycji `More` rejestruje w Shell. Strony tworzy
  DI, więc dostają zależności w konstruktorze.
- **Zrobione:** `Timetable` (Plan), `Grades` (Oceny), `Rooms` (Sale), `More` (Więcej), `Settings` (Ustawienia),
  `Auth` (ekran logowania, trasa `RouteOnly`). Plan, Oceny i Sale mają na razie puste strony i wymagają
  logowania (`RequiresSignIn`).
- **Planowane:** `People` (E6), „O aplikacji”.
- Moduł nie odwołuje się do typów innego modułu. Przejścia (np. z planu do prowadzącego) idą przez
  trasy Shell z parametrami.

## 4. Przepływ danych: najpierw cache (planowane, od E4)

```
ViewModel.LoadAsync(ct)
  1. repo.GetCachedAsync()      → natychmiast pokaż (lub Shimmer, gdy pusto)
  2. repo.RefreshAsync(ct)      → USOS → mapowanie → zapis do SQLite
  3. pokaż nowe dane / przy błędzie zostaw stare + baner offline / komunikat
```

- Czas ważności cache zależy od typu danych (np. plan: krótki, lista sal: długi, sylabus: długi).
  Wartości ustalimy w etapach.
- Pull to Refresh wymusza krok 2 niezależnie od ważności.
- Wszystkie wywołania przyjmują `CancellationToken`; opuszczenie ekranu anuluje zapytania.

## 5. Konfiguracja i logowanie

**Konfiguracja (zrobione).** Plik `appsettings.secrets.json` spoza repozytorium jest wbudowywany
w aplikację, jeśli istnieje. Zawiera listę uczelni: `Id`, nazwę, adres USOS API i klucz konsumenta;
domyślnie PolSl. Każda uczelnia wymaga osobnego klucza z jej panelu deweloperskiego. Odczyt
z walidacją daje `UsosConfiguration` (opcje albo lista błędów); brak pliku nie zatrzymuje aplikacji.

**Logowanie OAuth 1.0a (zrobione):**

```
1. POST oauth/request_token  (oauth_callback = io.github.olimo54323.usosmobile://auth, scopes)
2. karta przeglądarki (Browser, Custom Tabs) → oauth/authorize?oauth_token=…
3. przekierowanie io.github.olimo54323.usosmobile://auth?oauth_token=…&oauth_verifier=…
   → WebAuthenticationCallbackActivity → BrowserAuthSession.Complete (tylko w pamięci)
   tryb PIN: oauth_callback = oob → użytkownik przepisuje PIN ze strony USOS
4. POST oauth/access_token → token + sekret → SecureStorage (jeden wpis JSON)
5. kolejne zapytania podpisane HMAC-SHA1 (consumer key/secret + token/secret) w nagłówku Authorization
```

- **Klasy:** `AuthService` (Core) trzyma jedną sesję, zapisuje ją w `ITokenStore` i zgłasza zmiany
  (`SignedIn`, `SignedOut`, `Expired`). `UsosAuthenticator` (Api) wykonuje kroki 1 i 4. `SignInCoordinator`
  (Presentation) łączy je z przeglądarką. `AuthGate` (Presentation) przy starcie wczytuje sesję, włącza
  i wyłącza zakładki oraz przechodzi do ekranu logowania lub do aplikacji.
- **Powrót z przeglądarki (D16).** Aktywność Androida odbiera adres powrotu i przekazuje go do
  `BrowserAuthSession`, zanim okno aplikacji wróci na ekran. Powrót okna bez adresu (karta zamknięta) kończy
  logowanie jako anulowane. Adres bez trwającego logowania albo z obcym schematem lub hostem jest
  ignorowany, a `AuthService` sprawdza, czy `oauth_token` z adresu to request token rozpoczętego logowania.
- Bez sesji zakładki Plan, Oceny i Sale są nieaktywne, a ekran logowania leży na stosie „Więcej”.
  Po odpowiedzi 401 sesja jest usuwana (`AuthService.HandleUnauthorizedAsync`) i aplikacja wraca do
  logowania bez utraty danych lokalnych. Do decyzji (E7): czy Sale (`tt/room`, sam klucz konsumenta) mogą
  działać bez logowania.
- **Scopes:** `studies|grades|offline_access|email|photo`. `offline_access` daje token bez wygasania po
  2 godzinach. „Wyloguj” usuwa token z telefonu; dostęp po stronie USOS cofa się na stronie
  `…/apps/` USOS API uczelni.
- Podpis OAuth1 jest testowany na przykładach z RFC 5849 (§1.2 i baza podpisu z §3.4.1).

**Dane z USOS (zrobione, bez cache):** `IUsosDataSource` (Core) z implementacją `UsosDataSource` (Api):
profil użytkownika (`users/user`) i cykle dydaktyczne (`terms/terms_index`). Zapytanie podpisuje sesja
z `AuthService`; odpowiedź 401 kończy sesję, a wyjątek idzie do wywołującego. Cache dojdzie w E4.

## 6. Dane lokalne

| Miejsce | Zawartość | Stan |
|---|---|---|
| `Preferences` | ustawienia: motyw, preset kolorów, język, wybrana uczelnia | zrobione |
| SQLite `schema_version` | wykonane migracje (wersja, opis, czas) | zrobione |
| SQLite: cache per typ danych | odpowiedzi USOS zmapowane na modele, czas pobrania | E4+ |
| SQLite `custom_activities` | własne zajęcia: tytuł, sala, typ, start i koniec, reguła powtarzania, zakres dat | E4 |
| SQLite `hide_rules` | reguły ukrycia: zakres (termin, seria, typ zajęć przedmiotu, przedmiot), klucze, parzystość | E4 |
| SQLite `favorite_rooms` | ulubione sale | E7 |
| SQLite `calendar_export_map` | zajęcia → zdarzenia w kalendarzu telefonu (aktualizacja zamiast duplikatów) | E4 |
| `SecureStorage` | sesja: uczelnia, token i sekret OAuth (jeden wpis JSON `usos.session`, wersja 1); klucz szyfrujący w Android Keystore | zrobione |

**Kopia zapasowa Androida** pomija plik `SecureStorage` (reguły `auto_backup_rules.xml` do Androida 11
i `data_extraction_rules.xml` od Androida 12). Przywrócony na innym telefonie zaszyfrowany wpis i tak
nie dałby się odczytać; nieczytelny magazyn `AuthService` traktuje jak brak sesji i czyści.

Zasady migracji:
- migracja i jej wpis w `schema_version` idą w jednej transakcji;
- numeracja 1…N jest sprawdzana przy starcie;
- migracje uruchamiają się przy pierwszym użyciu bazy;
- baza nowsza niż aplikacja daje wyjątek zamiast pracy na nieznanym schemacie.

## 7. Kluczowe algorytmy w Core (planowane)

- **`WeekParity`** – numer tygodnia liczony od poniedziałku tygodnia zawierającego `term.start_date`;
  tydzień 1 jest nieparzysty.
- **`RecurrenceRule`** – `Once | Weekly | EvenWeeks | OddWeeks` z zakresem dat; rozwija wystąpienia
  w zadanym oknie.
- **`HideRule`** – dopasowanie zajęć z USOS do reguły: zakres i opcjonalna parzystość.
- **`TimetableComposer`** – `plan(okno) = zajęcia USOS(okno) − pasujące HideRule + rozwinięte własne
  zajęcia`. Ukryte zajęcia są oznaczane (dla trybu „pokaż ukryte”), a nie usuwane.
- **`EctsWeightedAverage`** (`IAverageStrategy`) – Σ(ocena × ECTS) / 30 (semestr) lub / 60 (rok
  październik–wrzesień). Liczy ocenę z ostatniego terminu albo wszystkie (ustawienie). Pomija oceny
  nieliczbowe. Zwraca też sumę ECTS i ostrzeżenia.
- **`FreeSlotFinder`** – na wejściu zajętość sal (przedziały) i kryteria:
  - tryb wyszukiwania: sale wolne w całym przedziale [od, do] danego dnia;
  - tryb egzaminu: część wspólna wolnych okien wszystkich wybranych sal, w godzinach pracy, w zakresie
    dni, okna nie krótsze niż czas trwania; wynik pogrupowany po dniach.

## 8. Motywy i lokalizacja (zrobione)

- **Presety kolorów** są danymi C# (`ColorPresets`): role wzorowane na Material 3 (Primary, OnPrimary,
  Surface, SurfaceContainer…) oraz kolory typów zajęć, w wariancie jasnym i ciemnym. Na start są trzy
  presety z Material Theme Builder: niebieski (domyślny), zielony i fioletowy. Test pilnuje kontrastu
  WCAG AA.
- `MauiThemeService` buduje z wybranego schematu `ResourceDictionary` i podmienia go w zasobach aplikacji.
  Widoki używają wyłącznie `DynamicResource`, więc zmiana działa w locie. Tryb „Systemowy” reaguje
  na przełączenie motywu w telefonie.
- Dynamiczny kolor z tapety (Android 12+): planowany, sposób do ustalenia.
- **Lokalizacja:** `Strings.resx` (polski) i `Strings.en.resx`. `LocalizationService` zgłasza zmianę
  wszystkich tekstów naraz, a `{loc:Translate}` i `LocalizedBinding` odświeżają je bez restartu.
  Wybór: Systemowy, PL albo EN; „Systemowy” daje polski dla telefonu po polsku, a angielski dla każdego
  innego języka. Język decyduje też o polu `LangDict` z USOS.

## 9. Zasady wykonania (UI bez zacięć)

- `async`/`await` wszędzie, `CancellationToken` w każdym wywołaniu sieciowym i bazodanowym.
- Bez `async void` (poza handlerami zdarzeń), bez `Task.Run` dla kodu UI, bez `.Result` i `.Wait()`.
- Kolekcje powiązane z UI zmieniane tylko na wątku głównym. Duże aktualizacje to podmiana całej
  kolekcji zamiast wielu `Add`.
- `HttpClient` przez `IHttpClientFactory`. W wyszukiwarce sal limit równoległości (`SemaphoreSlim`)
  i wyniki przyrostowe przez `IAsyncEnumerable` z możliwością anulowania.
- Proste szablony elementów list. `WeekTimetableView` rysowany na `GraphicsView`: jedno płótno zamiast
  wielu kontrolek.

## 10. Punkty rozszerzeń

| Rozszerzenie | Co zrobić |
|---|---|
| nowa funkcja | nowy moduł `IFeatureModule` + jedna linia w `AppModules` |
| inna uczelnia | wpis na liście `Universities` w pliku sekretów z kluczem zarejestrowanym na tej uczelni; w kodzie brak założeń PolSl poza wartościami domyślnymi |
| nowy preset kolorów | wpis w `ColorPresets` (z Material Theme Builder) + nazwa w obu plikach `.resx` |
| nowy język | plik `Strings.<język>.resx`, wartość w `AppLanguage`, reguła w `LanguageResolver` |
| zmiana schematu bazy | nowa migracja `IMigration` na końcu `StorageMigrations.All` |
| nowa metoda USOS | DTO i wpis w `UsosJsonContext` (Api), model i metoda w `IUsosDataSource` (Core), fixture i test (przepis w przewodniku dewelopera) |
| inna strategia średniej | nowa implementacja `IAverageStrategy` (E5) |
| iOS | target `net10.0-ios` + implementacje platformowe (kalendarz: EventKit) i schemat URL (E9) |

## 11. Rejestr decyzji

| # | Decyzja | Uzasadnienie | Odrzucone |
|---|---|---|---|
| D1 | Nowe repozytorium zamiast czyszczenia starego | wyciek klucza i ~7 tys. binariów w historii | czyszczenie, `git filter-repo` |
| D2 | .NET 10 MAUI, C# | znajomość C#, logika testowalna w xUnit, możliwy port na iOS | Flutter (nowy język), Kotlin (tylko Android) |
| D3 | Syncfusion Toolkit (MIT) + CommunityToolkit.Maui, dodawane, gdy pierwszy raz potrzebne | najwięcej kontrolek UX (Shimmer, Pull to Refresh, Bottom Sheet) za darmo; w E1 wystarczyły wbudowane | UraniumUI (drugi styl), DevExpress (płatny) |
| D4 | Własny widok tygodnia na `GraphicsView` | brak darmowego widoku dnia i tygodnia; pełna zgodność z motywem | Syncfusion/DevExpress Scheduler (płatne) |
| D5 | `HttpClient` + własny OAuth1 + `System.Text.Json` | mniej zależności, pełna kontrola podpisu, testy na RFC 5849 | RestSharp, Newtonsoft |
| D6 | Najpierw cache (SQLite), potem sieć | płynny UI, praca offline | zapytania przy każdym wejściu |
| D7 | Wolne sale liczone lokalnie z `tt/room` | USOS nie ma metody „wolne sale” | — |
| D8 | Dokumentacja DocFX na GitHub Pages | wzorzec z GeoBench-Projekt, referencja API z komentarzy XML | MkDocs |
| D9 | Projekt `Presentation` bez MAUI | ViewModele testowalne w xUnit bez emulatora | ViewModele w `App` |
| D10 | Tylko polski i angielski; „Systemowy” = polski albo angielski | grupa docelowa; inne języki mogą dojść później | pełna lista języków |
| D11 | Lista uczelni w pliku sekretów, domyślnie PolSl | wybór uczelni przy logowaniu (E3) bez zmian w kodzie | jedna instancja na sztywno |
| D12 | Migracje w tabeli `schema_version`; baza nowsza niż aplikacja → wyjątek | historia migracji; brak ryzyka pracy na nieznanym schemacie | `PRAGMA user_version`; kasowanie bazy |
| D13 | `sqlite-net-pcl` na SQLitePCLRaw 2.x z przypiętym natywnym SQLite 2.1.14 | luka CVE-2025-6965 w 2.1.11; 3.x ma niekompatybilne zmiany | SQLitePCLRaw 3.x, Microsoft.Data.Sqlite, LiteDB |
| D14 | CI na `ubuntu-24.04` z workloadem `maui-android` | aplikacja tylko na Androida, który buduje się na Linuksie; przypięta wersja obrazu | `windows-latest`, `ubuntu-latest` (zmiana na 26.04) |
| D15 | Wydania: tylko podpisany APK; bez testów UI (Appium) w CI | instalacja ręczna; AAB dopiero przy decyzji o Google Play | AAB od razu, Appium |
| D16 | Własny odbiór powrotu z logowania (`BrowserAuthSession` + aktywność Androida), karta przez `Browser` | MAUI `WebAuthenticator` na telefonie z Chrome nie otwierał karty i czekał bez końca; `Browser` działał (tryb PIN) | `WebAuthenticator` |
| D17 | Jedna sesja naraz; zmiana uczelni = wylogowanie i ponowne logowanie | prostszy stan i magazyn; studenci zwykle mają jedną uczelnię | kilka kont |
| D18 | Tryb PIN (`oob`) jako druga droga logowania | działa, gdy powrót z przeglądarki zawiedzie | tylko adres powrotu |
| D19 | Lista wydziałów przeniesiona do E7 (wyszukiwarka sal) | moduł `fac` nie ma listy wydziałów; potrzebna dopiero przy salach | E3 |
