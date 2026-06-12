using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SpotifyAdBlocker;

public enum AdDetectionResult
{
    Ignore,      // Paused, empty, etc.
    Safe,        // Normal song (has " - " or in whitelist)
    AdImmediate, // Known ad (in blacklist) - restart immediately
    AdDelayed    // Potential ad (no " - ", not in whitelist) - wait for confirmation
}

public partial class AdBlockerService
{
    // PostMessage constants
    private const int WM_APPCOMMAND = 0x0319;
    private const int APPCOMMAND_MEDIA_NEXTTRACK = 11;
    private const int APPCOMMAND_MEDIA_PLAY_PAUSE = 14;

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    private Config _config;
    private bool _inGracePeriod;
    
    // Current window title (for hotkey actions)
    private string _currentWindowTitle = string.Empty;

    // Last blocked state
    private string? _lastBlockedTitle;
    private string _lastBlockReason = string.Empty;

    // History of blocked items
    private readonly List<string> _blockHistory = [];

    public enum NotificationCategory { AppEvents, BlockBlacklist, BlockSuspicious, SoftSkip, ListModify, Errors }

    public event Action<string, string, ToolTipIcon>? OnNotification;
    public event Action<string, string>? OnBlockOccurred; // title, reason

    public AdBlockerService(Config config)
    {
        _config = config;
        Logger.Setup(config);
        Logger.Log("AdBlockerService initialized", Logger.LogLevel.Info);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Logger.Log("Spotify Ad Blocker started");

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await CheckAndRestartIfNeededAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex);
            }

            try
            {
                await Task.Delay(_config.CheckIntervalMs, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        Logger.Log("Spotify Ad Blocker stopped");
    }

    public async Task PerformNotificationAsync(string title, string msg, ToolTipIcon icon, NotificationCategory cat, Config.ListResult result = Config.ListResult.Success)
    {
        // 1. Visual Notification (Fire and forget on UI thread via event)
        bool visual = cat switch
        {
            NotificationCategory.AppEvents => _config.Visual_AppEvents,
            NotificationCategory.BlockBlacklist => _config.Visual_BlockBlacklist,
            NotificationCategory.BlockSuspicious => _config.Visual_BlockSuspicious,
            NotificationCategory.SoftSkip => _config.Visual_AppEvents, // Reuse AppEvents for skip visual
            NotificationCategory.ListModify => _config.Visual_ListModify,
            NotificationCategory.Errors => _config.Visual_Errors,
            _ => true
        };

        // Enforce Info icon for better visibility if None was passed, but keep Errors as Warning/Error
        if (icon == ToolTipIcon.None) icon = ToolTipIcon.Info;

        if (visual) OnNotification?.Invoke(title, msg, icon);

        // 2. Audio Notification (Awaited)
        Config.SoundProfile profile = cat switch
        {
            NotificationCategory.AppEvents => _config.Sound_AppEvents,
            NotificationCategory.BlockBlacklist => _config.Sound_BlockBlacklist,
            NotificationCategory.BlockSuspicious => _config.Sound_BlockSuspicious,
            NotificationCategory.SoftSkip => _config.Sound_AppEvents, // Reuse AppEvents logic/sound for SoftSkip if not separated (Plan: Use AppEvents profile for now or add specific one?)
            // Correction: Previous code used AppEvents for SoftSkip audio too.
            // Let's use Sound_AppEvents for SoftSkip to match legacy behavior unless we add Sound_SoftSkip. 
            // For now, mapping SoftSkip -> Sound_AppEvents.
            NotificationCategory.ListModify => _config.Sound_ListModify,
            NotificationCategory.Errors => _config.Sound_Errors,
            _ => new Config.SoundProfile()
        };

        await AudioManager.PlaySoundAsync(profile, cat, result);
    }

    // Static proxies for Program.cs (which can't easily await)
    public static void PlayStartSound() => AudioManager.PlayStartSound();
    public static void PlayStopSound() => AudioManager.PlayStopSound();

    public string GetCurrentTitle() => _currentWindowTitle;
    public List<string> GetWhitelist() => _config.Whitelist.ToList();
    public List<string> GetBlacklist() => _config.Blacklist.ToList();
    public List<string> GetBlockHistory() => _blockHistory.ToList();

    public string? GetLastBlockedTitle() => _lastBlockedTitle;

    /// <summary>
    /// Sends a media command directly to the specific Spotify window.
    /// Does not affect other applications.
    /// </summary>
    private void SendSpotifyCommand(IntPtr hWnd, int appCommand)
    {
        if (hWnd == IntPtr.Zero) return;
        
        // Command in high word, device in low word (0)
        IntPtr lParam = (IntPtr)((appCommand << 16) | 0);
        PostMessage(hWnd, WM_APPCOMMAND, IntPtr.Zero, lParam);
    }

    private async Task CheckAndRestartIfNeededAsync(CancellationToken cancellationToken)
    {
        if (_inGracePeriod) return;

        var processes = ProcessManager.GetSpotifyProcesses();
        if (processes.Length == 0) return;

        try
        {
            foreach (var process in processes)
            {
                var windowTitle = WindowHelper.GetMainWindowTitle(process);
                if (string.IsNullOrWhiteSpace(windowTitle)) continue;

                _currentWindowTitle = windowTitle;
                var result = CheckTitle(windowTitle);

                if (result == AdDetectionResult.AdImmediate || result == AdDetectionResult.AdDelayed)
                {
                    _lastBlockedTitle = windowTitle;
                    _lastBlockReason = result == AdDetectionResult.AdImmediate ? "Blacklist" : "Podejrzany tytuł";
                    bool isBlacklist = result == AdDetectionResult.AdImmediate;
                    
                    if (!_blockHistory.Contains(windowTitle))
                    {
                        _blockHistory.Insert(0, windowTitle);
                        if (_blockHistory.Count > 10) _blockHistory.RemoveAt(10);
                    }

                    Logger.Log($"Detection: {windowTitle} ({_lastBlockReason}). Attempting skip...");
                    OnBlockOccurred?.Invoke(windowTitle, _lastBlockReason);

                    // 1. Try to SKIP first (Targeted)
                    // If custom sound with WaitForFinish is enabled, we should PAUSE first to play the sound in silence.
                    // But we don't know if skip will succeed yet. 
                    // Strategy: Try skip. If title changes, THEN play notification sound.
                    
                    SendSpotifyCommand(process.MainWindowHandle, APPCOMMAND_MEDIA_NEXTTRACK);
                    
                    // Wait briefly to see if title changes
                    await Task.Delay(500, cancellationToken);
                    
                    // REFRESH PROCESS STATE to get new title
                    process.Refresh();
                    var newTitle = WindowHelper.GetMainWindowTitle(process);

                    if (!string.Equals(windowTitle, newTitle, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(newTitle))
                    {
                        // Success: Title changed!
                        // Logic for "Wait For Finish" on Skip:
                        // If configured to wait, we pause now, play sound, then resume.
                        var profile = _config.Sound_AppEvents; // SoftSkip uses AppEvents profile per current logic
                        
                        if (profile.Enabled && profile.WaitForFinish && !string.IsNullOrEmpty(profile.CustomSoundPath))
                        {
                            // PAUSE the NEW song immediately
                            SendSpotifyCommand(process.MainWindowHandle, APPCOMMAND_MEDIA_PLAY_PAUSE);
                            
                            // Play notification (Waits)
                            await PerformNotificationAsync($"⏭️ Pominięto ({_lastBlockReason})", windowTitle, ToolTipIcon.Info, NotificationCategory.SoftSkip);
                            
                            // RESUME (Play)
                            SendSpotifyCommand(process.MainWindowHandle, APPCOMMAND_MEDIA_PLAY_PAUSE);
                        }
                        else
                        {
                            // Standard behavior: Just play sound over music
                            await PerformNotificationAsync($"⏭️ Pominięto ({_lastBlockReason})", windowTitle, ToolTipIcon.Info, NotificationCategory.SoftSkip);
                        }
                        
                        return; // Exit loop, wait for next check interval
                    }

                    // 2. Skip failed (title same), enforce RESTART
                    Logger.Log($"Skip failed for: {windowTitle}. Enforcing restart.");

                    // FOCUS PROTECTION: Remember what the user is currently doing
                    IntPtr userWindow = WindowHelper.GetForegroundWindow();

                    // Kill process
                    ProcessManager.KillProcess(process);
                    
                    // Play notification Sound (Now that process is dead, we have silence)
                    // If WaitForFinish is true, this will delay the restart.
                    await PerformNotificationAsync($"🚫 Zrestartowano ({_lastBlockReason})", windowTitle, ToolTipIcon.Warning, isBlacklist ? NotificationCategory.BlockBlacklist : NotificationCategory.BlockSuspicious);

                    _inGracePeriod = true;
                    // Wait for kill (ensure file locks released)
                    await Task.Delay(2000, cancellationToken); 
                    
                    // Restart
                    ProcessManager.StartSpotify(_config.PathToSpotify);
                    
                    // FOCUS PROTECTION: Restore focus immediately and monitor for a few seconds
                    if (_config.ForceRevertFocus)
                    {
                        _ = Task.Run(async () => {
                            int elapsed = 0;
                            while (elapsed < _config.FocusGuardDurationMs)
                            {
                                await Task.Delay(_config.FocusGuardCheckIntervalMs);
                                elapsed += _config.FocusGuardCheckIntervalMs;

                                IntPtr current = WindowHelper.GetForegroundWindow();
                                // If user was doing something else and Spotify took focus
                                if (userWindow != IntPtr.Zero && current != userWindow)
                                {
                                    // Check if the focus thief is Spotify
                                    var foregroundProcs = ProcessManager.GetSpotifyProcesses();
                                    if (foregroundProcs.Any(p => p.MainWindowHandle == current))
                                    {
                                        WindowHelper.SetForegroundWindow(userWindow);
                                    }
                                }
                            }
                        });
                    }

                    // Grace period to avoid immediate re-trigger
                    await Task.Delay(_config.GracePeriodMs, cancellationToken);
                    
                    if (_config.AutoResumePlayback)
                    {
                        // Try to find the NEW Spotify process to send the Next Track command
                        for (int i = 0; i < 5; i++)
                        {
                            await Task.Delay(1000, cancellationToken); 
                            var newProcs = ProcessManager.GetSpotifyProcesses();
                            var newMainProc = newProcs.FirstOrDefault(p => p.MainWindowHandle != IntPtr.Zero);
                            
                            if (newMainProc != null)
                            {
                                // Send NEXT TRACK to skip the repeated song
                                SendSpotifyCommand(newMainProc.MainWindowHandle, APPCOMMAND_MEDIA_NEXTTRACK);
                                break;
                            }
                        }
                    }
                    
                    _inGracePeriod = false;
                }
            }
        }
        catch (Exception ex)
        {
             Logger.LogError(ex);
        }
    }

    private AdDetectionResult CheckTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title) || Config.ProtectedTitles.Contains(title, StringComparer.OrdinalIgnoreCase)) 
            return AdDetectionResult.Ignore;

        if (_config.Whitelist.Any(w => title.Contains(w, StringComparison.OrdinalIgnoreCase)))
            return AdDetectionResult.Safe;

        if (_config.Blacklist.Any(b => title.Contains(b, StringComparison.OrdinalIgnoreCase)))
            return AdDetectionResult.AdImmediate;

        // "Artist - Title" pattern usually means song
        if (title.Contains(" - "))
            return AdDetectionResult.Safe;

        return AdDetectionResult.AdDelayed;
    }

    public void ToggleCurrentWhitelist()
    {
        if (string.IsNullOrWhiteSpace(_currentWindowTitle)) return;
        var res = _config.AddToWhitelist(_currentWindowTitle);
        if (res == Config.ListResult.AlreadyExists)
        {
             _config.RemoveFromWhitelist(_currentWindowTitle);
             _ = PerformNotificationAsync("🗑️ Usunięto z wyjątków", _currentWindowTitle, ToolTipIcon.Info, NotificationCategory.ListModify, Config.ListResult.NotFound);
        }
        else
        {
            _ = PerformNotificationAsync("✅ Dodano do wyjątków", _currentWindowTitle, ToolTipIcon.Info, NotificationCategory.ListModify, res);
        }
    }

    public void ToggleCurrentBlacklist()
    {
        if (string.IsNullOrWhiteSpace(_currentWindowTitle)) return;
        var res = _config.AddToBlacklist(_currentWindowTitle);
        if (res == Config.ListResult.AlreadyExists)
        {
             _config.RemoveFromBlacklist(_currentWindowTitle);
             _ = PerformNotificationAsync("🗑️ Usunięto z blokowanych", _currentWindowTitle, ToolTipIcon.Info, NotificationCategory.ListModify, Config.ListResult.NotFound);
        }
        else if (res == Config.ListResult.Protected)
        {
             _ = PerformNotificationAsync("⚠️ Błąd (Chroniony)", "Nie można zablokować tego tytułu (Systemowy)", ToolTipIcon.Error, NotificationCategory.Errors);
        }
        else
        {
            _ = PerformNotificationAsync("⛔ Dodano do blokowanych", _currentWindowTitle, ToolTipIcon.Info, NotificationCategory.ListModify, res);
        }
    }

    public void UndoLastBlock()
    {
        if (string.IsNullOrWhiteSpace(_lastBlockedTitle)) return;
        WhitelistSpecific(_lastBlockedTitle);
    }

    public async Task ReloadConfigAsync()
    {
        _config = await Config.LoadOrCreateAsync();
        Logger.Log("Config reloaded.");
    }

    public void ExplicitAddToWhitelist()
    {
        if (string.IsNullOrWhiteSpace(_currentWindowTitle)) return;
        var res = _config.AddToWhitelist(_currentWindowTitle);
        _ = PerformNotificationAsync("✅ Dodano do wyjątków", res == Config.ListResult.Success ? _currentWindowTitle : "Już na liście", ToolTipIcon.Info, NotificationCategory.ListModify, res);
    }

    public void ExplicitAddToBlacklist()
    {
        if (string.IsNullOrWhiteSpace(_currentWindowTitle)) return;
        var res = _config.AddToBlacklist(_currentWindowTitle);
        _ = PerformNotificationAsync("⛔ Dodano do blokowanych", res == Config.ListResult.Success ? _currentWindowTitle : (res == Config.ListResult.Protected ? "Chroniony" : "Już na liście"), ToolTipIcon.Info, NotificationCategory.ListModify, res);
    }

    public void RemoveSpecificFromWhitelist(string item)
    {
        var res = _config.RemoveFromWhitelist(item);
        _ = PerformNotificationAsync("🗑️ Usunięto z wyjątków", item, ToolTipIcon.Info, NotificationCategory.ListModify, res);
    }

    public void RemoveSpecificFromBlacklist(string item)
    {
        var res = _config.RemoveFromBlacklist(item);
        _ = PerformNotificationAsync("🗑️ Usunięto z blokowanych", item, ToolTipIcon.Info, NotificationCategory.ListModify, res);
    }

    public void WhitelistSpecific(string item)
    {
        var res = _config.AddToWhitelist(item);
        _ = PerformNotificationAsync("✅ Przywrócono (Wyjątek)", item, ToolTipIcon.Info, NotificationCategory.ListModify, res);
    }

    public void ClearWhitelist()
    {
        _config.ClearWhitelist();
        _ = PerformNotificationAsync("Wyjątki (Whitelist)", "Lista została wyczyszczona.", ToolTipIcon.Info, NotificationCategory.ListModify, Config.ListResult.Success);
    }

    public void ClearBlacklist()
    {
        _config.ClearBlacklist();
        _ = PerformNotificationAsync("Blokowane (Blacklist)", "Lista została wyczyszczona.", ToolTipIcon.Info, NotificationCategory.ListModify, Config.ListResult.Success);
    }
}