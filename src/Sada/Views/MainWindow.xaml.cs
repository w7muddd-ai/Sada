using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Sada.Localization;
using Sada.Services;

namespace Sada.Views;

public partial class MainWindow : SadaWindow
{
    private readonly Dictionary<string, FrameworkElement> _pages = new();
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(2.6) };
    private bool _syncingCombo;
    private bool _trayHintShown;

    public MainWindow()
    {
        InitializeComponent();
        var state = AppState.Current;

        Width = Math.Max(MinWidth, state.Settings.WindowWidth);
        Height = Math.Max(MinHeight, state.Settings.WindowHeight);

        ProfileCombo.ItemsSource = state.Profiles;
        SyncProfileCombo();
        state.ProfileActivated += SyncProfileCombo;
        state.Hotkeys.Changed += UpdateHotkeyState;
        Loc.I.LanguageChanged += UpdateHotkeyState;
        state.Settings.PropertyChanged += (_, _) => UpdateHotkeyState();

        Notifier.Toast += ShowToast;
        _toastTimer.Tick += (_, _) => HideToast();

        IsVisibleChanged += (_, _) => state.Hotkeys.SetWindowVisible(IsVisible);
        StateChanged += OnStateChanged;
        SizeChanged += (_, _) =>
        {
            if (WindowState == WindowState.Normal)
            {
                state.Settings.WindowWidth = Math.Round(ActualWidth);
                state.Settings.WindowHeight = Math.Round(ActualHeight);
            }
        };

        NavDashboard.IsChecked = true;
        UpdateHotkeyState();
    }

    // ───────────── navigation ─────────────

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (PageHost == null) return;
        string key = sender == NavHotkeys ? "hotkeys"
                   : sender == NavMixer ? "mixer"
                   : sender == NavProfiles ? "profiles"
                   : sender == NavSettings ? "settings"
                   : "dashboard";
        Navigate(key);
    }

    public void Navigate(string key)
    {
        if (!_pages.TryGetValue(key, out var page))
        {
            page = key switch
            {
                "hotkeys" => new HotkeysPage(),
                "mixer" => new MixerPage(),
                "profiles" => new ProfilesPage(),
                "settings" => new SettingsPage(),
                _ => new DashboardPage(),
            };
            _pages[key] = page;
        }

        if (ReferenceEquals(PageHost.Content, page)) return;
        PageHost.Content = page;

        // smooth page transition: fade + slide up
        var shift = new TranslateTransform(0, 14);
        page.RenderTransform = shift;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
    }

    public void NavigateToProfiles() => NavProfiles.IsChecked = true;

    // ───────────── profile switcher ─────────────

    private void SyncProfileCombo()
    {
        _syncingCombo = true;
        ProfileCombo.SelectedItem = AppState.Current.ActiveProfile;
        _syncingCombo = false;
    }

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingCombo) return;
        if (ProfileCombo.SelectedItem is Models.Profile p && !ReferenceEquals(p, AppState.Current.ActiveProfile))
        {
            AppState.Current.ActivateProfile(p);
            Notifier.Show(Loc.F("Toast_ProfileActivated", p.Name));
        }
    }

    private void UpdateHotkeyState()
    {
        var s = AppState.Current;
        bool on = s.Settings.HotkeysEnabled && s.Hotkeys.IsActive;
        HotkeyDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, on ? "SuccessBrush" : "MutedBrush");
        HotkeyStateText.Text = Loc.T(on ? "Side_HotkeysOn" : "Side_HotkeysOff");
    }

    // ───────────── tray behaviour ─────────────

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && AppState.Current.Settings.MinimizeToTray)
            Hide();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        var app = App.Current;
        if (!app.IsExiting && AppState.Current.Settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                TrayService.Instance?.Balloon(Loc.T("Toast_StillRunning"), false);
            }
            return;
        }
        base.OnClosing(e);
        if (!app.IsExiting)
        {
            // Closing without tray mode = exit the app.
            Dispatcher.InvokeAsync(app.ExitApp);
        }
    }

    // ───────────── toast ─────────────

    private void ShowToast(string message, bool isError)
    {
        ToastText.Text = message;
        ToastIcon.Text = isError ? "" : "";
        ToastIcon.SetResourceReference(TextBlock.ForegroundProperty, isError ? "WarningBrush" : "AccentBrush");
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Toast.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
        ToastShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HideToast()
    {
        _toastTimer.Stop();
        Toast.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(250)));
        ToastShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(20, TimeSpan.FromMilliseconds(250)));
    }
}
