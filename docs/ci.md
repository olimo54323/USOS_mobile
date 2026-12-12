# CI/CD: GitHub Actions

Workflowy są w katalogu `.github/workflows/`, a stan przebiegów w zakładce **Actions** repozytorium.
Wszystkie działają na `ubuntu-24.04` (przypięta wersja obrazu, decyzja D14 w [architekturze](architecture.md)).

| Workflow | Plik | Kiedy | Co robi |
|---|---|---|---|
| CI | `ci.yml` | push i pull request do `main`, ręcznie | SDK z `global.json`, JDK 17, workload `maui-android`; build Release; wszystkie testy z raportem TRX; debug APK. Artefakty: `wyniki-testow`, `usosmobile-debug-apk` |
| Dokumentacja | `docs.yml` | push do `main` ze zmianą w `docs/`, `src/UsosMobile.Core/` lub w samym workflow, ręcznie | publikacja `UsosMobile.Core` (biblioteka + komentarze XML), strona DocFX, publikacja na GitHub Pages |
| Wydanie | `release.yml` | push tagu `v*` | testy, zaciemniony plik sekretów USOS, podpisany APK, kontrola braku klucza w APK, GitHub Release z automatycznymi notatkami |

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

**Wymiana klucza** (np. po wycieku): nowy klucz w panelu deweloperskim USOS → podmiana `USOS_SECRETS_JSON`
i lokalnego pliku → nowe wydanie → sprawdzenie APK (niżej) → unieważnienie starego klucza w panelu USOS.
Token użytkownika jest związany z kluczem, więc po aktualizacji trzeba zalogować się ponownie – napisz o tym
w notatkach wydania.

### Zaciemnienie klucza w APK

Klucz wbudowany w APK da się wyodrębnić (rozdział 1 [architektury](architecture.md)), ale nie powinien być
widoczny dla zwykłego wyszukiwania tekstu. Dlatego workflow Wydanie:
1. tworzy `appsettings.secrets.json` z sekretu i sprawdza składnię (`jq`);
2. **Zaciemnienie sekretów USOS:** `python3` zapisuje `appsettings.secrets.bin` (bajt wersji 1, losowa maska
   32 bajty, JSON XOR maska powtarzana cyklicznie) i usuwa `.json`, więc do APK trafia tylko `.bin`. Maska jest
   inna przy każdym wydaniu. Format odczytuje `UsosSecretsObfuscation` (Api); zgodność pilnuje test ze stałym
   wektorem;
3. **Kontrola APK:** po publikacji rozpakowuje APK i szuka każdego `ConsumerKey` i `ConsumerSecret` z sekretu
   (`grep -rFqa`, bez wypisywania wartości). Znaleziona wartość albo brak wartości do sprawdzenia kończy
   workflow błędem przed utworzeniem wydania;
4. na końcu (także po błędzie) usuwa z dysku `.json`, `.bin`, keystore i katalog kontroli.

To ochrona przed skanerami, a nie przed celowym atakiem: maska leży w APK obok danych.

**Ręczne sprawdzenie APK** (po wydaniu albo zmianie sposobu budowania). W nowym, **pustym** katalogu – stare
pliki z wcześniejszego rozpakowania dałyby fałszywy wynik:

```powershell
tar -xf UsosMobile-vX.Y.Z.apk -C (New-Item -ItemType Directory apk_check).FullName
```

```powershell
Get-ChildItem apk_check -Recurse -File | Select-String -SimpleMatch -Pattern "appsettings.secrets.json","appsettings.secrets.bin" | Select-Object Path, Pattern -Unique
```

Powinien być tylko `appsettings.secrets.bin`. Potem dla klucza i dla sekretu (wartość wpisywana, nie w historii
poleceń):

```powershell
$k = Read-Host "Wartość do wyszukania"
```

```powershell
Get-ChildItem apk_check -Recurse -File | Select-String -SimpleMatch -Pattern $k -List | Select-Object Path
```

```powershell
Remove-Variable k
```

