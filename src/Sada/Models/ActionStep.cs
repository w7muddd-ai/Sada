using System.Text.Json.Serialization;
using Sada.Core;
using Sada.Localization;

namespace Sada.Models;

public enum ActionType
{
    OpenApplication,
    OpenWebsite,
    RunCommand,
    LaunchFile,
    PlayAudio,
    VolumeControl,
    Mute,
    KeyboardShortcut,
    MediaKey,
    Screenshot,
    RunMacro,       // "Execute Multiple Actions": run another button/macro
    SwitchProfile,
    Delay,
}

public enum AudioTarget { SystemOutput, Microphone, Application }
public enum VolumeMode { Set, Increase, Decrease }
public enum MuteMode { Toggle, Mute, Unmute }
public enum MediaKeyKind { PlayPause, Next, Previous, Stop }

/// <summary>
/// One step of a macro. A single class with optional fields keeps storage simple;
/// which fields are used depends on <see cref="Type"/>.
/// </summary>
public sealed class ActionStep : ObservableObject
{
    private ActionType _type;
    private string _target = "";
    private string _arguments = "";
    private AudioTarget _audioTarget;
    private VolumeMode _volumeMode;
    private MuteMode _muteMode;
    private int _value = 50;
    private HotkeyCombo? _keys;
    private MediaKeyKind _mediaKey;
    private int _delayMs;
    private bool _runHidden = true;
    private bool _usePowerShell;
    private string _refId = "";

    public ActionType Type { get => _type; set => Set(ref _type, value); }

    /// <summary>Path / URL / command / process names (comma separated) / audio file — depends on Type.</summary>
    public string Target { get => _target; set => Set(ref _target, value ?? ""); }

    public string Arguments { get => _arguments; set => Set(ref _arguments, value ?? ""); }
    public AudioTarget AudioTarget { get => _audioTarget; set => Set(ref _audioTarget, value); }
    public VolumeMode VolumeMode { get => _volumeMode; set => Set(ref _volumeMode, value); }
    public MuteMode MuteMode { get => _muteMode; set => Set(ref _muteMode, value); }

    /// <summary>Volume % for VolumeControl / PlayAudio, milliseconds for Delay.</summary>
    public int Value { get => _value; set => Set(ref _value, value); }

    public HotkeyCombo? Keys { get => _keys; set => Set(ref _keys, value); }
    public MediaKeyKind MediaKey { get => _mediaKey; set => Set(ref _mediaKey, value); }

    /// <summary>Wait time after this step before the next one runs.</summary>
    public int DelayMs { get => _delayMs; set => Set(ref _delayMs, Math.Max(0, value)); }

    public bool RunHidden { get => _runHidden; set => Set(ref _runHidden, value); }
    public bool UsePowerShell { get => _usePowerShell; set => Set(ref _usePowerShell, value); }

    /// <summary>Referenced macro/button id (RunMacro) or profile id (SwitchProfile).</summary>
    public string RefId { get => _refId; set => Set(ref _refId, value ?? ""); }

    [JsonIgnore] public string Title => Loc.T("Act_" + Type);
    [JsonIgnore] public string Summary => ActionDescriber.Describe(this);
    [JsonIgnore] public string Glyph => ActionDescriber.Glyph(Type);

    protected override void OnChanged(string? name)
    {
        if (name is nameof(Title) or nameof(Summary) or nameof(Glyph)) return;
        OnPropertyChanged(nameof(Summary));
        if (name == nameof(Type))
        {
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Glyph));
        }
    }

    public void RefreshText()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Summary));
    }
}

public static class ActionDescriber
{
    public static string Glyph(ActionType t) => t switch
    {
        ActionType.OpenApplication => "",
        ActionType.OpenWebsite => "",
        ActionType.RunCommand => "",
        ActionType.LaunchFile => "",
        ActionType.PlayAudio => "",
        ActionType.VolumeControl => "",
        ActionType.Mute => "",
        ActionType.KeyboardShortcut => "",
        ActionType.MediaKey => "",
        ActionType.Screenshot => "",
        ActionType.RunMacro => "",
        ActionType.SwitchProfile => "",
        ActionType.Delay => "",
        _ => "",
    };

    public static string Describe(ActionStep s)
    {
        string target = string.IsNullOrWhiteSpace(s.Target) ? "—" : s.Target;
        string audio = s.AudioTarget switch
        {
            AudioTarget.SystemOutput => Loc.T("Aud_SystemOutput"),
            AudioTarget.Microphone => Loc.T("Aud_Microphone"),
            _ => target,
        };
        string text = s.Type switch
        {
            ActionType.OpenApplication or ActionType.LaunchFile or ActionType.OpenWebsite => target,
            ActionType.RunCommand => (s.UsePowerShell ? "PowerShell: " : "CMD: ") + target,
            ActionType.PlayAudio => System.IO.Path.GetFileName(target) + $" ({s.Value}%)",
            ActionType.VolumeControl => s.VolumeMode switch
            {
                VolumeMode.Set => $"{audio} → {s.Value}%",
                VolumeMode.Increase => $"{audio} +{s.Value}%",
                _ => $"{audio} −{s.Value}%",
            },
            ActionType.Mute => $"{audio} · {Loc.T("Mute_" + s.MuteMode)}",
            ActionType.KeyboardShortcut => s.Keys?.ToString() is { Length: > 0 } k ? k : "—",
            ActionType.MediaKey => Loc.T("Media_" + s.MediaKey),
            ActionType.Screenshot => Loc.T("Desc_Screenshot"),
            ActionType.RunMacro => AppState.Current.ActiveProfile?.FindItem(s.RefId)?.Name ?? "—",
            ActionType.SwitchProfile => AppState.Current.Profiles.FirstOrDefault(p => p.Id == s.RefId)?.Name ?? "—",
            ActionType.Delay => $"{s.Value} ms",
            _ => "",
        };
        if (s.DelayMs > 0 && s.Type != ActionType.Delay)
            text += $"  ·  ⏱ {s.DelayMs} ms";
        return text;
    }
}
