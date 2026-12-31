using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace EasyCapture;

// 단축키 문자열("Ctrl+Alt+1") <-> Win32 RegisterHotKey 값 변환
internal readonly struct HotkeySpec
{
    public uint Modifiers { get; init; }
    public uint VirtualKey { get; init; }
    public bool IsEmpty => VirtualKey == 0;

    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_WIN = 0x0008;
    public const uint MOD_NOREPEAT = 0x4000;
}

internal static class HotkeyText
{
    public static bool TryParse(string? text, out HotkeySpec spec)
    {
        spec = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        uint mods = 0;
        Keys key = Keys.None;
        foreach (string raw in text.Split('+'))
        {
            string part = raw.Trim();
            if (part.Length == 0) continue;
            switch (part.ToLowerInvariant())
            {
                case "ctrl":
                case "control": mods |= HotkeySpec.MOD_CONTROL; break;
                case "alt": mods |= HotkeySpec.MOD_ALT; break;
                case "shift": mods |= HotkeySpec.MOD_SHIFT; break;
                case "win":
                case "windows": mods |= HotkeySpec.MOD_WIN; break;
                default:
                    if (!TryParseKey(part, out key)) return false;
                    break;
            }
        }
        // PrintScreen은 수정자 없이 단독으로 허용한다 (기본 캡처 키).
        if (key == Keys.None || (mods == 0 && key != Keys.PrintScreen)) return false;
        spec = new HotkeySpec { Modifiers = mods, VirtualKey = (uint)key };
        return true;
    }

    private static bool TryParseKey(string part, out Keys key)
    {
        key = Keys.None;
        if (part.Length == 1 && char.IsDigit(part[0]))
        {
            key = Keys.D0 + (part[0] - '0');
            return true;
        }
        if (part.Length == 1 && char.IsLetter(part[0]))
        {
            key = (Keys)Enum.Parse(typeof(Keys), part.ToUpperInvariant());
            return true;
        }
        // F1~F24, PrintScreen, Insert 등 Keys 이름 그대로
        if (Enum.TryParse(part, ignoreCase: true, out Keys parsed)
            && parsed != Keys.None
            && !IsModifierKey(parsed))
        {
            key = parsed;
            return true;
        }
        return false;
    }

    public static bool IsModifierKey(Keys key) => key is
        Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
        or Keys.Menu or Keys.LMenu or Keys.RMenu
        or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey
        or Keys.LWin or Keys.RWin
        or Keys.Control or Keys.Alt or Keys.Shift;

    // 설정 화면에서 누른 키 조합을 문자열로 만든다. 조합이 완성 안 됐으면 null.
    public static string? FromKeyEvent(KeyEventArgs e)
    {
        Keys key = e.KeyCode;
        if (IsModifierKey(key) || key == Keys.None) return null;
        var parts = new List<string>();
        if (e.Control) parts.Add("Ctrl");
        if (e.Alt) parts.Add("Alt");
        if (e.Shift) parts.Add("Shift");
        // PrintScreen만 수정자 없이 단독 허용, 그 외 수정자 없는 단축키는 허용하지 않음
        if (parts.Count == 0 && key != Keys.PrintScreen) return null;
        parts.Add(KeyDisplayName(key));
        return string.Join("+", parts);
    }

    public static string KeyDisplayName(Keys key)
    {
        if (key >= Keys.D0 && key <= Keys.D9)
            return ((int)key - (int)Keys.D0).ToString();
        return key.ToString();
    }

    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        if (!TryParse(text, out var spec)) return text.Trim();
        var parts = new List<string>();
        if ((spec.Modifiers & HotkeySpec.MOD_CONTROL) != 0) parts.Add("Ctrl");
        if ((spec.Modifiers & HotkeySpec.MOD_ALT) != 0) parts.Add("Alt");
        if ((spec.Modifiers & HotkeySpec.MOD_SHIFT) != 0) parts.Add("Shift");
        if ((spec.Modifiers & HotkeySpec.MOD_WIN) != 0) parts.Add("Win");
        parts.Add(KeyDisplayName((Keys)spec.VirtualKey));
        return string.Join("+", parts);
    }
}