Wynik ma być pusty. Ograniczenie (także kontroli w CI): szukanie działa na bajtach plików, więc tekst wewnątrz
skompresowanego bloku byłby niewidoczny. Windows Defender może oznaczyć nowy APK heurystyką `!ml` (np.
`Trojan:Script/Wacatac.B!ml`, tak było z APK pierwszego wydania v0.3.0; przyczyna niepotwierdzona) – to heurystyka,
nie sygnatura, więc najpewniej fałszywy alarm. Zgodność pliku sprawdź skrótem
SHA-256 z wydania; APK nie wysyłaj do VirusTotal (zawiera klucz).

## Wydanie nowej wersji

1. Na `main` jest commit, który ma trafić do wydania, a CI przechodzi. Jeśli wydanie ma nowy klucz USOS,
   sekret `USOS_SECRETS_JSON` jest już podmieniony (workflow czyta go w chwili wypchnięcia tagu).
2. Pobierz stan zdalny i odczytaj SHA commitu do wydania:

   ```powershell
   git fetch origin
   ```

   ```powershell
   git log --oneline -5 origin/main
   ```

3. Utwórz tag **na podanym SHA**, nie na bieżącym `HEAD` (tag bez argumentu wskazuje to, co jest akurat
   w katalogu – stąd wydanie v0.3.0 zbudowane najpierw ze starego commitu, starym workflow i z kluczem
   jawnym tekstem). Postać `vX.Y.Z`, inna kończy workflow błędem:

   ```powershell
   git tag vX.Y.Z <SHA>
   ```

4. Sprawdź, że tag ma aktualny workflow (muszą się pojawić oba kroki):

   ```powershell
   git show vX.Y.Z:.github/workflows/release.yml | Select-String "Zaciemnienie|Kontrola APK"
   ```

5. Wypchnij tag:

   ```powershell
   git push origin vX.Y.Z
   ```

6. W Actions przechodzi przebieg „Wydanie” (kilkanaście minut: workload, testy, build Release); kroki
   „Zaciemnienie sekretów USOS” i „Kontrola APK” są zielone. Wydanie pojawia się w **Releases** dopiero po
   ostatnim kroku, z plikiem `UsosMobile-vX.Y.Z.apk` i notatkami wygenerowanymi z commitów i pull requestów.
   Opis dla użytkowników można dopisać na górze, edytując wydanie.
7. Sprawdź APK ręcznie (rozdział „Zaciemnienie klucza w APK”) i zainstaluj go jako aktualizację na telefonie.

**Poprawienie wydania z błędnego tagu:** usuń wydanie w **Releases**, potem tag lokalnie (`git tag -d vX.Y.Z`)
i zdalnie (`git push origin --delete vX.Y.Z`), i powtórz od kroku 3. Jeśli APK z kluczem jawnym tekstem był
publiczny, klucz uznaj za ujawniony (wymiana klucza wyżej). Licznik pobrań pliku (`download_count` w API
`releases/tags/vX.Y.Z`) sprawdź **przed** usunięciem wydania – potem znika.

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
| Wydanie bez kroków „Zaciemnienie” i „Kontrola APK” albo APK z `appsettings.secrets.json` | Tag wskazuje stary commit. Postępuj jak w „Poprawienie wydania z błędnego tagu”. |
| Wydanie: „Wartość nr N … jest w APK jawnym tekstem” | Plik sekretów trafił do APK niezaciemniony (np. inny `LogicalName`, `.json` nie usunięty). Wydanie nie powstało; popraw workflow lub `.csproj` i wydaj ponownie. |
| Wydanie: „Oczekiwany jeden podpisany APK” | Zmieniła się nazwa pliku wyjściowego; krok wypisuje zawartość `publish/` – popraw wzorzec w `release.yml`. |
| APK nie instaluje się na telefonie z poprzednią wersją | Inny podpis (debug z CI lub Visual Studio a wydanie). Odinstaluj starą wersję albo instaluj zawsze z tego samego źródła. |
| Strona dokumentacji się nie aktualizuje | Workflow Dokumentacja uruchamia się tylko przy zmianach w `docs/`, `src/UsosMobile.Core/` lub w samym workflow; można go uruchomić ręcznie (Actions → Dokumentacja → Run workflow). |
