# USOS_mobile

[![CI](https://github.com/olimo54323/USOS_mobile/actions/workflows/ci.yml/badge.svg)](https://github.com/olimo54323/USOS_mobile/actions/workflows/ci.yml)
[![Dokumentacja](https://github.com/olimo54323/USOS_mobile/actions/workflows/docs.yml/badge.svg)](https://olimo54323.github.io/USOS_mobile/)

Nieoficjalna aplikacja mobilna dla studentów Politechniki Śląskiej, korzystająca z USOS API:
plan zajęć, oceny i wyszukiwarka sal. Aplikacja na Androida, napisana w .NET 10 MAUI.
Nie jest produktem uczelni ani twórców USOS.

> Stan: szkielet aplikacji (etapy E1–E2). Są zakładki, ustawienia (motyw, kolory, język PL/EN),
> konfiguracja USOS API, lokalna baza z migracjami oraz CI, dokumentacja i wydania APK w GitHub Actions.
> Logowanie i dane z USOS jeszcze nie działają.

## Wymagania

- .NET SDK 10.0.401 lub nowszy z linii 10.0.4xx (wersja przypięta w `global.json`).
- Visual Studio z obciążeniem „.NET Multi-platform App UI development” (workload `maui-android`).
- Android SDK i emulator (np. z Android Studio) albo telefon z trybem debugowania.
  Minimalna wersja systemu: Android 8.0 (API 26).

## Konfiguracja USOS API

Aplikacja potrzebuje klucza konsumenta USOS API, który nie jest przechowywany w repozytorium.

1. Skopiuj `src/UsosMobile.App/appsettings.secrets.example.json` jako
   `src/UsosMobile.App/appsettings.secrets.json` (plik jest w `.gitignore`).
2. Wpisz `ConsumerKey` i `ConsumerSecret` z panelu deweloperskiego USOS uczelni
   (dla PolSl: `https://usosapi.polsl.pl/developers/`). `BaseUrl` musi używać https
   i kończyć się znakiem `/`.
3. Zbuduj aplikację ponownie: plik jest wbudowywany w aplikację przy budowaniu.

Lista `Universities` to uczelnie do wyboru przy logowaniu. Każda uczelnia wymaga osobnego klucza,
zarejestrowanego w jej panelu deweloperskim. `Id` musi być unikalne, a `DefaultUniversity` wskazuje
uczelnię zaznaczoną na starcie (bez tego wpisu: pierwsza z listy). Błąd w którejkolwiek uczelni
unieważnia całą konfigurację, a log wskazuje pole, np. `Usos:Universities[1]:ConsumerKey`.

Bez tego pliku aplikacja buduje się i uruchamia, ale nie połączy się z USOS. W trybie Debug
w oknie Output pojawi się ostrzeżenie „Brak poprawnej konfiguracji USOS” z listą błędów.

Klucz wbudowany w APK da się z niego wyodrębnić. To świadoma decyzja (aplikacja bez własnego
serwera, do użytku prywatnego), więc nie używaj klucza współdzielonego z innymi projektami.

## Budowanie, testy i uruchomienie

```powershell
dotnet build USOS_mobile.slnx
```

```powershell
dotnet test --solution USOS_mobile.slnx
```

Testy używają xUnit v3 w trybie Microsoft.Testing.Platform (ustawionym w `global.json`), stąd
składnia `--solution`. Nie potrzebują emulatora ani połączenia z siecią.

Uruchomienie: w Visual Studio wybierz projekt `UsosMobile.App` i emulator Androida, potem F5.
Z wiersza poleceń, przy uruchomionym emulatorze:

```powershell
dotnet build src/UsosMobile.App/UsosMobile.App.csproj -t:Run -f net10.0-android
```

## Wydania

Podpisane pliki APK do instalacji są w [Releases](https://github.com/olimo54323/USOS_mobile/releases).
Tworzy je workflow Wydanie po wypchnięciu tagu `vX.Y.Z`; konfiguracja (sekrety, keystore) i procedura
wydania są w [docs/ci.md](docs/ci.md).

## Dokumentacja

Strona dokumentacji: <https://olimo54323.github.io/USOS_mobile/> (budowana z katalogu `docs/`).

- [Architektura](docs/architecture.md): warstwy i projekty, moduły, przepływ danych, logowanie,
  dane lokalne, rejestr decyzji.
- [Przewodnik dewelopera](docs/developer.md): struktura solucji, moduły, motywy, lokalizacja,
  ustawienia, konfiguracja, baza i migracje, testy.
- [CI/CD](docs/ci.md): workflowy GitHub Actions, sekrety, keystore, wydanie nowej wersji.

## Licencja

MIT, szczegóły w pliku [LICENSE](LICENSE).
