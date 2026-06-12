using System.Text.Encodings.Web;
using System.Text.Json;

namespace SpotifyAdBlocker;

public class Config
{
    // Documentation for the user (will appear in JSON)
    public Dictionary<string, string> _Help { get; set; } = new()
    {
        { "CheckIntervalMs", "How often (ms) to check for ads" },
        { "PathToSpotify", "Full path to Spotify.exe" },
        { "FocusGuard", "Settings for preventing Spotify from stealing window focus on restart" },
        { "Visual_...", "Show balloon tip notifications for these events" },
        { "Sound_...", "Audio settings for these events. 'WaitForFinish': If true, pauses music/delays restart until sound ends (Custom sounds only)." },
        { "ForceRevertFocus", "If true, aggressively restores focus to previous window if Spotify steals it" }
    };

    public string PathToSpotify { get; set; } = string.Empty;
    public List<string> Whitelist { get; set; } = [];
    public List<string> Blacklist { get; set; } = [];
    public int CheckIntervalMs { get; set; } = 1000;
    public int RestartDelayMs { get; set; } = 500;
    public int AdDetectionDelayMs { get; set; } = 5000; // Not used in Aggressive mode but kept for compatibility
    public int GracePeriodMs { get; set; } = 2000;      // Initial wait for process to appear
    
    // Focus Guard Settings (v8.0)
    public bool ForceRevertFocus { get; set; } = true;     // Master switch for focus protection
    public int FocusGuardCheckIntervalMs { get; set; } = 10; // Check every 10ms (Extreme speed for Store apps)
    public int FocusGuardDurationMs { get; set; } = 5000;    // How long to keep checking after restart

    // Smart Resume Settings
    public int ResumeRetryIntervalMs { get; set; } = 500;  // How often to try unpausing
    public int ResumePollingIntervalMs { get; set; } = 100; // How often to check title after click
    public int ResumeMaxWaitPerClickMs { get; set; } = 2000; // Max wait for title change after click
    public int ResumeTimeoutMs { get; set; } = 30000;      // Max time to keep trying
    
    // Hotkeys (format: "Ctrl+Alt+W")
    public string HotkeyWhitelist { get; set; } = "Ctrl+Alt+PageUp";
    public string HotkeyBlacklist { get; set; } = "Ctrl+Alt+PageDown";
    public string HotkeyUndo { get; set; } = ""; // Disabled by default
    public string HotkeyExit { get; set; } = "Ctrl+Alt+End";
    public string HotkeyReloadConfig { get; set; } = ""; // Disabled by default
    
    // Logging Settings (v9.0)
    public bool Log_Debug { get; set; } = false;
    public bool Log_Info { get; set; } = true;
    public bool Log_Warning { get; set; } = true;
    public bool Log_Error { get; set; } = true;
    
    // Notification Overhaul (v7.0)
    public bool Visual_AppEvents { get; set; } = true;
    public SoundProfile Sound_AppEvents { get; set; } = new();
    
    public bool Visual_BlockBlacklist { get; set; } = true;
    public SoundProfile Sound_BlockBlacklist { get; set; } = new();
    
    public bool Visual_BlockSuspicious { get; set; } = true;
    public SoundProfile Sound_BlockSuspicious { get; set; } = new();
    
    public bool Visual_ListModify { get; set; } = true;
    public SoundProfile Sound_ListModify { get; set; } = new();
    
    public bool Visual_Errors { get; set; } = true;
    public SoundProfile Sound_Errors { get; set; } = new();

    public bool AutoResumePlayback { get; set; } = true;

    // Titles that can NEVER be blacklisted to prevent infinite restart loops
    public static readonly string[] ProtectedTitles = 
    [
        "Spotify", 
        "Spotify Free", 
        "Spotify Premium", 
        "Spotify - Free",
        "GDI+ Window", // System window sometimes visible
        ""             // Empty title
    ];

    public class SoundProfile
    {
        public bool Enabled { get; set; } = true;
        public string CustomSoundPath { get; set; } = ""; // Empty = Default Beep
        public bool WaitForFinish { get; set; } = false;  // Waits for sound to finish before resuming/restarting (Custom only)
    }

    private static readonly string ConfigPath = Path.Combine(AppContext.BaseDirectory, "config.json");
    private static readonly object SaveLock = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static async Task<Config> LoadOrCreateAsync()
    {
        if (File.Exists(ConfigPath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(ConfigPath);
                var config = JsonSerializer.Deserialize<Config>(json, JsonOptions);
                if (config != null)
                {
                    // Sanitize Blacklist: Remove protected titles to prevent loops
                    var removedCount = config.Blacklist.RemoveAll(x => 
                        ProtectedTitles.Contains(x, StringComparer.OrdinalIgnoreCase));
                    
                    if (removedCount > 0)
                    {
                        Logger.Log($"Removed {removedCount} protected titles from Blacklist (Safety Guard).");
                        await SaveAsync(config); // Save sanitized version
                    }

                    return config;
                }
            }
            catch (Exception ex)
            {
                // Backup corrupted config before overwriting
                try 
                {
                    var backupPath = ConfigPath + ".corrupted." + DateTime.Now.Ticks + ".bak";
                    File.Copy(ConfigPath, backupPath, true);
                    Logger.Log($"Corrupted config backed up to: {backupPath}");
                }
                catch { /* Ignore backup failure */ }

                Logger.Log($"Error loading config: {ex.Message}. Creating default config.");
            }
        }

        var defaultConfig = CreateDefault();
        await SaveAsync(defaultConfig);
        return defaultConfig;
    }

