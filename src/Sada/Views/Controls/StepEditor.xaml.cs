using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Sada.Localization;
using Sada.Models;

namespace Sada.Views.Controls;

public sealed record Option<T>(T Value, string Text);

/// <summary>Edits one <see cref="ActionStep"/> (DataContext). Shows only the fields its type needs.</summary>
public partial class StepEditor : UserControl
{
    private ActionStep? _step;

    /// <summary>Id of the item being edited, so it can't call itself through "Run macro".</summary>
    public string? OwnerId { get; set; }

    public StepEditor()
    {
        InitializeComponent();

        TypeCombo.ItemsSource = Enum.GetValues<ActionType>().Select(t => new Option<ActionType>(t, Loc.T("Act_" + t))).ToList();
        AudioTargetCombo.ItemsSource = Enum.GetValues<AudioTarget>().Select(t => new Option<AudioTarget>(t, Loc.T("Aud_" + t))).ToList();
        VolumeModeCombo.ItemsSource = Enum.GetValues<VolumeMode>().Select(t => new Option<VolumeMode>(t, Loc.T("VolMode_" + t))).ToList();
        MuteModeCombo.ItemsSource = Enum.GetValues<MuteMode>().Select(t => new Option<MuteMode>(t, Loc.T("Mute_" + t))).ToList();
        MediaCombo.ItemsSource = Enum.GetValues<MediaKeyKind>().Select(t => new Option<MediaKeyKind>(t, Loc.T("Media_" + t))).ToList();
        ProfileCombo.ItemsSource = AppState.Current.Profiles;

        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => RefreshMacroList();
    }

    private bool _syncingRef;

    private void RefreshMacroList()
    {
        MacroCombo.ItemsSource = AppState.Current.ActiveProfile?.AllItems()
            .Where(i => i.Id != OwnerId)
            .ToList();
        SyncRefCombos();
    }

    /// <summary>RefId is shared by "Run macro" and "Switch profile", so the combos are synced by hand.</summary>
    private void SyncRefCombos()
    {
        _syncingRef = true;
        var id = _step?.RefId;
        MacroCombo.SelectedItem = _step?.Type == ActionType.RunMacro
            ? (MacroCombo.ItemsSource as IEnumerable<ActionItem>)?.FirstOrDefault(i => i.Id == id) : null;
        ProfileCombo.SelectedItem = _step?.Type == ActionType.SwitchProfile
            ? AppState.Current.Profiles.FirstOrDefault(p => p.Id == id) : null;
        _syncingRef = false;
    }

    private bool _syncingSlider;

    private static bool UsesPercent(ActionType t) => t is ActionType.VolumeControl or ActionType.PlayAudio;

    private void SyncSlider()
    {
        if (_step == null || !UsesPercent(_step.Type)) return;
        _syncingSlider = true;
        PercentSlider.Value = Math.Clamp(_step.Value, 0, 100);
        _syncingSlider = false;
    }

