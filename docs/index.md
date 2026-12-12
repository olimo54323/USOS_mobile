# USOS mobile

Nieoficjalna aplikacja mobilna dla studentów Politechniki Śląskiej, korzystająca z USOS API.
Aplikacja na Androida, napisana w C# i .NET 10 MAUI. Nie jest produktem
uczelni ani twórców USOS.

## Funkcje (docelowo)

- **Plan zajęć** (zrobiony, v0.3.0) z USOS z pracą offline, tygodniem parzystym i nieparzystym, własnymi zajęciami,
  regułami ukrywania zajęć, zmianami terminów i Kalendarzem Google (subskrypcja z USOS i plik `.ics`).
- **Oceny** z przedmiotami i sylabusami oraz średnia ważona ECTS (semestr i rok akademicki).
- **Wyszukiwarka sal:** wolne sale w wybranym przedziale czasu i wspólne wolne okno kilku sal (np. na egzamin).
- **Prowadzący i uczestnicy grup.**

## Stan prac

Działa logowanie do USOS (przez przeglądarkę albo kodem PIN, z wyborem uczelni), dane konta
w zakładce „Więcej” (imię i nazwisko, numer albumu, uczelnia), wylogowanie oraz ustawienia (motyw jasny,
ciemny lub systemowy, trzy zestawy kolorów, język polski lub angielski z przełączaniem w locie). Do tego
lokalna baza z migracjami, CI, ta strona i podpisane wydania APK w GitHub Actions.

**Plan zajęć (v0.3.0):** tydzień i dzień z USOS, praca bez sieci, parzystość tygodni z USOS, ukrywanie zajęć
regułami, zajęcia własne, „Modyfikuj” zajęć z USOS (także dodawanie brakujących terminów) oraz Kalendarz
Google: subskrypcja z USOS i plik `.ics` z planem z aplikacji. Oceny
i wyszukiwarka sal są w przygotowaniu.

## Dokumentacja

| Strona | Dla kogo | Zawartość |
|---|---|---|
| [Przewodnik użytkownika](user-guide.md) | użytkownika | instalacja, logowanie, plan zajęć (ukrywanie, zajęcia własne, „Modyfikuj”, Kalendarz Google), zakładka „Więcej”, wylogowanie i cofnięcie dostępu, bezpieczeństwo i prywatność |
| [Architektura](architecture.md) | dewelopera | warstwy i projekty, moduły, przepływ danych, logowanie, dane lokalne, algorytmy, decyzje |
| [Przewodnik dewelopera](developer.md) | dewelopera | struktura solucji, moduły, motywy, lokalizacja, ustawienia, konfiguracja USOS, migracje, testy, plan zajęć; przepisy „jak dodać” (w tym repozytorium „najpierw cache”) |
| [CI/CD](ci.md) | dewelopera | workflowy GitHub Actions, sekrety i keystore, zaciemnienie i kontrola klucza w APK, wydanie nowej wersji, wymóg stron 16 KB |
| [Referencja API](reference/index.md) | dewelopera | typy i metody `UsosMobile.Core` wygenerowane z komentarzy XML |

## Kod i wydania

- Kod źródłowy, wymagania i instrukcja budowania: [repozytorium na GitHubie](https://github.com/olimo54323/USOS_mobile).
- Pliki APK do instalacji: [wydania (Releases)](https://github.com/olimo54323/USOS_mobile/releases).

## Zastrzeżenia

- USOS mobile to studencki projekt hobbystyczny. Nie jest oficjalną aplikacją Politechniki Śląskiej
  ani twórców systemu USOS i nie jest przez nich wspierany.
- Aplikacja jest udostępniana „tak jak jest”, na licencji MIT, bez żadnych gwarancji. W zakresie
  dopuszczalnym przez prawo autor nie odpowiada za szkody wynikłe z jej używania, w tym za utratę
  lub ujawnienie danych. Korzystasz z niej na własną odpowiedzialność.
- Login i hasło wpisujesz tylko na stronie USOS; aplikacja przechowuje token dostępu
  w szyfrowanym magazynie telefonu i łączy się wyłącznie z USOS API uczelni. Szczegóły i cofnięcie
  dostępu: [przewodnik użytkownika](user-guide.md).

Licencja MIT.
