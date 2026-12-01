using System;
using System.Windows.Input;

namespace GammaDeck;

/// <summary>Hotkey text format: "Ctrl+Alt+1", "Shift+F9", "Win+NumPad5".</summary>
internal static class Hotkey
{
    private const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8;

    public static bool TryParse(string? text, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return false;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl": modifiers |= MOD_CONTROL; break;
                case "alt": modifiers |= MOD_ALT; break;
                case "shift": modifiers |= MOD_SHIFT; break;
                case "win": modifiers |= MOD_WIN; break;
                default: return false;
            }
        }

        string last = parts[^1];
        Key key;
        if (last.Length == 1 && char.IsDigit(last[0])) key = Key.D0 + (last[0] - '0');
        else if (!Enum.TryParse(last, true, out key)) return false;

        virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        return virtualKey != 0;
    }

    public static string Format(ModifierKeys modifiers, Key key)
    {
        string s = "";
        if (modifiers.HasFlag(ModifierKeys.Control)) s += "Ctrl+";
        if (modifiers.HasFlag(ModifierKeys.Alt)) s += "Alt+";
        if (modifiers.HasFlag(ModifierKeys.Shift)) s += "Shift+";
        if (modifiers.HasFlag(ModifierKeys.Windows)) s += "Win+";
        return s + (key >= Key.D0 && key <= Key.D9 ? ((char)('0' + (key - Key.D0))).ToString() : key.ToString());
    }
}
