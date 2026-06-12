using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SpotifyAdBlocker;

public static partial class WindowHelper
{
    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetWindowText(IntPtr hWnd, [Out] char[] lpString, int nMaxCount);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextLengthW", SetLastError = true)]
    private static partial int GetWindowTextLength(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    public static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(IntPtr hWnd);

    /// <summary>
    /// Gets the main window title of a process.
    /// Falls back to P/Invoke if Process.MainWindowTitle is empty.
    /// </summary>
    public static string GetMainWindowTitle(Process process)
    {
        try
        {
            // First try the built-in property - it's usually sufficient for Spotify
            if (!string.IsNullOrEmpty(process.MainWindowTitle))
            {
                return process.MainWindowTitle;
            }

            // Fallback: try to get window title via P/Invoke
            var handle = process.MainWindowHandle;
            if (handle == IntPtr.Zero)
            {
                return string.Empty;
            }

            return GetWindowTitle(handle);
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// Gets window title from a window handle using P/Invoke.
    /// </summary>
    private static string GetWindowTitle(IntPtr hWnd)
    {
        var length = GetWindowTextLength(hWnd);
        if (length == 0)
        {
            return string.Empty;
        }

        var buffer = new char[length + 1];
        GetWindowText(hWnd, buffer, buffer.Length);
        return new string(buffer).TrimEnd('\0');
    }

    /// <summary>
    /// Checks if the window is visible.
    /// </summary>
    public static bool IsVisible(IntPtr hWnd)
    {
        return IsWindowVisible(hWnd);
    }
}