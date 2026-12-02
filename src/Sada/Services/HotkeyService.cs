using System.Windows;
using System.Windows.Interop;
using Sada.Localization;
using Sada.Models;
using static Sada.Services.NativeMethods;

namespace Sada.Services;

/// <summary>
/// System-wide hotkeys via RegisterHotKey. Windows delivers WM_HOTKEY to our (possibly hidden)
/// main window, so shortcuts keep working while the app sits in the tray. RegisterHotKey only
/// claims the exact combinations the user configured – nothing else is intercepted.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int TestId = 0xBFF0;

    private IntPtr _hwnd;
    private HwndSource? _source;
    private readonly Dictionary<int, ActionItem> _registered = new();
    private int _nextId;
    private bool _suspended;
    private bool _windowVisible = true;

    /// <summary>Raised after every (re)registration so UIs can refresh status labels.</summary>
    public event Action? Changed;

    public bool IsActive => _registered.Count > 0;

    public void Attach(Window window)
    {
        _hwnd = new WindowInteropHelper(window).EnsureHandle();
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);
    }

    public void SetWindowVisible(bool visible)
    {
        if (_windowVisible == visible) return;
        _windowVisible = visible;
        if (!AppState.Current.Settings.HotkeysInBackground) Refresh();
    }

    /// <summary>Temporarily release all hotkeys (while the user records a new shortcut).</summary>
    public void Suspend(bool suspend)
    {
        _suspended = suspend;
        Refresh();
    }

    public void Refresh()
    {
        if (_hwnd == IntPtr.Zero) return;
        UnregisterAll();

        var state = AppState.Current;
        var profile = state.ActiveProfile;
        var items = profile?.AllItems().ToList() ?? new List<ActionItem>();
        foreach (var i in items) i.HotkeyStatus = null;

        bool allowed = !_suspended && state.Settings.HotkeysEnabled
                       && (_windowVisible || state.Settings.HotkeysInBackground);

        if (allowed)
        {
            var taken = new List<HotkeyCombo>();
            foreach (var item in items)
            {
                if (!item.HasHotkey || !item.HotkeyEnabled) continue;
                var combo = item.Hotkey!;
                if (taken.Any(c => c.Matches(combo)))
                {
                    item.HotkeyStatus = Loc.T("Hk_StatusDuplicate");
                    continue;
                }
                int id = ++_nextId;
                if (RegisterHotKey(_hwnd, id, (uint)combo.Modifiers | MOD_NOREPEAT, (uint)combo.Key))
                {
                    _registered[id] = item;
                    taken.Add(combo);
                }
                else
                {
                    item.HotkeyStatus = Loc.T("Hk_StatusInUse");
                    Log.Warn($"RegisterHotKey failed for {combo} ({item.Name})");
                }
            }
        }
        Changed?.Invoke();
    }

    /// <summary>Returns true if Windows / another app has NOT already reserved this combination.</summary>
    public bool IsFreeInSystem(HotkeyCombo combo)
    {
        if (_hwnd == IntPtr.Zero) return true;
        // If we registered it ourselves the test would fail – that case is handled as an internal conflict.
        if (_registered.Values.Any(i => i.Hotkey?.Matches(combo) == true)) return true;
        bool ok = RegisterHotKey(_hwnd, TestId, (uint)combo.Modifiers | MOD_NOREPEAT, (uint)combo.Key);
        if (ok) UnregisterHotKey(_hwnd, TestId);
        return ok;
    }

    private void UnregisterAll()
    {
        foreach (var id in _registered.Keys) UnregisterHotKey(_hwnd, id);
        _registered.Clear();
        _nextId = 0;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (_registered.TryGetValue(id, out var item))
            {
                handled = true;
                _ = AppState.Current.Executor.RunAsync(item, fromHotkey: true);
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        _source?.RemoveHook(WndProc);
    }
}
