using System.Runtime.InteropServices;
using System.Windows.Threading;
using Sada.Models;
using static Sada.Services.NativeMethods;

namespace Sada.Services;

/// <summary>
/// Captures one key combination using a temporary low-level keyboard hook (WH_KEYBOARD_LL).
/// The hook is only installed while the user is recording; every key is swallowed during that
/// time so combinations such as Win + Alt + M don't trigger Windows shortcuts or open Start.
/// The hook is removed as soon as all keys are released (or after a safety timeout).
/// </summary>
public sealed class KeyboardRecorder : IDisposable
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly HashSet<int> _down = new();
    private LowLevelKeyboardProc? _proc;
    private IntPtr _hook;
    private bool _done;
    private DispatcherTimer? _safety;

    public event Action<HotkeyCombo>? Completed;
    public event Action? Cancelled;
    public event Action? Cleared;
    public event Action<HotkeyModifiers>? ModifiersChanged;
    public event Action? Stopped;

    public bool IsRunning => _hook != IntPtr.Zero;

    public void Start()
    {
        if (IsRunning) return;
        _done = false;
        _down.Clear();
        _proc = HookProc;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
            throw new InvalidOperationException("SetWindowsHookEx failed: " + Marshal.GetLastWin32Error());

        // Never keep the keyboard captured for long, whatever happens.
        _safety = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _safety.Tick += (_, _) => { if (!_done) Cancelled?.Invoke(); Stop(); };
        _safety.Start();
    }

    public void Stop()
    {
        _safety?.Stop();
        _safety = null;
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
            Stopped?.Invoke();
        }
    }

    private HotkeyModifiers CurrentModifiers()
    {
        var m = HotkeyModifiers.None;
        foreach (var vk in _down)
        {
            switch (vk)
            {
                case 0x5B or 0x5C: m |= HotkeyModifiers.Win; break;
                case 0x10 or 0xA0 or 0xA1: m |= HotkeyModifiers.Shift; break;
                case 0x11 or 0xA2 or 0xA3: m |= HotkeyModifiers.Control; break;
                case 0x12 or 0xA4 or 0xA5: m |= HotkeyModifiers.Alt; break;
            }
        }
        return m;
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0) return CallNextHookEx(_hook, nCode, wParam, lParam);

        var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
        int msg = wParam.ToInt32();
        int vk = (int)data.vkCode;
        bool isDown = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
        bool isUp = msg is WM_KEYUP or WM_SYSKEYUP;

        if (isDown) _down.Add(vk);
        else if (isUp) _down.Remove(vk);

        if (!_done)
        {
            if (isDown && !HotkeyCombo.IsModifierKey(vk))
            {
                var mods = CurrentModifiers();
                _done = true;
                if (vk == 0x1B && mods == HotkeyModifiers.None)
                    _dispatcher.InvokeAsync(() => Cancelled?.Invoke());
                else if (vk == 0x08 && mods == HotkeyModifiers.None)
                    _dispatcher.InvokeAsync(() => Cleared?.Invoke());
                else
                {
                    var combo = HotkeyCombo.Of(mods, vk);
                    _dispatcher.InvokeAsync(() => Completed?.Invoke(combo));
                }
                // Release the keyboard after a short grace period even if a key-up gets lost.
                _dispatcher.InvokeAsync(() =>
                {
                    _safety?.Stop();
                    _safety = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
                    _safety.Tick += (_, _) => Stop();
                    _safety.Start();
                });
            }
            else
            {
                var mods = CurrentModifiers();
                _dispatcher.InvokeAsync(() => ModifiersChanged?.Invoke(mods));
            }
        }

        if (_done && _down.Count == 0)
            _dispatcher.InvokeAsync(Stop);

        return (IntPtr)1; // swallow the key while recording
    }

    public void Dispose() => Stop();
}
