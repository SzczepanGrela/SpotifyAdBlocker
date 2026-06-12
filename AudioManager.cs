using System.Media;
using System.Runtime.InteropServices;
using System.Text;

namespace SpotifyAdBlocker;

public static class AudioManager
{
    // mciSendString for MP3/WAV playback
    [DllImport("winmm.dll")]
    private static extern long mciSendString(string strCommand, StringBuilder? strReturn, int iReturnLength, IntPtr hwndCallback);

    /// <summary>
    /// Plays a sound based on the provided configuration profile.
    /// Handles custom files (WAV/MP3) and falls back to system beeps if configured or if file fails.
    /// </summary>
    public static async Task PlaySoundAsync(Config.SoundProfile profile, AdBlockerService.NotificationCategory category, Config.ListResult listResult = Config.ListResult.Success)
    {
        if (!profile.Enabled) return;

        // 1. Custom Sound Logic
        if (!string.IsNullOrWhiteSpace(profile.CustomSoundPath))
        {
            string fullPath = Path.IsPathRooted(profile.CustomSoundPath) 
                ? profile.CustomSoundPath 
                : Path.Combine(AppContext.BaseDirectory, profile.CustomSoundPath);

            if (File.Exists(fullPath))
            {
                try
                {
                    await PlayCustomFileAsync(fullPath, profile.WaitForFinish);
                    return; // Success, skip beep
                }
                catch (Exception ex)
                {
                    Logger.Log($"Error playing custom sound '{fullPath}': {ex.Message}. Falling back to default beep.", Logger.LogLevel.Warning);
                }
            }
            else
            {
                 Logger.Log($"Custom sound file not found: '{fullPath}'. Falling back to default beep.", Logger.LogLevel.Warning);
            }
        }

        // 2. Default Beep Logic (Fallback)
        // Beeps are synchronous but short, we wrap them in Task to not block if not needed
        // Note: WaitForFinish does NOT apply to beeps as requested by user.
        await Task.Run(() => PlayDefaultBeep(category, listResult));
    }

    private static async Task PlayCustomFileAsync(string path, bool waitForFinish)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        
        if (ext == ".wav")
        {
            // Use SoundPlayer for WAV (Simpler, native .NET)
            // Note: SoundPlayer.PlaySync blocks, Play is async fire-and-forget.
            // If waitForFinish is true, we use PlaySync in a Task.
            await Task.Run(() => 
            {
                using var player = new SoundPlayer(path);
                if (waitForFinish)
                    player.PlaySync();
                else
                    player.Play();
            });
        }
        else if (ext == ".mp3")
        {
            // Use MCI for MP3
            string alias = "SpotifyAdBlockerAudio_" + Guid.NewGuid().ToString("N");
            
            // Open
            mciSendString($"open \"{path}\" type mpegvideo alias {alias}", null, 0, IntPtr.Zero);
            
            // Play
            string command = waitForFinish ? $"play {alias} wait" : $"play {alias}";
            
            if (waitForFinish)
            {
                // Synchronous wait via MCI
                await Task.Run(() => 
                {
                    mciSendString(command, null, 0, IntPtr.Zero);
                    mciSendString($"close {alias}", null, 0, IntPtr.Zero);
                });
            }
            else
            {
                // Fire and forget, but we need to cleanup eventually? 
                // MCI "play" is async without "wait". 
                // Warning: If we close immediately, it stops. 
                // For fire-and-forget MP3, we might leak the alias handle until app exit or need a complex callback.
                // Simplified approach: Just fire play. Windows cleans up MCI on process exit.
                // Better approach: Let it play, but we can't easily close it when done without a timer.
                // For this CLI tool, leaving it open is "okay-ish" but not perfect. 
                // Alternative: Block just enough to issue the command.
                mciSendString($"play {alias}", null, 0, IntPtr.Zero);
                
                // To avoid leaking thousands of aliases, maybe we should track them?
                // For now, let's assume usage isn't high frequency spam.
            }
        }
    }

    private static void PlayDefaultBeep(AdBlockerService.NotificationCategory cat, Config.ListResult result)
    {
        try
        {
            switch (cat)
            {
                case AdBlockerService.NotificationCategory.AppEvents:
                    PlayBeepGen(440, 100, 0.3); PlayBeepGen(554, 100, 0.3); PlayBeepGen(659, 150, 0.3);
                    break;
                
                case AdBlockerService.NotificationCategory.SoftSkip:
                    PlayBeepGen(1000, 50, 0.2); PlayBeepGen(1500, 100, 0.2);
                    break;

                case AdBlockerService.NotificationCategory.BlockBlacklist:
                case AdBlockerService.NotificationCategory.BlockSuspicious:
                    PlayBeepGen(150, 150, 0.35); Thread.Sleep(50); PlayBeepGen(100, 300, 0.35);
                    break;

                case AdBlockerService.NotificationCategory.ListModify:
                    if (result == Config.ListResult.Success) 
                        { PlayBeepGen(600, 80, 0.3); PlayBeepGen(800, 80, 0.3); }
                    else if (result == Config.ListResult.NotFound) 
                        { PlayBeepGen(800, 80, 0.3); PlayBeepGen(600, 80, 0.3); }
                    else 
                        { PlayBeepGen(600, 100, 0.3); }
                    break;

                case AdBlockerService.NotificationCategory.Errors:
                    PlayBeepGen(200, 400, 0.35);
                    break;
            }
        }
        catch { }
    }

    // Moved from AdBlockerService
    private static void PlayBeepGen(int frequency, int durationMs, double volume)
    {
        try
        {
            int sampleRate = 44100;
            short bitsPerSample = 16;
            short channels = 1;
            int blockAlign = channels * (bitsPerSample / 8);
            int byteRate = sampleRate * blockAlign;
            int numSamples = sampleRate * durationMs / 1000;
            int dataSize = numSamples * blockAlign;

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);

            writer.Write("RIFF".ToCharArray());
            writer.Write(36 + dataSize);
            writer.Write("WAVE".ToCharArray());
            writer.Write("fmt ".ToCharArray());
            writer.Write(16);
            writer.Write((short)1);
            writer.Write(channels);
            writer.Write(sampleRate);
            writer.Write(byteRate);
            writer.Write((short)blockAlign);
            writer.Write(bitsPerSample);
            writer.Write("data".ToCharArray());
            writer.Write(dataSize);

            double angleIncrement = 2 * Math.PI * frequency / sampleRate;
            short maxAmplitude = (short)(short.MaxValue * volume);
            int fadeOutSamples = Math.Min(numSamples, sampleRate * 20 / 1000); 
            int fadeStartSample = numSamples - fadeOutSamples;

            for (int i = 0; i < numSamples; i++)
            {
                double currentVolume = 1.0;
                if (i >= fadeStartSample) currentVolume = (double)(numSamples - i) / fadeOutSamples;
                short sample = (short)(maxAmplitude * currentVolume * Math.Sin(angleIncrement * i));
                writer.Write(sample);
            }

            stream.Position = 0;
            using var player = new SoundPlayer(stream);
            player.PlaySync();
        }
        catch 
        { 
            try { Console.Beep(frequency, durationMs); } catch { }
        }
    }
    
    public static void PlayStartSound() => PlayDefaultBeep(AdBlockerService.NotificationCategory.AppEvents, Config.ListResult.Success);
    public static void PlayStopSound() 
    {
        // Stop: Descending
        try { PlayBeepGen(659, 100, 0.3); PlayBeepGen(554, 100, 0.3); PlayBeepGen(440, 150, 0.3); } catch { }
    }
}
