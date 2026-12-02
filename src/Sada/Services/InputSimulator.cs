using System.Runtime.InteropServices;
using Sada.Models;
using static Sada.Services.NativeMethods;

namespace Sada.Services;

/// <summary>Sends key presses to the foreground window with SendInput.</summary>
public static class InputSimulator
{
    private static readonly HashSet<int> ExtendedKeys = new()
    {
        0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, // PgUp PgDn End Home arrows
        0x2C, 0x2D, 0x2E,                               // PrtSc Insert Delete
        0x5B, 0x5C, 0x5D,                               // LWin RWin Apps
        0x6F, 0x90, 0xA3, 0xA5,                         // Num / , NumLock, RCtrl, RAlt
        0xA6, 0xA7, 0xA8, 0xA9, 0xAA, 0xAB, 0xAC,       // browser keys
        0xAD, 0xAE, 0xAF, 0xB0, 0xB1, 0xB2, 0xB3,       // volume / media
    };

    private static INPUT Key(int vk, bool up)
    {
        uint flags = up ? KEYEVENTF_KEYUP : 0;
        if (ExtendedKeys.Contains(vk)) flags |= KEYEVENTF_EXTENDEDKEY;
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = (ushort)vk,
                    wScan = (ushort)MapVirtualKey((uint)vk, 0),
                    dwFlags = flags,
                }
            }
        };
    }

    public static void SendCombo(HotkeyCombo combo)
    {
        var mods = new List<int>();
        if (combo.Modifiers.HasFlag(HotkeyModifiers.Win)) mods.Add(0x5B);
        if (combo.Modifiers.HasFlag(HotkeyModifiers.Control)) mods.Add(0x11);
        if (combo.Modifiers.HasFlag(HotkeyModifiers.Alt)) mods.Add(0x12);
        if (combo.Modifiers.HasFlag(HotkeyModifiers.Shift)) mods.Add(0x10);

        var inputs = new List<INPUT>();
        foreach (var m in mods) inputs.Add(Key(m, false));
        inputs.Add(Key(combo.Key, false));
        inputs.Add(Key(combo.Key, true));
        for (int i = mods.Count - 1; i >= 0; i--) inputs.Add(Key(mods[i], true));
        Send(inputs);
    }

    public static void TapKey(int vk) => Send(new List<INPUT> { Key(vk, false), Key(vk, true) });

    private static void Send(List<INPUT> inputs)
    {
        var arr = inputs.ToArray();
        uint sent = SendInput((uint)arr.Length, arr, Marshal.SizeOf<INPUT>());
        if (sent != arr.Length)
            Log.Warn($"SendInput sent {sent}/{arr.Length} events (error {Marshal.GetLastWin32Error()}). " +
                     "The target window may be running as administrator.");
    }

    /// <summary>
    /// Waits (max ~1.5 s) until the user physically releases Win/Ctrl/Alt/Shift. Without this a
    /// simulated shortcut fired from a hotkey would be merged with the keys still being held.
    /// </summary>
    public static async Task WaitForModifiersReleasedAsync()
    {
        int[] keys = { 0x5B, 0x5C, 0x10, 0x11, 0x12 };
        for (int i = 0; i < 30; i++)
        {
            if (keys.All(k => (GetAsyncKeyState(k) & 0x8000) == 0)) return;
            await Task.Delay(50);
        }
    }
}
