# Architektura

Dokument żywy: opisuje stan po etapie E4 (plan zajęć) i kierunek dalszych etapów.
Przy elementach widać, czy są **zrobione**, czy **planowane** (z etapem). Szczegóły kodu i przepisy
„jak dodać” są w [przewodniku dewelopera](developer.md).

Elementy oznaczone *(niezweryfikowane)* wymagają sprawdzenia na żywym USOS API lub w kodzie bibliotek.

## 1. Kontekst systemu

```
                 ┌──────────────────────────────┐
                 │        USOS mobile           │
  użytkownik ───▶│  (Android)                   │
                 └──┬──────────┬──────────┬─────┘
                    │          │          │
     OAuth 1.0a +   │          │ link     │ udostępnianie
     HTTPS          ▼          ▼          ▼
         USOS API uczelni   subskrypcja  plik .ics
         (np. usosapi.      webcal z     (share sheet)
          polsl.pl)         USOS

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
- **Zaciemnienie klucza (zrobione, D27).** Wydanie z CI zawiera plik sekretów zaciemniony losową maską
  (`appsettings.secrets.bin`, odczyt: `UsosSecretsObfuscation`), a krok kontroli sprawdza, że klucza
  i sekretu nie ma w APK jawnym tekstem. Cel to tylko automatyczne skanery (wyszukiwanie tekstu). To nie jest
  ochrona przed celowym atakiem: OAuth 1.0a podpisuje każde zapytanie sekretem, więc bez własnego serwera
  klucza nie da się ukryć. Build lokalny czyta zwykły `appsettings.secrets.json`.
- **Wymiana klucza:** nowy klucz w panelu deweloperskim USOS → podmiana sekretu `USOS_SECRETS_JSON` →
  wydanie (procedura w [CI](ci.md)) → sprawdzenie APK → unieważnienie starego klucza. Użytkownicy muszą
  zalogować się ponownie, bo token jest związany z kluczem.
- Dane lokalne użytkownika (własne zajęcia, zmiany terminów, reguły ukrycia, ulubione sale, ustawienia)
  nie opuszczają telefonu, z wyjątkiem pliku `.ics` udostępnionego przez użytkownika.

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
| `Core` | `net10.0` | modele domenowe, abstrakcje, logika: ustawienia, sesja i logowanie (`AuthService`), modele i interfejs danych USOS; plan: semestry, parzystość, reguły powtarzania i ukrycia, zmiany terminów, składanie tygodnia, eksport iCalendar, katalog sal (zrobione); średnie, wolne sloty (planowane) | MAUI, HTTP, SQLite, JSON |
| `Api` | `net10.0` | konfiguracja uczelni i klucza (z odczytem zaciemnionego pliku), `UsosClient`, podpis OAuth1, kroki logowania, DTO, mapowanie na Core, błędy USOS, limit równoległości (zrobione) | UI, cache |
| `Storage` | `net10.0` | `AppDatabase`, migracje, repozytoria cache planu i katalogu sal oraz danych lokalnych: reguł ukrycia, zajęć własnych i zmian terminów (zrobione) | logika biznesowa |
| `Presentation` | `net10.0` | ViewModele, kontrakt modułów, interfejsy usług UI, motywy jako dane, lokalizacja | MAUI |
| `App` | `net10.0-android` | powłoka Shell, moduły i strony, implementacje usług na MAUI (`Preferences`, `SecureStorage`, przeglądarka, zasoby, kolory, nawigacja), odbiór powrotu z logowania | logiki możliwej do przeniesienia niżej |
| `*.Tests` | `net10.0` | xUnit v3: Core, Api, Presentation, Integration (Core + Api + Storage + Presentation na fałszywych usługach i pliku SQLite) | połączeń z siecią |

**Projekt Presentation (D9).** ViewModele nie zależą od MAUI, więc testuje się je w xUnit bez emulatora.
Wszystko, co wymaga MAUI, jest za interfejsem i ma implementację w `App`.

Repozytoria łączące USOS i bazę (strategia „najpierw cache”) są w `Storage` (D20): interfejs w `Core`
(np. `ITimetableRepository`), implementacja w `Storage` dostaje `IUsosDataSource` z Core, więc `Storage`
nie zależy od `Api`.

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
  `Auth` (ekran logowania, trasa `RouteOnly`). Plan, Oceny i Sale wymagają logowania (`RequiresSignIn`);
  Oceny i Sale mają na razie puste strony. Plan (E4) ma też trasy `RouteOnly`: formularz zajęć, „Ukryte
  zajęcia”, „Zmodyfikowane zajęcia” i „Kalendarz Google” (`TimetableRoutes`).
- **Planowane:** `People` (E6), „O aplikacji”.
- Moduł nie odwołuje się do typów innego modułu. Przejścia (np. z planu do prowadzącego) idą przez
  trasy Shell z parametrami.

## 4. Przepływ danych: najpierw cache (zrobione w E4)

```
ViewModel.LoadAsync(ct)
  1. repo.GetCachedWeekAsync()  → natychmiast pokaż (lub Shimmer, gdy pusto)
  2. gdy brak, przeterminowany albo wymuszony: repo.RefreshWeekAsync(ct)
                                → USOS → mapowanie → zapis do SQLite
  3. pokaż nowe dane / przy błędzie zostaw stare + komunikat „bez sieci, plan z …” / błąd z ponowieniem
  4. w tle: następny tydzień do bazy (prefetch)
