using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Sada.Localization;
using Sada.Services;
using Sada.Views;

namespace Sada;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\Sada.ControlCenter";
    private const string ShowEventName = @"Local\Sada.ControlCenter.Show";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private EventWaitHandle? _showEvent;
    private TrayService? _tray;
    private bool _exiting;

    public static new App Current => (App)System.Windows.Application.Current;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // ── single instance: a second launch just brings the running window to front ──
        _mutex = new Mutex(true, MutexName, out _ownsMutex);
        if (!_ownsMutex)
        {
            try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
            Shutdown();
            return;
        }
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        ThreadPool.RegisterWaitForSingleObject(_showEvent,
            (_, _) => Dispatcher.InvokeAsync(ShowMain), null, Timeout.Infinite, false);

        // ── never crash silently ──
        DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += (_, ev) => Log.Error("Unhandled", ev.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, ev) => { Log.Error("Unobserved task", ev.Exception); ev.SetObserved(); };

        var state = AppState.Current;
        try
        {
            state.Initialize();
        }
        catch (Exception ex)
        {
            Log.Error("Startup failed", ex);
            System.Windows.MessageBox.Show("Sada could not start:\n\n" + ex.Message, "Sada",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        ThemeManager.Apply(state.Settings.Theme);
        Log.Info($"Started v{UpdateService.CurrentVersion} ({state.Profiles.Count} profiles)");

        var main = new MainWindow();
        MainWindow = main;
        state.Hotkeys.Attach(main);

        _tray = new TrayService(ShowMain, ExitApp);
        _tray.UpdateTooltip(state.ActiveProfile?.Name ?? "");

        bool startHidden = e.Args.Contains("--minimized", StringComparer.OrdinalIgnoreCase) && state.Settings.StartMinimized;
        if (startHidden)
            state.Hotkeys.SetWindowVisible(false);
        else
            main.Show();

        state.Hotkeys.Refresh();
    }

    public void ShowMain()
    {
        var w = MainWindow;
        if (w == null) return;
        w.Show();
        if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
        w.Activate();
        w.Topmost = true;   // reliably bring to front from the tray
        w.Topmost = false;
        w.Focus();
    }

    public bool IsExiting => _exiting;

    public void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        var state = AppState.Current;
        try { state.FlushSaves(); } catch (Exception ex) { Log.Error("Final save", ex); }
        try { state.Hotkeys.Dispose(); } catch { }
        try { state.Audio?.Dispose(); } catch { }
        _tray?.Dispose();
        _tray = null;
        Shutdown();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        try { AppState.Current.FlushSaves(); } catch { }
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { AppState.Current.FlushSaves(); } catch { }
        _tray?.Dispose();
        if (_ownsMutex) { try { _mutex?.ReleaseMutex(); } catch { } }
        _mutex?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("UI exception", e.Exception);
        Notifier.Show(Loc.T("Err_Unexpected") + " " + e.Exception.Message, true);
        e.Handled = true;
    }
}
