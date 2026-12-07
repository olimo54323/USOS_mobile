# Przewodnik użytkownika

Stan na wersję 0.2.0: logowanie do USOS, dane konta i ustawienia. Plan zajęć, oceny i wyszukiwarka sal
pojawią się w kolejnych wersjach.

## 1. Instalacja

1. Na stronie [wydań (Releases)](https://github.com/olimo54323/USOS_mobile/releases) pobierz plik APK
   z najnowszej wersji.
2. Otwórz pobrany plik na telefonie. Android zapyta o zgodę na instalację aplikacji z tego źródła
   (np. z przeglądarki lub menedżera plików). Zezwól i zainstaluj.

Wymagany jest Android 8.0 lub nowszy.

**Aktualizacja:** pobierz APK nowej wersji i zainstaluj go na obecną, bez odinstalowania. Ustawienia
i logowanie zostają.

## 2. Logowanie

Bez logowania dostępna jest tylko zakładka **Więcej** (ustawienia). Zakładki **Plan**, **Oceny** i **Sale**
są wyszarzone.

1. Na ekranie **Logowanie** wybierz uczelnię z listy (domyślnie Politechnika Śląska w Gliwicach).
2. Naciśnij **Zaloguj**. Otworzy się strona USOS w karcie przeglądarki.
3. Zaloguj się na stronie USOS (tym samym loginem i hasłem co w USOSweb) i zgódź się na dostęp aplikacji.
4. Przeglądarka sama wróci do aplikacji. Zakładki staną się aktywne.

Login i hasło wpisujesz tylko na stronie USOS. Aplikacja ich nie widzi.

Jeśli zamkniesz kartę przeglądarki bez zgody, logowanie zostanie przerwane bez komunikatu i możesz
spróbować ponownie.

**Logowanie kodem PIN** – gdy powrót z przeglądarki nie działa:
1. Naciśnij **Zaloguj kodem PIN**. Otworzy się strona USOS.
2. Zaloguj się i zgódź na dostęp. Strona pokaże PIN.
3. Wróć do aplikacji, przepisz PIN i naciśnij **Potwierdź**.

Komunikat „Ta wersja aplikacji nie ma klucza USOS” oznacza wersję zbudowaną bez klucza dostępu do USOS
(np. własny build bez pliku konfiguracji). Zainstaluj wersję z wydań.

## 3. Zakładka „Więcej”

- **Konto:** imię i nazwisko, a pod spodem numer albumu i uczelnia. Bez połączenia z internetem widać
  samą nazwę uczelni; dane wrócą przy następnym wejściu w zakładkę z siecią.
- **Ustawienia:** motyw (jasny, ciemny, systemowy), zestaw kolorów i język (polski, angielski,
  systemowy). Zmiany działają od razu.
- **Zaloguj się / Wyloguj.**

## 4. Wylogowanie i cofnięcie dostępu

**Wyloguj** (z potwierdzeniem) usuwa token dostępu z telefonu. Aplikacja wraca do stanu
„Niezalogowany”.

Wylogowanie nie odbiera aplikacji dostępu po stronie USOS. Żeby całkowicie cofnąć dostęp do konta,
zrób to na stronie aplikacji w USOS API swojej uczelni (dla Politechniki Śląskiej:
<https://usosapi.polsl.pl/apps/>).

Gdy dostęp zostanie cofnięty albo wygaśnie, aplikacja przy najbliższym zapytaniu do USOS wróci do stanu
„Niezalogowany” i trzeba zalogować się ponownie.

## 5. Bezpieczeństwo i prywatność

- Aplikacja przechowuje tylko token dostępu do USOS: w szyfrowanym magazynie telefonu (klucz w Android
  Keystore). Token nie trafia do kopii zapasowej telefonu.
- Ustawienia (motyw, kolory, język, wybrana uczelnia) są zapisane lokalnie na telefonie.
- Aplikacja łączy się wyłącznie z serwerem USOS API uczelni, przez HTTPS. Nie wysyła danych nikomu
  innemu: nie ma analityki ani reklam.
- Uprawnienia, o które aplikacja prosi przy logowaniu: dane o studiach, oceny, dostęp bez wygasania
  po 2 godzinach (żeby nie logować się codziennie), adres e-mail i zdjęcie.

## 6. Zastrzeżenia

- USOS mobile to studencki projekt hobbystyczny. Nie jest oficjalną aplikacją Politechniki Śląskiej
  ani twórców systemu USOS i nie jest przez nich wspierany.
- Aplikacja jest udostępniana „tak jak jest”, na licencji MIT, bez żadnych gwarancji. W zakresie
  dopuszczalnym przez prawo autor nie odpowiada za szkody wynikłe z jej używania, w tym za utratę
  lub ujawnienie danych. Korzystasz z niej na własną odpowiedzialność.