    private void PercentSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingSlider || _step == null || !UsesPercent(_step.Type)) return;
        _step.Value = (int)Math.Round(PercentSlider.Value);
    }

    private void RefCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingRef || _step == null) return;
        if (sender == MacroCombo && _step.Type == ActionType.RunMacro && MacroCombo.SelectedItem is ActionItem a)
            _step.RefId = a.Id;
        else if (sender == ProfileCombo && _step.Type == ActionType.SwitchProfile && ProfileCombo.SelectedItem is Profile p)
            _step.RefId = p.Id;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_step != null) _step.PropertyChanged -= OnStepChanged;
        _step = DataContext as ActionStep;
        if (_step != null) _step.PropertyChanged += OnStepChanged;
        Visibility = _step == null ? Visibility.Collapsed : Visibility.Visible;
        UpdateLayoutForType();
    }

    private void OnStepChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_step == null) return;
        if (e.PropertyName == nameof(ActionStep.Value))
        {
            SyncSlider();
            return;
        }
        if (e.PropertyName is nameof(ActionStep.VolumeMode) or nameof(ActionStep.AudioTarget))
        {
            UpdateLayoutForType();
            return;
        }
        if (e.PropertyName != nameof(ActionStep.Type)) return;
        // sensible defaults when switching between "milliseconds" and "percent" meanings of Value
        if (_step.Type == ActionType.Delay && _step.Value <= 100) _step.Value = 1000;
        else if (_step.Type != ActionType.Delay && _step.Value > 100) _step.Value = 50;
        UpdateLayoutForType();
    }

    private void AudioTarget_Changed(object sender, SelectionChangedEventArgs e) => UpdateLayoutForType();

    private static Visibility V(bool b) => b ? Visibility.Visible : Visibility.Collapsed;

    private void UpdateLayoutForType()
    {
        if (_step == null) return;
        var t = _step.Type;
        bool audio = t is ActionType.VolumeControl or ActionType.Mute;
        bool appAudio = audio && _step.AudioTarget == AudioTarget.Application;

        TargetPanel.Visibility = V(t is ActionType.OpenApplication or ActionType.OpenWebsite or ActionType.RunCommand
                                     or ActionType.LaunchFile or ActionType.PlayAudio || appAudio);
        BrowseBtn.Visibility = V(t is ActionType.OpenApplication or ActionType.LaunchFile or ActionType.PlayAudio);
        RunningAppsBtn.Visibility = V(appAudio);
        ArgsPanel.Visibility = V(t == ActionType.OpenApplication);
        CommandPanel.Visibility = V(t == ActionType.RunCommand);
        AudioTargetPanel.Visibility = V(audio);
        VolumeModePanel.Visibility = V(t == ActionType.VolumeControl);
        MuteModePanel.Visibility = V(t == ActionType.Mute);
        PercentPanel.Visibility = V(t is ActionType.VolumeControl or ActionType.PlayAudio);
        KeysPanel.Visibility = V(t == ActionType.KeyboardShortcut);
        MediaPanel.Visibility = V(t == ActionType.MediaKey);
        MacroPanel.Visibility = V(t == ActionType.RunMacro);
        ProfilePanel.Visibility = V(t == ActionType.SwitchProfile);
        DelayValuePanel.Visibility = V(t == ActionType.Delay);
        SyncRefCombos();
        SyncSlider();
        AfterDelayPanel.Visibility = V(t != ActionType.Delay);

        (TargetLabel.Text, TargetHint.Text) = t switch
        {
            ActionType.OpenApplication => (Loc.T("Step_TargetApp"), Loc.T("Step_TargetAppHint")),
            ActionType.OpenWebsite => (Loc.T("Step_TargetUrl"), ""),
            ActionType.RunCommand => (Loc.T("Step_TargetCommand"), Loc.T("Step_TargetCommandHint")),
            ActionType.LaunchFile => (Loc.T("Step_TargetFile"), ""),
            ActionType.PlayAudio => (Loc.T("Step_TargetAudio"), Loc.T("Step_TargetAudioHint")),
            _ => (Loc.T("Step_TargetProcess"), Loc.T("Step_TargetProcessHint")),
        };
        TargetHint.Visibility = V(TargetHint.Text.Length > 0);

        PercentLabel.Text = t == ActionType.PlayAudio ? Loc.T("Step_PlayVolume")
                          : _step.VolumeMode == VolumeMode.Set ? Loc.T("Step_Level") : Loc.T("Step_Amount");
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        if (_step == null) return;
        var filter = _step.Type switch
        {
            ActionType.OpenApplication => Loc.T("Filter_Programs") + "|*.exe;*.lnk;*.bat;*.cmd;*.url|" + Loc.T("Filter_All") + "|*.*",
            ActionType.PlayAudio => Loc.T("Filter_Audio") + "|*.wav;*.mp3;*.wma;*.m4a;*.aac|" + Loc.T("Filter_All") + "|*.*",
            _ => Loc.T("Filter_All") + "|*.*",
        };
        var dlg = new OpenFileDialog { Filter = filter };
        if (dlg.ShowDialog(Window.GetWindow(this)) == true)
            _step.Target = dlg.FileName;
    }

    /// <summary>Shows programs that currently have an audio session, to fill in process names.</summary>
    private void RunningApps_Click(object sender, RoutedEventArgs e)
    {
        if (_step == null) return;
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender };
        var groups = AppState.Current.Audio.GetAppGroups();
        try
        {
            foreach (var g in groups.Where(x => !x.IsSystemSounds))
            {
                var name = g.ProcessName;
                menu.Items.Add(DashboardPage.Mi("", $"{g.DisplayName}  ({name})", () =>
                {
                    var current = _step.Target.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                    if (!current.Contains(name, StringComparer.OrdinalIgnoreCase)) current.Add(name);
                    _step.Target = string.Join(", ", current);
                }));
            }
        }
        finally
        {
            foreach (var g in groups) g.Dispose();
        }
        if (menu.Items.Count == 0)
            menu.Items.Add(DashboardPage.Mi("", Loc.T("Step_NoRunning"), () => { }, enabled: false));
        menu.IsOpen = true;
    }
}
