# USOS_mobile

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
