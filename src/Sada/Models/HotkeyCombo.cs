using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using System.Windows.Input;

namespace Sada.Models;

/// <summary>Values match the Win32 MOD_* flags used by RegisterHotKey.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 0x1,
    Control = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>A keyboard shortcut: modifier flags + one Win32 virtual-key code.</summary>
public sealed class HotkeyCombo
{
    public HotkeyModifiers Modifiers { get; set; }
    public int Key { get; set; }

    [JsonIgnore] public bool IsValid => Key != 0;

    public bool Matches(HotkeyCombo? other)
        => other is not null && other.Modifiers == Modifiers && other.Key == Key;

    public HotkeyCombo Clone() => new() { Modifiers = Modifiers, Key = Key };

    public static HotkeyCombo Of(HotkeyModifiers mods, int vk) => new() { Modifiers = mods, Key = vk };

    public override string ToString()
    {
        if (!IsValid) return "";
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        parts.Add(KeyName(Key));
        return string.Join(" + ", parts);
    }

    public static string ModifiersText(HotkeyModifiers m)
    {
        var parts = new List<string>();
        if (m.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        if (m.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (m.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (m.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        return string.Join(" + ", parts);
    }

    public static bool IsModifierKey(int vk) => vk is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C
        or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5;

    /// <summary>Keys that are safe to use as a hotkey without any modifier (they don't type text).</summary>
    public static bool AllowedWithoutModifier(int vk) =>
        (vk >= 0x70 && vk <= 0x87)            // F1..F24
        || vk is 0x13 or 0x91 or 0x2C        // Pause, Scroll Lock, Print Screen
        || (vk >= 0xA6 && vk <= 0xB7);       // browser / volume / media keys

    public static string KeyName(int vk)
    {
        switch (vk)
        {
            case 0x08: return "Backspace";
            case 0x09: return "Tab";
            case 0x0D: return "Enter";
            case 0x13: return "Pause";
            case 0x14: return "CapsLock";
            case 0x1B: return "Esc";
            case 0x20: return "Space";
            case 0x21: return "PgUp";
            case 0x22: return "PgDn";
            case 0x23: return "End";
            case 0x24: return "Home";
            case 0x25: return "←";
            case 0x26: return "↑";
            case 0x27: return "→";
            case 0x28: return "↓";
            case 0x2C: return "PrtSc";
            case 0x2D: return "Insert";
            case 0x2E: return "Delete";
            case 0x5D: return "Menu";
            case 0x6A: return "Num *";
            case 0x6B: return "Num +";
            case 0x6D: return "Num -";
            case 0x6E: return "Num .";
            case 0x6F: return "Num /";
            case 0x90: return "NumLock";
            case 0x91: return "ScrollLock";
            case 0xAD: return "Vol Mute";
            case 0xAE: return "Vol Down";
            case 0xAF: return "Vol Up";
            case 0xB0: return "Next Track";
            case 0xB1: return "Prev Track";
            case 0xB2: return "Stop";
            case 0xB3: return "Play/Pause";
        }
        if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
        if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
        if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);

        // OEM keys (; = , - . / ` [ \ ] ') — ask Windows which character they produce
        uint ch = MapVirtualKey((uint)vk, 2 /* MAPVK_VK_TO_CHAR */) & 0x7FFF;
        if (ch > 32) return ((char)ch).ToString().ToUpperInvariant();

        var key = KeyInterop.KeyFromVirtualKey(vk);
        return key == System.Windows.Input.Key.None ? $"VK {vk}" : key.ToString();
    }

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);
}