    public static async Task SaveAsync(Config config)
    {
        try
        {
            var json = JsonSerializer.Serialize(config, JsonOptions);
            await File.WriteAllTextAsync(ConfigPath, json);
        }
        catch (Exception ex)
        {
            Logger.Log($"Error saving config: {ex.Message}");
        }
    }

    public enum ListResult { Success, AlreadyExists, NotFound, Protected }

    public ListResult AddToWhitelist(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return ListResult.NotFound;
        
        lock (SaveLock)
        {
            if (Whitelist.Contains(title, StringComparer.OrdinalIgnoreCase))
                return ListResult.AlreadyExists;

            // Mutual exclusion
            Blacklist.RemoveAll(x => x.Equals(title, StringComparison.OrdinalIgnoreCase));
            
            Whitelist.Add(title);
            SaveNoLock();
            Logger.Log($"Added to whitelist: \"{title}\"");
            return ListResult.Success;
        }
    }

    public ListResult RemoveFromWhitelist(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return ListResult.NotFound;

        lock (SaveLock)
        {
            int removed = Whitelist.RemoveAll(x => x.Equals(title, StringComparison.OrdinalIgnoreCase));
            if (removed > 0)
            {
                SaveNoLock();
                Logger.Log($"Removed from whitelist: \"{title}\"");
                return ListResult.Success;
            }
            return ListResult.NotFound;
        }
    }

    public ListResult AddToBlacklist(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return ListResult.NotFound;

        if (ProtectedTitles.Contains(title, StringComparer.OrdinalIgnoreCase))
        {
            Logger.Log($"Blocked attempt to blacklist protected title: \"{title}\"");
            return ListResult.Protected;
        }
        
        lock (SaveLock)
        {
            if (Blacklist.Contains(title, StringComparer.OrdinalIgnoreCase))
                return ListResult.AlreadyExists;

            // Mutual exclusion
            Whitelist.RemoveAll(x => x.Equals(title, StringComparison.OrdinalIgnoreCase));

            Blacklist.Add(title);
            SaveNoLock();
            Logger.Log($"Added to blacklist: \"{title}\"");
            return ListResult.Success;
        }
    }

    public ListResult RemoveFromBlacklist(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return ListResult.NotFound;

        lock (SaveLock)
        {
            int removed = Blacklist.RemoveAll(x => x.Equals(title, StringComparison.OrdinalIgnoreCase));
            if (removed > 0)
            {
                SaveNoLock();
                Logger.Log($"Removed from blacklist: \"{title}\"");
                return ListResult.Success;
            }
            return ListResult.NotFound;
        }
    }

    public void ClearWhitelist()
    {
        lock (SaveLock)
        {
            Whitelist.Clear();
            SaveNoLock();
            Logger.Log("Whitelist cleared.");
        }
    }

    public void ClearBlacklist()
    {
        lock (SaveLock)
        {
            Blacklist.Clear();
            SaveNoLock();
            Logger.Log("Blacklist cleared.");
        }
    }

    private void SaveNoLock()
    {
        try
        {
            var json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(ConfigPath, json);
        }
        catch (Exception ex)
        {
            Logger.Log($"Error saving config: {ex.Message}");
        }
    }

    private static Config CreateDefault()
    {
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var defaultSpotifyPath = Path.Combine(appDataPath, "Spotify", "Spotify.exe");

        return new Config
        {
            PathToSpotify = defaultSpotifyPath,
            Whitelist = [],
            Blacklist = [],
            CheckIntervalMs = 1000,
            RestartDelayMs = 500,
            AdDetectionDelayMs = 5000,
            GracePeriodMs = 2000,
            
            // Focus Guard
            ForceRevertFocus = true,
            FocusGuardCheckIntervalMs = 10,
            FocusGuardDurationMs = 5000,

            ResumeRetryIntervalMs = 500,
            ResumePollingIntervalMs = 100,
            ResumeMaxWaitPerClickMs = 2000,
            ResumeTimeoutMs = 30000,
            HotkeyWhitelist = "Ctrl+Alt+PageUp",
            HotkeyBlacklist = "Ctrl+Alt+PageDown",
            HotkeyUndo = "",
            HotkeyExit = "Ctrl+Alt+End",
            HotkeyReloadConfig = "",
            Log_Debug = false,
            Log_Info = true,
            Log_Warning = true,
            Log_Error = true,
            
            Visual_AppEvents = true,
            Sound_AppEvents = new SoundProfile { Enabled = true },
            
            Visual_BlockBlacklist = true,
            Sound_BlockBlacklist = new SoundProfile { Enabled = true, WaitForFinish = true }, // Logic often benefits from pause here
            
            Visual_BlockSuspicious = true,
            Sound_BlockSuspicious = new SoundProfile { Enabled = true, WaitForFinish = true },
            
            Visual_ListModify = true,
            Sound_ListModify = new SoundProfile { Enabled = true },
            
            Visual_Errors = true,
            Sound_Errors = new SoundProfile { Enabled = true },
            
            AutoResumePlayback = true
        };
    }
}