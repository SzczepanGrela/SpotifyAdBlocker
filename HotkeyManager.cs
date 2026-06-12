using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SpotifyAdBlocker;

public partial class HotkeyManager : IMessageFilter, IDisposable
{
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(IntPtr hWnd, int id);

    // Modifier keys
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_NOREPEAT = 0x4000;

    // Windows messages
    private const uint WM_HOTKEY = 0x0312;

    // Hotkey IDs
    private const int HOTKEY_WHITELIST = 1;
    private const int HOTKEY_BLACKLIST = 2;
    private const int HOTKEY_EXIT = 3;
    private const int HOTKEY_RELOAD = 4;
    private const int HOTKEY_UNDO = 5;

    public event Action? OnWhitelistPressed;
    public event Action? OnBlacklistPressed;
    public event Action? OnUndoPressed;
    public event Action? OnExitPressed;
    public event Action? OnReloadConfigPressed;

    private bool _disposed;
    private readonly List<int> _registeredHotkeys = [];

    // IMessageFilter implementation
    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            var hotkeyId = (int)m.WParam;
            HandleHotkey(hotkeyId);
            return true; // Mark as handled
        }
        return false;
    }

    public bool RegisterHotkeys(Config config)
    {
        var success = true;

        success &= RegisterHotkey(HOTKEY_WHITELIST, config.HotkeyWhitelist);
        success &= RegisterHotkey(HOTKEY_BLACKLIST, config.HotkeyBlacklist);
        success &= RegisterHotkey(HOTKEY_UNDO, config.HotkeyUndo);
        success &= RegisterHotkey(HOTKEY_EXIT, config.HotkeyExit);
        success &= RegisterHotkey(HOTKEY_RELOAD, config.HotkeyReloadConfig);

        if (success)
        {
            Logger.Log($"Hotkeys registered: Whitelist={config.HotkeyWhitelist}, Blacklist={config.HotkeyBlacklist}, Undo={config.HotkeyUndo}, Exit={config.HotkeyExit}");
        }
        else
        {
            Logger.Log("Warning: Some hotkeys could not be registered (may be in use by another application)");
        }

        return success;
    }

    private bool RegisterHotkey(int id, string hotkeyString)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(hotkeyString))
            {
                // Feature disabled by user
                return true; 
            }

            var (modifiers, keyCode) = ParseHotkey(hotkeyString);
            if (keyCode == 0) return false;

            // Register to main thread queue (hWnd = IntPtr.Zero)
            // This works because IMessageFilter intercepts thread messages
            var result = RegisterHotKey(IntPtr.Zero, id, modifiers | MOD_NOREPEAT, keyCode);
            if (result)
            {
                _registeredHotkeys.Add(id);
            }
            else
            {
                Logger.Log($"Failed to register hotkey: {hotkeyString}");
            }
            return result;
        }
        catch (Exception ex)
        {
            Logger.Log($"Error registering hotkey {hotkeyString}: {ex.Message}");
            return false;
        }
    }

    private static (uint modifiers, uint keyCode) ParseHotkey(string hotkey)
    {
        if (string.IsNullOrWhiteSpace(hotkey))
            return (0, 0);

        uint modifiers = 0;
        uint keyCode = 0;

        var parts = hotkey.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        
        foreach (var part in parts)
        {
            var upperPart = part.ToUpperInvariant();
            switch (upperPart)
            {
                case "CTRL":
                case "CONTROL":
                    modifiers |= MOD_CONTROL;
                    break;
                case "ALT":
                    modifiers |= MOD_ALT;
                    break;
                case "SHIFT":
                    modifiers |= MOD_SHIFT;
                    break;
                default:
                    // It's a key
                    keyCode = GetVirtualKeyCode(upperPart);
                    break;
            }
        }

        return (modifiers, keyCode);
    }

    private static uint GetVirtualKeyCode(string key)
    {
        // Single character keys (A-Z, 0-9)
        if (key.Length == 1)
        {
            var c = key[0];
            if (c >= 'A' && c <= 'Z')
                return (uint)c; // Virtual key codes for A-Z are same as ASCII
            if (c >= '0' && c <= '9')
                return (uint)c; // Virtual key codes for 0-9 are same as ASCII
        }

        // Function keys
        if (key.StartsWith("F") && key.Length >= 2 && key.Length <= 3)
        {
            if (int.TryParse(key[1..], out var fNum) && fNum >= 1 && fNum <= 24)
            {
                return (uint)(0x70 + fNum - 1); // VK_F1 = 0x70
            }
        }

        // Special keys
        return key switch
        {
            "SPACE" => 0x20,
            "ENTER" => 0x0D,
            "TAB" => 0x09,
            "ESCAPE" or "ESC" => 0x1B,
            "BACKSPACE" => 0x08,
            "DELETE" or "DEL" => 0x2E,
            "INSERT" or "INS" => 0x2D,
            "HOME" => 0x24,
            "END" => 0x23,
            "PAGEUP" or "PGUP" => 0x21,
            "PAGEDOWN" or "PGDN" => 0x22,
            "UP" => 0x26,
            "DOWN" => 0x28,
            "LEFT" => 0x25,
            "RIGHT" => 0x27,
            _ => 0
        };
    }

    private void HandleHotkey(int hotkeyId)
    {
        switch (hotkeyId)
        {
            case HOTKEY_WHITELIST:
                Logger.Log("Hotkey pressed: Whitelist");
                OnWhitelistPressed?.Invoke();
                break;
            case HOTKEY_BLACKLIST:
                Logger.Log("Hotkey pressed: Blacklist");
                OnBlacklistPressed?.Invoke();
                break;
            case HOTKEY_UNDO:
                Logger.Log("Hotkey pressed: Undo");
                OnUndoPressed?.Invoke();
                break;
            case HOTKEY_EXIT:
                Logger.Log("Hotkey pressed: Exit");
                OnExitPressed?.Invoke();
                break;
            case HOTKEY_RELOAD:
                Logger.Log("Hotkey pressed: Reload Config");
                OnReloadConfigPressed?.Invoke();
                break;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        foreach (var id in _registeredHotkeys)
        {
            UnregisterHotKey(IntPtr.Zero, id);
        }
        _registeredHotkeys.Clear();

        GC.SuppressFinalize(this);
    }
}