```

- **Ważność:** tydzień planu 6 godzin (`CachedWeek.RefreshAfter`), katalog sal 30 dni
  (`PlacesCatalog.RefreshAfter`). Dla innych danych (oceny, sylabus) wartości ustalimy w ich etapach.
- Odświeżenie przeciągnięciem wymusza krok 2 niezależnie od ważności.
- Błąd odświeżenia nigdy nie usuwa zapisanych danych.
- **Wylogowanie i wygaśnięcie sesji** czyszczą cache planu (repozytorium słucha `AuthService.StateChanged`);
  wynik odświeżenia przerwanego wylogowaniem nie trafia do bazy. Odświeżenie usuwa też tygodnie sprzed
  bieżącego semestru.
- **Dane użytkownika** (reguły ukrycia, zajęcia własne, zmiany terminów) nie są cache: mają właściciela
  (`owner_key` = uczelnia i identyfikator osoby z USOS, `CurrentUserKey`), zostają po wylogowaniu i wracają
  po ponownym zalogowaniu tej samej osoby (D24).
- Wszystkie wywołania przyjmują `CancellationToken`; przejście do innego tygodnia anuluje zapytania.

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

**Dane z USOS (zrobione):** `IUsosDataSource` (Core) z implementacją `UsosDataSource` (Api): profil
użytkownika (`users/user`), cykle dydaktyczne (`terms/terms_index`), plan studenta (`tt/student`, najwyżej
7 dni na zapytanie), przedmioty osoby (`courses/user`) i link subskrypcji planu (`tt/upcoming_share`).
`IUsosPlacesSource` (ta sama klasa) daje katalog wydziałów, budynków i sal (`fac/faculties`,
`fac/subfaculties_deep`, `geo/building_index`, `geo/buildings2`). Zapytanie podpisuje sesja z `AuthService`;
odpowiedź 401 kończy sesję, a wyjątek idzie do wywołującego.

## 6. Dane lokalne

| Miejsce | Zawartość | Stan |
|---|---|---|
| `Preferences` | ustawienia: motyw, preset kolorów, język, wybrana uczelnia, klucz osoby (`auth.userKey`), parzystość per semestr (`timetable.parity.*`), stan ostatniego eksportu `.ics` per semestr (`timetable.export.*`) | zrobione |
| SQLite `schema_version` | wykonane migracje (wersja, opis, czas) | zrobione |
| SQLite `timetable_weeks` (migracja 2) | cache planu: tydzień (poniedziałek), czas pobrania, wersja formatu, zajęcia jako JSON | zrobione |
| SQLite `hide_rules` (migracja 3, 4) | reguły ukrycia z właścicielem: zakres (termin, grupa, typ zajęć przedmiotu, przedmiot, zajęcia własne), klucze z USOS, tytuły PL i EN do listy, daty od–do, parzystość | zrobione |
| SQLite `custom_activities` (migracja 4) | zajęcia własne z właścicielem jako JSON: tytuł, typ, miejsce, reguła powtarzania, godziny, notatka | zrobione |
| SQLite `activity_overrides` (migracja 4) | zmiany terminów („Modyfikuj”) z właścicielem jako JSON: termin albo grupa, nowe wartości, dodawanie brakujących terminów | zrobione |
| SQLite `places_catalog` (migracja 5) | katalog wydziałów, budynków i sal per uczelnia jako JSON, czas pobrania | zrobione |
| SQLite `favorite_rooms` | ulubione sale | E7 |
| `SecureStorage` | sesja: uczelnia, token i sekret OAuth (jeden wpis JSON `usos.session`, wersja 1); klucz szyfrujący w Android Keystore | zrobione |

Wiersze z `payload` JSON mają `format_version`: nieznana wersja albo uszkodzony wpis jest pomijany (cache
pobierze się ponownie), zamiast zatrzymać aplikację. Nowe pola z wartością domyślną nie wymagają migracji.
Zapisu do kalendarza telefonu (dawny plan tabeli `calendar_export_map`) nie robimy – zamiast niego plik
`.ics` (D23).

**Kopia zapasowa Androida** pomija plik `SecureStorage` (reguły `auto_backup_rules.xml` do Androida 11
i `data_extraction_rules.xml` od Androida 12). Przywrócony na innym telefonie zaszyfrowany wpis i tak
nie dałby się odczytać; nieczytelny magazyn `AuthService` traktuje jak brak sesji i czyści.

Zasady migracji:
- migracja i jej wpis w `schema_version` idą w jednej transakcji;
- numeracja 1…N jest sprawdzana przy starcie;
- migracje uruchamiają się przy pierwszym użyciu bazy;
- baza nowsza niż aplikacja daje wyjątek zamiast pracy na nieznanym schemacie.

## 7. Kluczowe algorytmy w Core

Plan zajęć (zrobione w E4, katalog `Core/Timetable`):

- **`Semester` i `SemesterCalendar`** – semestry ze stałych dat: zimowy od 1 października, letni od 1 marca;
  tydzień 1 to tydzień pierwszego dnia roboczego. `tt/student` nie podaje cyklu, więc daty nie pochodzą
  z USOS (zasada ustalona dla PolSl).
- **`WeekParityResolver`** – numer i parzystość tygodnia semestru. Kolejność źródeł (D25): dane z USOS
  (zajęcia „co dwa tygodnie, parzyste/nieparzyste” – `UsosParitySignals`, większość sygnałów ze wszystkich
  tygodni semestru w pamięci), potem ustawienie użytkownika dla semestru, a bez niego tydzień 1 nieparzysty.
  Gdy rozstrzyga USOS, ustawienie jest ukryte.
- **`RecurrenceRule`** – `Once | Weekly | OddWeeks | EvenWeeks` od dnia do dnia; rozwija terminy zajęć
  własnych w tygodniu według parzystości.
- **`HideRule`** – zakres: termin, grupa (`unit_id` + numer grupy), typ zajęć w przedmiocie, przedmiot albo
  zajęcia własne; opcjonalnie od dnia, od–do i parzystość tygodni. Spotkania i egzaminy (bez grup) tylko
  pojedynczo.
- **`ActivityOverride`** – zmiana z „Modyfikuj”: jednego terminu (`Occurrence`, także przeniesienie na inny
  dzień) albo wszystkich terminów grupy (`Group`: sala, godziny, dzień, filtr parzystości). Zmiana grupy może
  dodawać brakujące terminy (`FillsGaps`, zakres od–do): w tygodniu, w którym USOS nie ma tych zajęć, powstaje
  termin przesunięty z oryginału.
- **`TimetableComposer.ComposeWeek`** – `tydzień = zajęcia USOS + rozwinięte zajęcia własne + brakujące terminy
  ze zmian; potem zmiany terminów; potem reguły ukrycia`. Ukryte zajęcia są oznaczane (dla „Pokaż ukryte”),
  a nie usuwane; zmienione mają oryginał (do „Przywróć oryginał” i do stałego UID w kalendarzu).
- **`TimetableExportService`** – cały semestr złożony jak na ekranie: tygodnie z pamięci, przeterminowane
  i brakujące z USOS (najwyżej 4 zapytania naraz), błąd tygodnia = tydzień z pamięci albo „brakujący”.
- **`IcsWriter`** (`Core/Calendar`) – iCalendar (RFC 5545): strefa `Europe/Warsaw` z `VTIMEZONE`, ucieczka
  znaków, zawijanie do 75 oktetów UTF-8, CRLF. `CalendarEventUid` – stały UID z klucza terminu sprzed zmian,
  więc przeniesiony termin zachowuje identyfikator. Skrót treści (`Fingerprint`) wykrywa zmianę planu od
  ostatniego eksportu.

Planowane:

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
- Proste szablony elementów list. `WeekTimetableView` (zrobione) rysowany na `GraphicsView`: jedno płótno zamiast
  wielu kontrolek; kolory z `DynamicResource`, położenie bloków liczone w Presentation (`WeekLayout`).

## 10. Punkty rozszerzeń

| Rozszerzenie | Co zrobić |
|---|---|
| nowa funkcja | nowy moduł `IFeatureModule` + jedna linia w `AppModules` |
| inna uczelnia | wpis na liście `Universities` w pliku sekretów z kluczem zarejestrowanym na tej uczelni; założenia PolSl w kodzie: wartości domyślne i daty semestrów (`Semester`: 1 października i 1 marca) – do przeniesienia do konfiguracji, gdy będzie potrzebna |
| nowy preset kolorów | wpis w `ColorPresets` (z Material Theme Builder) + nazwa w obu plikach `.resx` |
| nowy język | plik `Strings.<język>.resx`, wartość w `AppLanguage`, reguła w `LanguageResolver` |
| zmiana schematu bazy | nowa migracja `IMigration` na końcu `StorageMigrations.All` |
| nowa metoda USOS | DTO i wpis w `UsosJsonContext` (Api), model i metoda w `IUsosDataSource` (Core), fixture i test (przepis w przewodniku dewelopera) |
| inna strategia średniej | nowa implementacja `IAverageStrategy` (E5) |
| nowe dane w cache | interfejs repozytorium w Core, implementacja w Storage z tabelą „wiersz + JSON + `format_version`” i migracją (wzór: `TimetableRepository`, przepis w przewodniku dewelopera) |
| synchronizacja z Kalendarzem Google | Google Calendar API (logowanie Google, osobny kalendarz, wysyłanie różnic po stałym UID z `CalendarEventUid`) – rozszerzenie po 1.0, zapisane w planie |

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
| D20 | Repozytoria „najpierw cache”: interfejs w Core, implementacja w Storage | bez nowego projektu; testy na pliku SQLite i fałszywym serwerze USOS; logika zostaje w Core | projekt `UsosMobile.Data`, repozytoria w `App` (bez testów) |
| D21 | Syncfusion.Maui.Toolkit w E4: `SfShimmer`, `SfBottomSheet`, `SfSegmentedControl`; odświeżanie wbudowanym `RefreshView`; „Cofnij” paskiem na stronie | D3: dodawane, gdy pierwszy raz potrzebne; CommunityToolkit.Maui wciąż niepotrzebny | same wbudowane kontrolki, oba pakiety naraz |
| D22 | Cache planu: wiersz na tydzień z JSON, ważny 6 h, prefetch następnego tygodnia, czyszczony przy wylogowaniu i wygaśnięciu sesji | zmiana modelu bez migracji, atomowy zapis tygodnia; prywatność na telefonie przechodzącym w inne ręce | tabela wiersz na zajęcia |
| D23 | Kalendarz Google: subskrypcja z USOS (`tt/upcoming_share`) i plik `.ics` z planem z aplikacji | bez serwera i bez uprawnień do kalendarza; subskrypcja aktualizuje się sama, `.ics` ma ukrycia, zajęcia własne i zmiany | zapis przez `CalendarContract` (tylko kalendarz lokalny, nie na koncie), własny serwer subskrypcji, Google Calendar API w E4 (osobne logowanie i projekt Google Cloud – rozszerzenie na później) |
| D24 | Reguły ukrycia, zajęcia własne i zmiany terminów należą do osoby (`owner_key` = uczelnia i identyfikator z USOS) i zostają po wylogowaniu | ręczna praca nie ginie; inna osoba na tym telefonie ich nie widzi | czyszczenie wszystkiego przy wylogowaniu |
| D25 | Semestry ze stałych dat (1.10, 1.03); parzystość: najpierw USOS, potem ustawienie dla semestru, potem tydzień 1 nieparzysty; ustawienie widoczne tylko, gdy USOS nie rozstrzyga | `tt/student` nie podaje cyklu; planiści decydują o parzystości, a ustawienie jest awaryjne | `start_date` z `terms_index`, tylko ustawienie użytkownika |
| D26 | „Modyfikuj” jako nakładka na zajęcia z USOS (`ActivityOverride`), nie kopia; może dodawać brakujące terminy w zakresie od–do | zmiany w USOS (np. sala) dalej docierają do niezmienionych pól; „Przywróć oryginał” usuwa nakładkę | kopiowanie zajęć z USOS do zajęć własnych |
| D27 | Zaciemnienie pliku sekretów w wydaniu (maska XOR losowana przy każdym wydaniu) i kontrola APK w CI | klucz nie jest jawnym tekstem w APK (skanery); kontrola chroni przed powrotem problemu | serwer pośredniczący, szyfrowanie (klucz deszyfrujący i tak w APK) |
| D28 | Rezygnacja z iOS (plan etapów v3); D2 zostaje jako historia | koszt i ograniczenia konta deweloperskiego Apple | `net10.0-ios` w dawnym E9 |
