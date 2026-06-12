using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SpotifyAdBlocker;

public static partial class ProcessManager
{
    private const string SpotifyProcessName = "Spotify";

    // P/Invoke definitions for CreateProcess
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public Int32 cb;
        public string lpReserved;
        public string lpDesktop;
        public string lpTitle;
        public Int32 dwX;
        public Int32 dwY;
        public Int32 dwXSize;
        public Int32 dwYSize;
        public Int32 dwXCountChars;
        public Int32 dwYCountChars;
        public Int32 dwFillAttribute;
        public Int32 dwFlags;
        public Int16 wShowWindow;
        public Int16 cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public int dwProcessId;
        public int dwThreadId;
    }

    private const int STARTF_USESHOWWINDOW = 0x00000001;
    private const short SW_SHOWMINNOACTIVE = 7;
    private const short SW_SHOWNA = 8;

    [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcess(
        string? lpApplicationName,
        string lpCommandLine,
        IntPtr lpProcessAttributes,
        IntPtr lpThreadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool bInheritHandles,
        uint dwCreationFlags,
        IntPtr lpEnvironment,
        string? lpCurrentDirectory,
        ref STARTUPINFO lpStartupInfo,
        out PROCESS_INFORMATION lpProcessInformation);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr hObject);

    /// <summary>
    /// Gets all running Spotify processes.
    /// </summary>
    public static Process[] GetSpotifyProcesses()
    {
        try
        {
            return Process.GetProcessesByName(SpotifyProcessName);
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// Kills a process and waits for it to exit.
    /// </summary>
    public static bool KillProcess(Process process)
    {
        try
        {
            if (process.HasExited)
            {
                return true;
            }

            process.Kill(entireProcessTree: true);
            process.WaitForExit(5000); // Wait up to 5 seconds
            return process.HasExited;
        }
        catch (Exception ex)
        {
            Logger.Log($"Error killing process: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Starts Spotify silently without stealing focus.
    /// </summary>
    public static bool StartSpotify(string path)
    {
        try
        {
            // 1. Try starting from executable path (Standard installation) with CreateProcess
            if (File.Exists(path))
            {
                // Prepare STARTUPINFO with SW_SHOWMINNOACTIVE
                var si = new STARTUPINFO();
                si.cb = Marshal.SizeOf(si);
                si.dwFlags = STARTF_USESHOWWINDOW;
                si.wShowWindow = SW_SHOWMINNOACTIVE; // Minimized and INACTIVE (no focus steal)

                var pi = new PROCESS_INFORMATION();

                // CreateProcess requires the full command line if application name is null, 
                // or specific handling. Usually just putting path in command line works best.
                // IMPORTANT: Add quotes around path to handle spaces.
                // Also adding --minimized arg for Spotify internal logic.
                string commandLine = $"\"{path}\" --minimized";

                Logger.Log($"Starting Spotify via CreateProcess: {commandLine}", Logger.LogLevel.Debug);

                if (CreateProcess(null, commandLine, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, null, ref si, out pi))
                {
                    // Clean up handles
                    CloseHandle(pi.hProcess);
                    CloseHandle(pi.hThread);
                    return true;
                }
                else
                {
                    Logger.Log($"CreateProcess failed. Error code: {Marshal.GetLastWin32Error()}");
                    // Fallback to standard start if low-level fails
                }
            }

            // 2. Fallback / Store Version: Try starting via protocol
            // (Store apps are harder to control via CreateProcess directly due to permissions/packaging)
            Logger.Log($"Spotify executable fallback or not found. Trying 'spotify:' protocol...", Logger.LogLevel.Debug);
            
            var psi = new ProcessStartInfo("spotify:") 
            { 
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Minimized // Best effort for protocol
            };
            using var pProtocol = Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex);
            return false;
        }
    }
}