# SpotifyAdBlocker - Project Status & Knowledge

## Overview
A .NET 9.0 Windows Forms application that runs in the system tray to mute, skip, or restart Spotify when ads are detected. It uses low-level WinAPI to ensure a non-intrusive user experience.

## Key Technical Knowledge

### Ad Detection & Logic
- **Detection:** Based on `MainWindowTitle`. If title lacks " - " and isn't whitelisted, it's a potential ad.
- **Surgical Action:** Uses `PostMessage` with `WM_APPCOMMAND` (Next Track = 11, Play/Pause = 14) to target Spotify specifically.
- **Skip-First Approach:** Attempts to skip the ad first. If the title doesn't change after 500ms, it proceeds to restart Spotify.
- **Restart Logic:** Uses `CreateProcess` with `SW_SHOWMINNOACTIVE` (7) to start Spotify minimized and inactive (classic version).
- **Next Track on Resume:** Sends `Next Track` command after restart to avoid repeating the song that was interrupted by the ad.

### Focus Protection (Focus Guard)
- **Problem:** Spotify (especially Microsoft Store version) tends to steal focus on startup.
- **Solution:** A high-speed (10ms interval) monitoring loop that runs for 5 seconds after restart. It remembers the user's active window and restores it immediately if Spotify takes focus.

### Notifications & UI
- **High-Quality Icon:** Embedded as a resource (`EmbeddedResource`). Supports multiple resolutions (16x16 up to 128x128/256x256). Loaded via `GetManifestResourceStream` to ensure sharpness in the System Tray (avoids `ExtractAssociatedIcon` resolution loss).
- **Notification Fix:** Windows ignores balloon tip timeouts < 5s. We force-hide the tip after 1s by toggling `trayIcon.Visible`.
- **Audio Overhaul:** Handled by `AudioManager.cs`.
    - **Custom Sounds:** Supports `.wav` (via `SoundPlayer`) and `.mp3` (via `mciSendString` / `winmm.dll`).
    - **Beep Fallback:** Custom generated sine waves if no file is provided or if loading fails.
    - **Pause-Wait-Next Flow:** If `WaitForFinish` is enabled, the service pauses Spotify, plays the sound, and then resumes (for skips) or delays restart until audio ends.

### Build & Configuration
- **Build Command:** `dotnet publish SpotifyAdBlocker.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`
- **Output:** `bin\Release\net9.0-windows\win-x64\publish\`
- **Config:** `config.json` uses `SoundProfile` objects for audio settings (Enabled, CustomSoundPath, WaitForFinish).

## Known Limitations
- **Microsoft Store Version:** Cannot be started via `CreateProcess` with `SW_SHOWMINNOACTIVE`. Relies on the "Focus Guard" for invisibility.
- **Web Player:** The app only controls the desktop client (`Spotify.exe`), not browser-based players.

## Important Maintenance
- **Icon Updates:** When changing `icon.ico`, ensure it contains a clean 16x16 layer for the Tray. The file must be set as `EmbeddedResource` in `.csproj`.
- **Audio:** Custom sounds are resolved relative to `AppContext.BaseDirectory` or via absolute paths.
- **P/Invoke:** Use `LibraryImport` for performance where possible. `AudioManager` uses `DllImport` for `winmm.dll`.
