# Przewodnik użytkownika

Stan na wersję 0.3.0: logowanie do USOS, plan zajęć (z ukrywaniem, zajęciami własnymi, zmianami i Kalendarzem
Google), dane konta i ustawienia. Oceny i wyszukiwarka sal pojawią się w kolejnych wersjach.

## 1. Instalacja

1. Na stronie [wydań (Releases)](https://github.com/olimo54323/USOS_mobile/releases) pobierz plik APK
   z najnowszej wersji.
2. Otwórz pobrany plik na telefonie. Android zapyta o zgodę na instalację aplikacji z tego źródła
   (np. z przeglądarki lub menedżera plików). Zezwól i zainstaluj.

Wymagany jest Android 8.0 lub nowszy.

**Aktualizacja:** pobierz APK nowej wersji i zainstaluj go na obecną, bez odinstalowania. Ustawienia
i logowanie zostają. Wyjątek: po aktualizacji z 0.2.0 do 0.3.0 trzeba zalogować się ponownie (nowy klucz
aplikacji w USOS).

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

## 3. Plan zajęć

Zakładka **Plan** pokazuje Twoje zajęcia z USOS razem z zajęciami dodanymi przez Ciebie.

**Widok:**
- **Tydzień / Dzień** – przełącznik u góry. W widoku tygodnia dotknij nagłówka dnia, żeby przejść do tego dnia.
  Sobota i niedziela pojawiają się tylko wtedy, gdy są w nich zajęcia.
- Strzałki i przesunięcie palcem w bok zmieniają tydzień (dzień), **Dziś** wraca do bieżącego.
- Kolor bloku zależy od typu zajęć. Pozioma linia pokazuje bieżącą godzinę.
- Dotknij zajęć, żeby zobaczyć **szczegóły** (od dołu ekranu): przedmiot, typ, grupa, data i godziny, sala
  i budynek, notatka oraz przyciski (otwarcie strony zajęć w USOSweb, „Ukryj…”, „Modyfikuj” albo „Edytuj”).
- Przeciągnięcie w dół odświeża plan z USOS.

**Bez internetu** widać ostatnio pobrany plan z komunikatem, z kiedy są dane. Plan odświeża się sam, gdy
jest starszy niż kilka godzin.

**Parzystość tygodni.** Nagłówek pokazuje numer tygodnia semestru i to, czy tydzień jest parzysty, czy
nieparzysty. Tydzień 1 to tydzień, w którym zaczyna się semestr (1 października albo 1 marca). Parzystość
ustala USOS na podstawie zajęć odbywających się co dwa tygodnie. Gdy USOS jej nie rozstrzyga (brak takich
zajęć), w menu **⋮ → Szczegóły** możesz wybrać, od którego tygodnia zaczyna się semestr – osobno dla każdego
semestru.

**Ukrywanie zajęć** (np. wykład, na który nie chodzisz):
1. W szczegółach zajęć naciśnij **Ukryj…**.
2. Wybierz **kiedy** (tylko te zajęcia, od dnia albo od dnia do dnia), **co** (ta grupa, wszystkie zajęcia
   tego typu z przedmiotu albo cały przedmiot) i **tygodnie** (wszystkie, tylko nieparzyste, tylko parzyste).
   Okienko pokazuje, ile zajęć zniknie w pokazanym tygodniu.
3. Po ukryciu przez chwilę widać pasek **Cofnij**.

Ukryte zajęcia wrócą przez **⋮ → Pokaż ukryte** (są wtedy półprzezroczyste, a w ich szczegółach jest „Przywróć”)
albo przez **⋮ → Ukryte zajęcia** (lista reguł z przywracaniem). Spotkania i egzaminy ukrywa się tylko
pojedynczo.

**Zajęcia własne** (np. konsultacje, kolokwium, spotkanie projektu): ikona **+** na pasku planu.
- Przedmiot z listy Twoich kursów albo własny tytuł, typ, data i godziny.
- **Miejsce:** sala (z podpowiedziami z katalogu sal USOS), zdalnie (link do spotkania) albo inne.
- **Powtarzanie:** jednorazowo, co tydzień, w tygodnie nieparzyste albo parzyste – do wybranego dnia.
- Notatka.

Zajęcia własne mają na bloku znacznik. W szczegółach możesz je **Edytować** i **Usunąć** – dla tego terminu
albo dla wszystkich.

**„Modyfikuj” zajęcia z USOS** (np. laboratorium przeniesione do innej sali):
- Zmień salę, godziny, dzień albo notatkę.
- **Zastosuj dla tego** zmienia jeden termin (także przenosi go na inny dzień), **Zastosuj dla wszystkich** –
  wszystkie terminy tej grupy.
- Dla wszystkich terminów możesz też zmienić **tygodnie**: „Jak w USOS” zmienia tylko istniejące terminy,
  a „Co tydzień”, „W tygodnie nieparzyste” i „W tygodnie parzyste” dodają brakujące terminy w zakresie
  **od dnia – do dnia** (np. zajęcia, które w USOS są co dwa tygodnie, a odbywają się co tydzień).
- Zmienione zajęcia mają na bloku znacznik. **Przywróć oryginał** w szczegółach usuwa zmianę.
- Lista wszystkich zmian: **⋮ → Zmodyfikowane zajęcia** (z przyciskiem „Przywróć oryginał”).

Ukrycia, zajęcia własne i zmiany są zapisane tylko na telefonie i przypisane do Twojego konta: zostają po
wylogowaniu i wracają po ponownym zalogowaniu. Plan pobrany z USOS jest usuwany przy wylogowaniu.

**Kalendarz Google** (**⋮ → Kalendarz Google…**) – dwie drogi:
- **Subskrypcja z USOS:** **Kopiuj link**, potem w Kalendarzu Google w przeglądarce „Inne kalendarze” → „+” →
  „Z adresu URL”. Kalendarz odświeża się sam, ale to plan taki jak w USOS: tylko najbliższe tygodnie, bez
  ukrytych zajęć, zajęć własnych i zmian. **Link jest prywatny** – kto go ma, widzi Twój plan.
- **Plik `.ics`:** plan bieżącego semestru tak, jak widzisz go w aplikacji. Wybierz zakres (**od dziś do końca
  semestru** albo **cały semestr**) i **Eksportuj do pliku**, a potem:
  1. na calendar.google.com utwórz osobny kalendarz („Inne kalendarze” → „+” → „Utwórz nowy kalendarz”,
     np. „Plan zajęć”);
  2. zapisz plik (np. na Dysku Google) albo wyślij go sobie;
  3. Ustawienia → „Importuj i eksportuj” → wybierz plik i kalendarz „Plan zajęć”.

  Import dodaje wydarzenia i nie poprawia wcześniejszego importu. Żeby wgrać nowszy plan, usuń kalendarz
  „Plan zajęć” (znikną wszystkie jego wydarzenia naraz) i zaimportuj plik ponownie. Nie importuj do
  kalendarza głównego. Gdy plan zmieni się od ostatniego eksportu, ekran przypomni o ponownym eksporcie.

## 4. Zakładka „Więcej”

- **Konto:** imię i nazwisko, a pod spodem numer albumu i uczelnia. Bez połączenia z internetem widać
  samą nazwę uczelni; dane wrócą przy następnym wejściu w zakładkę z siecią.
- **Ustawienia:** motyw (jasny, ciemny, systemowy), zestaw kolorów i język (polski, angielski,
  systemowy). Zmiany działają od razu.
- **Zaloguj się / Wyloguj.**

## 5. Wylogowanie i cofnięcie dostępu

**Wyloguj** (z potwierdzeniem) usuwa token dostępu z telefonu. Aplikacja wraca do stanu
„Niezalogowany”.

Wylogowanie nie odbiera aplikacji dostępu po stronie USOS. Żeby całkowicie cofnąć dostęp do konta,
zrób to na stronie aplikacji w USOS API swojej uczelni (dla Politechniki Śląskiej:
<https://usosapi.polsl.pl/apps/>).

Gdy dostęp zostanie cofnięty albo wygaśnie, aplikacja przy najbliższym zapytaniu do USOS wróci do stanu
„Niezalogowany” i trzeba zalogować się ponownie.

## 6. Bezpieczeństwo i prywatność

- Aplikacja przechowuje tylko token dostępu do USOS: w szyfrowanym magazynie telefonu (klucz w Android
  Keystore). Token nie trafia do kopii zapasowej telefonu.
- Ustawienia (motyw, kolory, język, wybrana uczelnia), pobrany plan, reguły ukrycia, zajęcia własne i zmiany
  są zapisane lokalnie na telefonie. Plan z USOS jest usuwany przy wylogowaniu.
- Aplikacja łączy się wyłącznie z serwerem USOS API uczelni, przez HTTPS. Nie wysyła danych nikomu
  innemu: nie ma analityki ani reklam. Plan trafia do Kalendarza Google tylko wtedy, gdy sam go tam dodasz
  (link subskrypcji albo plik `.ics`).
- Uprawnienia, o które aplikacja prosi przy logowaniu: dane o studiach, oceny, dostęp bez wygasania
  po 2 godzinach (żeby nie logować się codziennie), adres e-mail i zdjęcie.

## 7. Zastrzeżenia

- USOS mobile to studencki projekt hobbystyczny. Nie jest oficjalną aplikacją Politechniki Śląskiej
  ani twórców systemu USOS i nie jest przez nich wspierany.
- Aplikacja jest udostępniana „tak jak jest”, na licencji MIT, bez żadnych gwarancji. W zakresie
  dopuszczalnym przez prawo autor nie odpowiada za szkody wynikłe z jej używania, w tym za utratę
  lub ujawnienie danych. Korzystasz z niej na własną odpowiedzialność.
