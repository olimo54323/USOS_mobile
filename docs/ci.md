# CI/CD: GitHub Actions

Workflowy są w katalogu `.github/workflows/`, a stan przebiegów w zakładce **Actions** repozytorium.
Wszystkie działają na `ubuntu-24.04` (przypięta wersja obrazu, decyzja D14 w [architekturze](architecture.md)).

| Workflow | Plik | Kiedy | Co robi |
|---|---|---|---|
| CI | `ci.yml` | push i pull request do `main`, ręcznie | SDK z `global.json`, JDK 17, workload `maui-android`; build Release; wszystkie testy z raportem TRX; debug APK. Artefakty: `wyniki-testow`, `usosmobile-debug-apk` |
| Dokumentacja | `docs.yml` | push do `main` ze zmianą w `docs/`, `src/UsosMobile.Core/` lub w samym workflow, ręcznie | publikacja `UsosMobile.Core` (biblioteka + komentarze XML), strona DocFX, publikacja na GitHub Pages |
| Wydanie | `release.yml` | push tagu `v*` | testy, podpisany APK z kluczem USOS z sekretów, GitHub Release z automatycznymi notatkami |

Testy nie łączą się z siecią ani z zewnętrznymi bazami, więc w CI idą wszystkie. Plik sekretów USOS nie jest
potrzebny do CI: aplikacja buduje się bez niego.

**Debug APK z pull requesta:** w podsumowaniu przebiegu CI pobierz artefakt `usosmobile-debug-apk`,
rozpakuj go i zainstaluj na emulatorze albo telefonie. Jest podpisany kluczem debug runnera, więc przed
instalacją trzeba odinstalować wersję z innym podpisem (z Visual Studio albo z wydania).

## Konfiguracja jednorazowa

### GitHub Pages

**Settings → Pages → Build and deployment → Source: GitHub Actions.** Po pierwszym przebiegu workflowu
Dokumentacja strona jest pod adresem `https://olimo54323.github.io/USOS_mobile/`.

### Sekrety wydania

**Settings → Secrets and variables → Actions → New repository secret.** Bez któregokolwiek workflow Wydanie
kończy się błędem z nazwą brakującego sekretu.

| Sekret | Wartość |
|---|---|
| `USOS_SECRETS_JSON` | cała zawartość `appsettings.secrets.json` (lista uczelni z kluczami USOS, format w README) |
| `ANDROID_KEYSTORE_BASE64` | keystore podpisu zakodowany w base64 (niżej) |
| `ANDROID_KEYSTORE_PASSWORD` | hasło keystore |
| `ANDROID_KEY_ALIAS` | alias klucza, np. `usosmobile` |
| `ANDROID_KEY_PASSWORD` | hasło klucza (przy keystore z `keytool -genkeypair` zwykle to samo co hasło keystore) |

Sekrety są maskowane w logach (`***`) i niedostępne dla pull requestów z forków. Kluczy, haseł ani keystore
nie umieszcza się w repozytorium.

### Keystore podpisu

Android instaluje aktualizację tylko wtedy, gdy jest podpisana **tym samym kluczem** co zainstalowana wersja.
Keystore tworzy się raz i używa przy każdym wydaniu. Zgubiony keystore oznacza, że następnej wersji nie da się
zainstalować jako aktualizacji: trzeba odinstalować starą, a z nią znikają dane lokalne aplikacji.

1. W folderze **poza repozytorium** (reguła `*.keystore` w `.gitignore` i tak blokuje dodanie pliku) uruchom
   `keytool` z dowolnego JDK, np. z JDK instalowanego razem z Visual Studio:

   ```powershell
   & "C:\Program Files\Android\openjdk\jdk-21.0.8\bin\keytool.exe" -genkeypair -v -keystore usosmobile.keystore -alias usosmobile -keyalg RSA -keysize 4096 -validity 10000
   ```

   - Ścieżka do `keytool` zależy od instalacji. Inne możliwe miejsca to `jbr\bin` w katalogu Android Studio
     albo `C:\Program Files\Java\jdk-*\bin`.
   - `&` na początku działa tylko w PowerShellu. W wierszu poleceń (cmd), który zgłasza błąd
     `& was unexpected at this time`, uruchom to samo polecenie bez `&`.
   - Program pyta o hasło (dwa razy) i o dane właściciela. **Dane certyfikatu są publiczne**: każdy może je
     odczytać z APK. Wystarczy pseudonim i kod kraju (np. `CN=olimo54323, C=PL`); resztę pól można pominąć
     kropką lub Enterem.
2. Zrób kopię zapasową pliku `usosmobile.keystore` i haseł poza komputerem.
3. Zakoduj keystore w base64 do schowka (PowerShell, w folderze z keystore) i wklej jako sekret
   `ANDROID_KEYSTORE_BASE64`:

   ```powershell
   [Convert]::ToBase64String([IO.File]::ReadAllBytes("$PWD\usosmobile.keystore")) | Set-Clipboard
   ```

