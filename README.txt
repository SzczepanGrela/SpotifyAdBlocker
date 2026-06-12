===========================================================================
 SPOTIFY AD BLOCKER - INSTRUKCJA UŻYTKOWNIKA
===========================================================================

Dziękujemy za używanie Spotify Ad Blockera! Ten mały program dba o to, 
aby Twoja muzyka grała bez przerw na reklamy. Działa w tle, jest lekki 
i nie wymaga instalacji.

--- 1. JAK ZACZĄĆ? ---

1. Upewnij się, że masz zainstalowane Spotify.
   ZALECANE: Klasyczna wersja ze strony spotify.com (działa najlepiej).
   ODRADZANE: Wersja z "Microsoft Store" (może powodować mruganie okien).

2. Uruchom plik "SpotifyAdBlocker.exe".
   Program pojawi się jako mała ikona obok zegara systemowego (tzw. Tray).
   To wszystko! Program już czuwa.

--- 2. JAK TO DZIAŁA? ---

Program monitoruje tytuł okna Spotify. 
- Gdy wykryje znany utwór -> nic nie robi.
- Gdy wykryje reklamę (czarna lista) -> natychmiast restartuje Spotify w tle.
- Gdy wykryje coś podejrzanego (brak nazwy wykonawcy) -> próbuje pominąć (Next). 
  Jeśli pominięcie nie zadziała -> restartuje Spotify.

Po restarcie program automatycznie wznawia odtwarzanie od następnego utworu.

--- 3. SKRÓTY KLAWISZOWE ---

Możesz sterować programem bez odrywania rąk od klawiatury:

[Ctrl] + [Alt] + [PageUp]   -> TO NIE REKLAMA (Dodaj do Wyjątków/Whitelist)
   Użyj, jeśli program przez pomyłkę zablokował normalną piosenkę.

[Ctrl] + [Alt] + [PageDown] -> TO JEST REKLAMA (Dodaj do Blokowanych/Blacklist)
   Użyj, jeśli program przepuścił reklamę. Od teraz będzie ona usuwana natychmiast.

[Ctrl] + [Alt] + [End]      -> ZAMKNIJ PROGRAM

--- 4. MENU I IKONA (Prawy Przycisk Myszy) ---

Kliknij prawym przyciskiem na ikonę w pasku zadań (obok zegara):
- Aktualnie: Pokazuje co teraz gra.
- Cofnij blokadę: Jeśli program pomylił się przed chwilą, możesz to cofnąć.
- Whitelist / Blacklist: Możesz przeglądać i usuwać dodane wyjątki.
- Historia: Lista ostatnich akcji programu.
- Konfiguracja: Szybki dostęp do pliku ustawień.

--- 5. WŁASNE DŹWIĘKI I POWIADOMIENIA (NOWOŚĆ!) ---

Program wydaje dźwięki (beepy) przy blokowaniu. Możesz to zmienić!
Otwórz menu -> Konfiguracja -> Edytuj plik (Notatnik).

W pliku `config.json` znajdziesz sekcje "Sound_...". Możesz tam wgrać własne 
pliki MP3 lub WAV.

Przykład konfiguracji:
"Sound_BlockBlacklist": {
   "Enabled": true,                 <-- Czy dźwięk ma być włączony?
   "CustomSoundPath": "alert.mp3",  <-- Nazwa pliku (musi być w folderze z programem lub pełna ścieżka np. C:/Dźwięki/alert.wav)
   "WaitForFinish": true            <-- CZY CZEKAĆ? (Ważne!)
}

Co robi opcja "WaitForFinish"?
- TRUE (Włączone): Gdy program wykryje reklamę, NAJPIERW zatrzyma muzykę (pauza), 
  odtworzy Twój dźwięk do końca w ciszy, a dopiero potem puści kolejną piosenkę.
  Idealne dla śmiesznych tekstów lektora lub komunikatów typu "Reklama usunięta".
- FALSE (Wyłączone): Dźwięk odtworzy się "nałożony" na moment przełączania piosenki. 
  Lepsze dla krótkich dźwięków systemowych.

--- 6. TRYB NIEWIDZIALNY I OCHRONA PRACY (Focus Guard) ---

Program posiada funkcję "Focus Guard". Jeśli piszesz maila lub grasz w grę, 
a Spotify musi się zrestartować, żeby usunąć reklamę:
1. Spotify uruchomi się zminimalizowane.
2. Jeśli mimo to spróbuje "ukraść" aktywne okno, program w ułamku sekundy 
   przywróci Cię z powrotem do Twojej gry/pracy.

--- 7. ROZWIĄZYWANIE PROBLEMÓW ---

P: Okno Spotify wyskakuje mi na środek ekranu po blokadzie.
O: Prawdopodobnie używasz wersji ze Sklepu Windows. Pobierz klasyczną instalację 
   ze strony Spotify ("Download for Windows"), aby działało w pełni w tle.

P: Program ciągle restartuje Spotify na jednej piosence.
O: Być może dodałeś ją przez przypadek do Czarnej Listy. 
   Kliknij Prawym na ikonę -> Blacklist -> Usuń ten tytuł.

P: Moje własne dźwięki nie działają.
O: Sprawdź czy nazwa pliku w config.json jest identyczna jak pliku na dysku.
   Upewnij się, że plik dźwiękowy leży w tym samym folderze co program.
   Program obsługuje pliki .wav oraz .mp3.

===========================================================================
Miłego słuchania!
===========================================================================