using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using Sada.Localization;
using Sada.Models;
using Sada.Services;

namespace Sada.Views.Controls;

/// <summary>
/// "Record Shortcut" field: press Record, then the key combination. Esc cancels, Backspace clears.
/// Uses a temporary low-level hook so that Win-key combinations can be captured safely.
/// </summary>
public partial class HotkeyBox : UserControl
{
    public static readonly DependencyProperty ComboProperty = DependencyProperty.Register(
        nameof(Combo), typeof(HotkeyCombo), typeof(HotkeyBox),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((HotkeyBox)d).Render()));

    /// <summary>When true (global hotkeys) a plain letter without modifier is rejected.</summary>
    public static readonly DependencyProperty RequireModifierProperty = DependencyProperty.Register(
        nameof(RequireModifier), typeof(bool), typeof(HotkeyBox), new PropertyMetadata(true));

    public HotkeyCombo? Combo
    {
        get => (HotkeyCombo?)GetValue(ComboProperty);
        set => SetValue(ComboProperty, value);
    }

    public bool RequireModifier
    {
        get => (bool)GetValue(RequireModifierProperty);
        set => SetValue(RequireModifierProperty, value);
    }

    /// <summary>Raised after the user recorded (or cleared) a combination.</summary>
    public event Action<HotkeyCombo?>? ComboChanged;

    /// <summary>Raised when a combination was rejected (message for the user).</summary>
    public event Action<string>? Rejected;

    private KeyboardRecorder? _recorder;

    public HotkeyBox()
    {
        InitializeComponent();
        Unloaded += (_, _) => StopRecording();
        Render();
    }

    private void Render()
    {
        if (_recorder?.IsRunning == true) return;
        var text = Combo?.ToString() ?? "";
        ComboText.Text = text;
        Placeholder.Visibility = text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearBtn.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Record_Click(object sender, RoutedEventArgs e)
    {
        if (_recorder?.IsRunning == true) { StopRecording(); Render(); return; }
        StartRecording();
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        Combo = null;
        ComboChanged?.Invoke(null);
    }

    private void StartRecording()
    {
        AppState.Current.Hotkeys.Suspend(true);
        _recorder = new KeyboardRecorder();
        _recorder.ModifiersChanged += m =>
        {
            ComboText.Text = m == HotkeyModifiers.None ? "" : HotkeyCombo.ModifiersText(m) + " + …";
            Placeholder.Visibility = ComboText.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        };
        _recorder.Completed += OnCompleted;
        _recorder.Cancelled += () => { SetRecordingUi(false); Render(); };
        _recorder.Cleared += () => { SetRecordingUi(false); Combo = null; ComboChanged?.Invoke(null); };
        _recorder.Stopped += () =>
        {
            SetRecordingUi(false);
            AppState.Current.Hotkeys.Suspend(false);
            Render();
        };

        try
        {
            _recorder.Start();
        }
        catch (Exception ex)
        {
            Log.Error("Keyboard hook", ex);
            AppState.Current.Hotkeys.Suspend(false);
            Rejected?.Invoke(ex.Message);
            return;
        }
        ComboText.Text = "";
        Placeholder.Text = Loc.T("Hk_PressKeys");
        Placeholder.Visibility = Visibility.Visible;
        SetRecordingUi(true);
    }

    private void OnCompleted(HotkeyCombo combo)
    {
        SetRecordingUi(false);
        if (RequireModifier && combo.Modifiers == HotkeyModifiers.None && !HotkeyCombo.AllowedWithoutModifier(combo.Key))
        {
            Rejected?.Invoke(Loc.T("Hk_NeedModifier"));
            Render();
            return;
        }
        if (RequireModifier && combo.Modifiers == HotkeyModifiers.Shift && !HotkeyCombo.AllowedWithoutModifier(combo.Key))
        {
            Rejected?.Invoke(Loc.T("Hk_NeedModifier"));
            Render();
            return;
        }
        Combo = combo;
        ComboChanged?.Invoke(combo);
    }

    private void StopRecording()
    {
        if (_recorder == null) return;
        _recorder.Dispose();
        _recorder = null;
        SetRecordingUi(false);
    }

    private void SetRecordingUi(bool on)
    {
        RecordText.Text = Loc.T(on ? "Hk_Stop" : "Hk_Record");
        Box.SetResourceReference(Border.BorderBrushProperty, on ? "AccentBrush" : "LineBrush");
        if (!on) Placeholder.Text = Loc.T("Hk_None");
        if (on)
        {
            var anim = new DoubleAnimation(1, 0.2, TimeSpan.FromMilliseconds(550)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
            RecDot.BeginAnimation(OpacityProperty, anim);
        }
        else
        {
            RecDot.BeginAnimation(OpacityProperty, null);
            RecDot.Opacity = 1;
        }
    }
}
