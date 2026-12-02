using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using Sada.Core;
using Sada.Localization;
using Sada.Services;

namespace Sada.Views;

public enum ChannelKind { Output, Microphone, App }

/// <summary>One strip in the mixer. Setting Volume / IsMuted changes the real Windows audio.</summary>
public sealed class MixerChannel : ObservableObject
{
    private double _volume;
    private bool _isMuted;
    private double _peak;
    private bool _isPlaying;
    private string _name = "";
    private string _sub = "";
    private bool _fromSystem;
    private DateTime _lastUserChange = DateTime.MinValue;

    public string Key { get; init; } = "";
    public ChannelKind Kind { get; init; }
    public bool IsDevice => Kind != ChannelKind.App;
    public string Glyph { get; init; } = "";
    public ImageSource? Icon { get; set; }
    public bool HasIcon => Icon != null;

    public string Name { get => _name; set => Set(ref _name, value); }
    public string Sub { get => _sub; set => Set(ref _sub, value); }

    /// <summary>Current audio group for app channels (replaced on each refresh).</summary>
    public AppAudioGroup? Group { get; set; }

    public Action<float>? ApplyVolume { get; init; }
    public Action<bool>? ApplyMute { get; init; }

    public double Volume
    {
        get => _volume;
        set
        {
            value = Math.Clamp(Math.Round(value), 0, 100);
            if (!Set(ref _volume, value) || _fromSystem) return;
            _lastUserChange = DateTime.UtcNow;
            ApplyVolume?.Invoke((float)(value / 100.0));
        }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            if (!Set(ref _isMuted, value) || _fromSystem) return;
            _lastUserChange = DateTime.UtcNow;
            ApplyMute?.Invoke(value);
        }
    }

    public double Peak { get => _peak; set => Set(ref _peak, value); }
    public bool IsPlaying { get => _isPlaying; set => Set(ref _isPlaying, value); }

    /// <summary>Update from Windows without writing back (skipped right after the user moved the slider).</summary>
    public void UpdateFromSystem(float volume, bool muted)
    {
        if ((DateTime.UtcNow - _lastUserChange).TotalMilliseconds < 700) return;
        _fromSystem = true;
        Volume = volume * 100.0;
        IsMuted = muted;
        _fromSystem = false;
    }

    public void PushPeak(float p) => Peak = Math.Max(p, _peak * 0.82);
}

