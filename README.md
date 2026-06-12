# 🎵 Spotify Ad Blocker

Lekka, niewidoczna aplikacja, która automatycznie wycisza i pomija reklamy w Spotify na Windows. Działa w tle (System Tray) i dba o to, by nic nie przerywało Ci słuchania muzyki.

---

## 🚀 Jak zacząć?

1.  Upewnij się, że masz zainstalowane **Spotify**.
    *   **ZALECANE:** Wersja klasyczna pobrana ze strony [spotify.com](https://www.spotify.com/download/windows/) (działa najlepiej).
    *   *Opcjonalnie:* Wersja z Microsoft Store (może czasem "migać" oknem przy restarcie).
2.  Uruchom `SpotifyAdBlocker.exe`.
3.  Pojawi się ikona w zasobniku systemowym (obok zegara). To wszystko! Program działa.

---

## ✨ Kluczowe Funkcje

*   **🚫 Automatyczne blokowanie:** Wykrywa reklamy i natychmiast restartuje Spotify lub pomija je, zanim zdążą Cię zirytować.
*   **👻 Cichy start:** Po restarcie Spotify uruchamia się zminimalizowane, nie przerywając Twojej pracy, gry czy pisania.
*   **🎯 Inteligentne sterowanie:** Nie wpływa na YouTube, Netflixa czy inne odtwarzacze w tle.
*   **⏭️ Smart Resume:** Po usunięciu reklamy program automatycznie przechodzi do *następnej* piosenki (zamiast powtarzać uciętą).
*   **⌨️ Skróty klawiszowe:**
    *   `Ctrl + Alt + PageDown` - Dodaj obecny utwór do Czarnej Listy (Reklama).
    *   `Ctrl + Alt + PageUp` - Dodaj obecny utwór do Wyjątków (To nie reklama).
    *   `Ctrl + Alt + End` - Zamknij program.

---

## ⚙️ Konfiguracja

Program tworzy plik `config.json` w tym samym folderze. Możesz go edytować notatnikiem (kliknij prawym na ikonę w trayu -> Konfiguracja -> Edytuj).

Ważne opcje:
*   **PathToSpotify**: Jeśli program nie może znaleźć Spotify, wklej tu pełną ścieżkę do `Spotify.exe`.
*   **Visual_... / Audio_...**: Możesz włączyć/wyłączyć dymki powiadomień i dźwięki dla każdego typu zdarzenia.
*   **FocusGuard**: Ustawienia chroniące przed "kradzieżą" aktywnego okna przez Spotify (dla wersji Store).

---

## ❓ Rozwiązywanie problemów

**Q: Po restarcie okno Spotify wyskakuje mi na środek ekranu.**
A: Prawdopodobnie używasz wersji z **Microsoft Store**. Zainstaluj klasyczną wersję Spotify ze strony producenta – nasz program potrafi uruchamiać ją całkowicie w tle ("Invisible Mode"), co jest niemożliwe dla aplikacji ze sklepu.

**Q: Program nie blokuje reklam / blokuje normalne piosenki.**
A: Program uczy się na podstawie tytułów.
*   Jeśli przepuścił reklamę: wciśnij `Ctrl + Alt + PageDown` (lub użyj menu w trayu), by dodać ją do **Blacklist**.
*   Jeśli zablokował piosenkę: wciśnij `Ctrl + Alt + PageUp`, by dodać ją do **Whitelist**.

**Q: Ikona zniknęła z traya.**
A: Program nadal działa. Czasem Windows chowa ikony do "strzałki" w górę. Możesz przeciągnąć ikonę z powrotem na pasek.