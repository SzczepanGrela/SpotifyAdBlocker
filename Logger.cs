namespace SpotifyAdBlocker;

public static class Logger
{
    public enum LogLevel { Debug, Info, Warning, Error }

    private static readonly string LogPath = Path.Combine(AppContext.BaseDirectory, "spotify_adblocker.log");
    private static readonly object LogLock = new();

    private static bool _logDebug = false;
    private static bool _logInfo = true;
    private static bool _logWarning = true;
    private static bool _logError = true;

    static Logger()
    {
        try
        {            // Log rotation: if > 5MB, archive it
            var fileInfo = new FileInfo(LogPath);
            if (fileInfo.Exists && fileInfo.Length > 5 * 1024 * 1024) // 5 MB
            {
                var archivePath = LogPath + ".old";
                if (File.Exists(archivePath))
                {
                    File.Delete(archivePath);
                }
                File.Move(LogPath, archivePath);
            }
        }
        catch { /* Best effort */ }
    }

    public static void Setup(Config config)
    {
        _logDebug = config.Log_Debug;
        _logInfo = config.Log_Info;
        _logWarning = config.Log_Warning;
        _logError = config.Log_Error;
    }

    public static void Log(string message, LogLevel level = LogLevel.Info)
    {
        bool enabled = level switch
        {
            LogLevel.Debug => _logDebug,
            LogLevel.Info => _logInfo,
            LogLevel.Warning => _logWarning,
            LogLevel.Error => _logError,
            _ => true
        };

        if (!enabled) return;

        try
        {
            lock (LogLock)
            {
                var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                var levelTag = level.ToString().ToUpper();
                File.AppendAllText(LogPath, $"[{timestamp}] [{levelTag}] {message}{Environment.NewLine}");
            }
        }
        catch { /* Best effort */ }
    }

    public static void LogAdDetected(string title)
    {
        Log($"AD DETECTED: \"{title}\". Restarting Spotify.", LogLevel.Info);
    }

    public static void LogRestartSuccess()
    {
        Log("Spotify restarted successfully.", LogLevel.Info);
    }

    public static void LogError(Exception ex)
    {
        Log($"CRITICAL ERROR: {ex.Message}{Environment.NewLine}{ex.StackTrace}", LogLevel.Error);
    }
}