### Klucz USOS w sekrecie

Do testowych wydań wystarczy zawartość wzorca `appsettings.secrets.example.json`: APK się zbuduje, a aplikacja
zgłosi w logu brak kluczy. Po uzyskaniu klucza konsumenta (panel deweloperski USOS uczelni) wpisz go do
lokalnego `appsettings.secrets.json`, a na GitHubie: **Settings → Secrets and variables → Actions →
`USOS_SECRETS_JSON` → Update secret** i wklej nową zawartość pliku.

## Wydanie nowej wersji

1. Na `main` jest commit, który ma trafić do wydania, a CI przechodzi.
2. Utwórz i wypchnij tag w postaci `vX.Y.Z` (inna postać kończy workflow błędem):

   ```powershell
   git tag v0.2.0
   ```

   ```powershell
   git push origin v0.2.0
   ```

3. W Actions przechodzi przebieg „Wydanie” (pierwszy trwa dłużej: instalacja workloadu i build Release).
4. W **Releases** pojawia się wydanie z plikiem `UsosMobile-vX.Y.Z.apk` i notatkami wygenerowanymi z commitów
   i pull requestów.

Numeracja:
- `ApplicationDisplayVersion` (wersja widoczna w telefonie) = numer z tagu, np. `0.2.0`;
- `ApplicationVersion` (versionCode Androida) = numer przebiegu workflowu Wydanie. Rośnie z każdym przebiegiem,
  więc nowsze wydanie zawsze instaluje się jako aktualizacja;
- tagi `v0.x.y` tworzą wydanie oznaczone jako przedpremierowe (Pre-release).

Wydanie tworzy się tylko z konkretnego powodu (nowa funkcja, poprawka). Tag zostaje w historii repozytorium.

## Wymóg stron 16 KB (Google Play)

Od 1 lutego 2027 Google Play przyjmuje aktualizacje aplikacji z targetem Android 15+ tylko wtedy, gdy ich
biblioteki natywne obsługują strony pamięci 16 KB. Wymóg ma dwie części:

- **wyrównanie w pliku APK:** dotyczy tylko bibliotek nieskompresowanych. W naszym APK biblioteki `.so` są
  skompresowane (APK Analyzer: „Compressed = Yes”, pusta kolumna Alignment), więc ta część nas nie dotyczy;
- **wyrównanie segmentów w samej bibliotece (ELF):** dotyczy zawsze. Każdy segment `LOAD` musi mieć
  wyrównanie co najmniej `0x4000`.

Sprawdzenie drugiej części dla biblioteki z APK (APK to archiwum ZIP; `llvm-readelf` jest w Android NDK):

```powershell
tar -xf UsosMobile-v0.1.0.apk lib/arm64-v8a/libe_sqlite3.so
```

```powershell
& "$env:LOCALAPPDATA\Android\Sdk\ndk\27.0.12077973\toolchains\llvm\prebuilt\windows-x86_64\bin\llvm-readelf.exe" -l --wide lib/arm64-v8a/libe_sqlite3.so
```

W wierszach `LOAD` ostatnia kolumna (`Align`) musi mieć wartość `0x4000` lub większą. W wydaniu v0.1.0 spełniało
to wszystkie 112 bibliotek `arm64-v8a`. Sprawdzenie warto powtórzyć po dodaniu lub zmianie pakietu
z biblioteką natywną (np. SQLitePCLRaw).

## Typowe problemy

| Objaw | Przyczyna i rozwiązanie |
|---|---|
| Build przerwany przez ostrzeżenie (np. `NU1903` – podatność pakietu) | `TreatWarningsAsErrors` celowo zatrzymuje build. Podnieś wersję pakietu (dla zależności przechodnich: wpis w `Directory.Packages.props`, pinning przechodni jest włączony) zamiast wyciszać ostrzeżenie. |
| Wydanie: „Brak sekretu …” | Dodaj brakujący sekret (tabela wyżej). |
| Wydanie: „Tag … nie ma postaci vX.Y.Z” | Usuń tag lokalnie i zdalnie, utwórz poprawny. |
| Wydanie: „Oczekiwany jeden podpisany APK” | Zmieniła się nazwa pliku wyjściowego; krok wypisuje zawartość `publish/` – popraw wzorzec w `release.yml`. |
| APK nie instaluje się na telefonie z poprzednią wersją | Inny podpis (debug z CI lub Visual Studio a wydanie). Odinstaluj starą wersję albo instaluj zawsze z tego samego źródła. |
| Strona dokumentacji się nie aktualizuje | Workflow Dokumentacja uruchamia się tylko przy zmianach w `docs/`, `src/UsosMobile.Core/` lub w samym workflow; można go uruchomić ręcznie (Actions → Dokumentacja → Run workflow). |