/// <summary>
/// Real-time mixer: master output, microphone and every program with an audio session.
/// Polls only while the page is visible (1 s for the session list, ~12 fps for meters).
/// </summary>
public partial class MixerPage : UserControl
{
    private readonly ObservableCollection<MixerChannel> _devices = new();
    private readonly ObservableCollection<MixerChannel> _apps = new();
    private readonly DispatcherTimer _listTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _meterTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(80) };
    private readonly MixerChannel _output;
    private readonly MixerChannel _mic;

    private static AudioService Audio => AppState.Current.Audio;

    public MixerPage()
    {
        InitializeComponent();

        _output = new MixerChannel
        {
            Key = "__out", Kind = ChannelKind.Output, Glyph = "",
            ApplyVolume = v => AudioService.SetEndpointVolume(Audio.Output, v),
            ApplyMute = m => AudioService.SetEndpointMute(Audio.Output, m),
        };
        _mic = new MixerChannel
        {
            Key = "__mic", Kind = ChannelKind.Microphone, Glyph = "",
            ApplyVolume = v => AudioService.SetEndpointVolume(Audio.Microphone, v),
            ApplyMute = m => AudioService.SetEndpointMute(Audio.Microphone, m),
        };
        _devices.Add(_output);
        _devices.Add(_mic);
        Devices.ItemsSource = _devices;
        Apps.ItemsSource = _apps;

        _listTimer.Tick += (_, _) => RefreshAll();
        _meterTimer.Tick += (_, _) => RefreshMeters();
        IsVisibleChanged += (_, _) => SetActive(IsVisible);
        Loc.I.LanguageChanged += () => RefreshAll();
    }

    private void SetActive(bool active)
    {
        if (active)
        {
            RefreshAll();
            _listTimer.Start();
            _meterTimer.Start();
        }
        else
        {
            _listTimer.Stop();
            _meterTimer.Stop();
            foreach (var c in _apps) { c.Group?.Dispose(); c.Group = null; }
            _apps.Clear();
        }
    }

    private void RefreshAll()
    {
        try
        {
            Audio.EnsureDevices();
            RefreshDevice(_output, Audio.Output, Loc.T("Mix_Speakers"));
            RefreshDevice(_mic, Audio.Microphone, Loc.T("Mix_Microphone"));
            RefreshApps();
        }
        catch (Exception ex)
        {
            Log.Error("Mixer refresh", ex);
        }
    }

    private static void RefreshDevice(MixerChannel ch, MMDevice? device, string title)
    {
        ch.Name = title;
        ch.Sub = device == null ? Loc.T("Mix_NoDevice") : AudioService.DeviceName(device);
        ch.UpdateFromSystem(AudioService.GetEndpointVolume(device), AudioService.GetEndpointMute(device));
    }

    private void RefreshApps()
    {
        bool onlyPlaying = AppState.Current.Settings.OnlyPlayingSessions;
        var groups = Audio.GetAppGroups();
        var seen = new HashSet<string>();

        foreach (var g in groups)
        {
            bool playing = g.IsPlaying;
            if (onlyPlaying && !playing) { g.Dispose(); continue; }
            seen.Add(g.Key);

            var ch = _apps.FirstOrDefault(c => c.Key == g.Key);
            if (ch == null)
            {
                MixerChannel? created = null;
                created = new MixerChannel
                {
                    Key = g.Key,
                    Kind = ChannelKind.App,
                    Glyph = g.IsSystemSounds ? "" : "",
                    Icon = g.IsSystemSounds ? null : IconService.FromExe(g.ExePath),
                    ApplyVolume = v => { if (created!.Group != null) created.Group.Volume = v; },
                    ApplyMute = m => { if (created!.Group != null) created.Group.Mute = m; },
                };
                ch = created;
                InsertSorted(ch, g.DisplayName);
            }
            else
            {
                ch.Group?.Dispose();
            }

            ch.Group = g;
            ch.Name = g.DisplayName;
            ch.Sub = g.IsSystemSounds ? "Windows" : g.ProcessName + ".exe";
            ch.IsPlaying = playing;
            ch.UpdateFromSystem(g.Volume, g.Mute);
        }

        foreach (var gone in _apps.Where(c => !seen.Contains(c.Key)).ToList())
        {
            gone.Group?.Dispose();
            _apps.Remove(gone);
        }

        NoApps.Visibility = _apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void InsertSorted(MixerChannel ch, string name)
    {
        int i = 0;
        while (i < _apps.Count && string.Compare(_apps[i].Name, name, StringComparison.CurrentCultureIgnoreCase) < 0
               && _apps[i].Key != "__system") i++;
        _apps.Insert(i, ch);
    }

    private void RefreshMeters()
    {
        try
        {
            _output.PushPeak(AudioService.GetEndpointPeak(Audio.Output));
            _mic.PushPeak(AudioService.GetEndpointPeak(Audio.Microphone));
            foreach (var c in _apps) c.PushPeak(c.Group?.Peak ?? 0);
        }
        catch (Exception ex)
        {
            Log.Warn("Meter: " + ex.Message);
        }
    }

    // ───────────── UI events ─────────────

    private void Mute_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is MixerChannel ch) ch.IsMuted = !ch.IsMuted;
    }

    private void Slider_Wheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is Slider s)
        {
            s.Value = Math.Clamp(s.Value + (e.Delta > 0 ? 2 : -2), s.Minimum, s.Maximum);
            e.Handled = true;
        }
    }

    /// <summary>Wheel scrolls the strip row horizontally, except when the pointer is over a slider.</summary>
    private void Scroller_Wheel(object sender, MouseWheelEventArgs e)
    {
        for (var d = e.OriginalSource as DependencyObject; d != null && d != Scroller;
             d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is Slider) return;
        Scroller.ScrollToHorizontalOffset(Scroller.HorizontalOffset - e.Delta);
        e.Handled = true;
    }

    private void OnlyPlaying_Click(object sender, RoutedEventArgs e) => RefreshAll();
}
