# USOS mobile

Nieoficjalna aplikacja mobilna dla studentów Politechniki Śląskiej, korzystająca z USOS API.
Aplikacja na Androida (iOS opcjonalnie później), napisana w C# i .NET 10 MAUI. Nie jest produktem
uczelni ani twórców USOS.

## Funkcje (docelowo)

- **Plan zajęć** z USOS z pracą offline, tygodniem parzystym i nieparzystym, własnymi zajęciami,
  regułami ukrywania zajęć i eksportem do kalendarza w telefonie.
- **Oceny** z przedmiotami i sylabusami oraz średnia ważona ECTS (semestr i rok akademicki).
- **Wyszukiwarka sal:** wolne sale w wybranym przedziale czasu i wspólne wolne okno kilku sal (np. na egzamin).
- **Prowadzący i uczestnicy grup.**

## Stan prac

Gotowy jest szkielet aplikacji: zakładki, ustawienia (motyw jasny, ciemny lub systemowy, trzy zestawy
kolorów, język polski lub angielski z przełączaniem w locie), konfiguracja dostępu do USOS API, lokalna
baza z migracjami, a także CI, ta strona i podpisane wydania APK w GitHub Actions. Logowanie do USOS
i dane z USOS są w przygotowaniu.

## Dokumentacja

| Strona | Dla kogo | Zawartość |
|---|---|---|
| [Architektura](architecture.md) | dewelopera | warstwy i projekty, moduły, przepływ danych, logowanie, dane lokalne, algorytmy, decyzje |
| [Przewodnik dewelopera](developer.md) | dewelopera | struktura solucji, moduły, motywy, lokalizacja, ustawienia, konfiguracja USOS, migracje, testy; przepisy „jak dodać” |
| [CI/CD](ci.md) | dewelopera | workflowy GitHub Actions, sekrety i keystore, wydanie nowej wersji, wymóg stron 16 KB |
| [Referencja API](reference/) | dewelopera | typy i metody `UsosMobile.Core` wygenerowane z komentarzy XML |

## Kod i wydania

- Kod źródłowy, wymagania i instrukcja budowania: [repozytorium na GitHubie](https://github.com/olimo54323/USOS_mobile).
- Pliki APK do instalacji: [wydania (Releases)](https://github.com/olimo54323/USOS_mobile/releases).

Licencja MIT.
