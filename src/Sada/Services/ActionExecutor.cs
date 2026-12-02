using System.Diagnostics;
using System.Windows.Media;
using Sada.Localization;
using Sada.Models;

namespace Sada.Services;

/// <summary>Runs the steps of a button / macro in order, with per-step delays.</summary>
public sealed class ActionExecutor
{
    private readonly HashSet<string> _running = new();
    private readonly List<MediaPlayer> _players = new();

    /// <summary>Raised when a step fails (UI shows a toast).</summary>
    public event Action<string>? Error;

    /// <summary>Raised when an item starts running (UI pulses the matching tile).</summary>
    public event Action<ActionItem>? Started;

    public async Task RunAsync(ActionItem item, bool fromHotkey = false, int depth = 0)
    {
        if (depth > 5) return;                    // protects against macros that call each other forever
        if (!_running.Add(item.Id)) return;        // ignore double presses while it is still running
        try
        {
            if (depth == 0) Started?.Invoke(item);
            await RunStepsAsync(item.Steps.ToList(), fromHotkey, depth);
        }
        finally
        {
            _running.Remove(item.Id);
        }
    }

    public async Task RunStepsAsync(IReadOnlyList<ActionStep> steps, bool fromHotkey = false, int depth = 0)
    {
        foreach (var step in steps)
        {
            try
            {
                await ExecuteAsync(step, fromHotkey, depth);
            }
            catch (Exception ex)
            {
                Log.Error($"Step {step.Type} '{step.Target}' failed", ex);
                Error?.Invoke($"{step.Title}: {ex.Message}");
            }
            if (step.DelayMs > 0) await Task.Delay(step.DelayMs);
        }
    }

    private async Task ExecuteAsync(ActionStep s, bool fromHotkey, int depth)
    {
        var audio = AppState.Current.Audio;
        switch (s.Type)
        {
            case ActionType.OpenApplication:
                StartProcess(s.Target, s.Arguments);
                break;

            case ActionType.LaunchFile:
                StartProcess(s.Target, null);
                break;

            case ActionType.OpenWebsite:
            {
                var url = s.Target.Trim();
                if (url.Length == 0) throw new InvalidOperationException(Loc.T("Err_NoTarget"));
                if (!url.Contains("://", StringComparison.Ordinal) && !url.Contains(':')) url = "https://" + url;
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
                break;
            }

            case ActionType.RunCommand:
                RunCommand(s);
                break;

            case ActionType.PlayAudio:
                PlaySound(Expand(s.Target), s.Value);
                break;

            case ActionType.VolumeControl:
                ApplyVolume(audio, s);
                break;

            case ActionType.Mute:
                ApplyMute(audio, s);
                break;

            case ActionType.KeyboardShortcut:
                if (s.Keys is { IsValid: true } keys)
                {
                    if (fromHotkey) await InputSimulator.WaitForModifiersReleasedAsync();
                    InputSimulator.SendCombo(keys);
                }
                break;

            case ActionType.MediaKey:
                InputSimulator.TapKey(s.MediaKey switch
                {
                    MediaKeyKind.Next => 0xB0,
                    MediaKeyKind.Previous => 0xB1,
                    MediaKeyKind.Stop => 0xB2,
                    _ => 0xB3,
                });
                break;

            case ActionType.Screenshot:
            {
                var path = ScreenshotService.CaptureAll();
                Notifier.Show(Loc.F("Toast_Screenshot", Path.GetFileName(path)));
                break;
            }

            case ActionType.RunMacro:
            {
                var target = AppState.Current.ActiveProfile?.FindItem(s.RefId);
                if (target != null) await RunAsync(target, fromHotkey, depth + 1);
                break;
            }

            case ActionType.SwitchProfile:
            {
                var p = AppState.Current.Profiles.FirstOrDefault(x => x.Id == s.RefId);
                if (p != null) AppState.Current.ActivateProfile(p);
                break;
            }

            case ActionType.Delay:
                await Task.Delay(Math.Clamp(s.Value, 0, 600_000));
                break;
        }
    }

    public static string Expand(string path) => Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));

    private static void StartProcess(string target, string? args)
    {
        var path = Expand(target);
        if (path.Length == 0) throw new InvalidOperationException(Loc.T("Err_NoTarget"));

        var psi = new ProcessStartInfo(path) { UseShellExecute = true };
        if (!string.IsNullOrWhiteSpace(args)) psi.Arguments = Environment.ExpandEnvironmentVariables(args);

        // Many programs (OBS, games) need their own folder as the working directory.
        if (File.Exists(path))
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) psi.WorkingDirectory = dir;
        }
        Process.Start(psi)?.Dispose();
    }

    private static void RunCommand(ActionStep s)
    {
        var cmd = s.Target.Trim();
        if (cmd.Length == 0) throw new InvalidOperationException(Loc.T("Err_NoTarget"));

        ProcessStartInfo psi;
        if (s.UsePowerShell)
        {
            psi = new ProcessStartInfo("powershell.exe")
            {
                Arguments = (s.RunHidden ? "-NoProfile -WindowStyle Hidden -Command " : "-NoProfile -NoExit -Command ")
                            + "\"" + cmd.Replace("\"", "\\\"") + "\"",
            };
        }
        else
        {
            psi = new ProcessStartInfo("cmd.exe") { Arguments = (s.RunHidden ? "/c " : "/k ") + cmd };
        }
        psi.UseShellExecute = !s.RunHidden;
        psi.CreateNoWindow = s.RunHidden;
        psi.WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Process.Start(psi)?.Dispose();
    }

    private void PlaySound(string file, int volume)
    {
        if (!File.Exists(file)) throw new FileNotFoundException(Loc.T("Err_FileNotFound"), file);
        var player = new MediaPlayer { Volume = Math.Clamp(volume, 0, 100) / 100.0 };
        _players.Add(player);
        player.MediaEnded += (_, _) => { player.Close(); _players.Remove(player); };
        player.MediaFailed += (_, e) =>
        {
            player.Close();
            _players.Remove(player);
            Error?.Invoke(e.ErrorException?.Message ?? "Audio error");
        };
        player.Open(new Uri(file, UriKind.Absolute));
        player.Play();
    }

    private static float NewLevel(float current, ActionStep s) => s.VolumeMode switch
    {
        VolumeMode.Set => s.Value / 100f,
        VolumeMode.Increase => current + s.Value / 100f,
        _ => current - s.Value / 100f,
    };

    private static void ApplyVolume(AudioService audio, ActionStep s)
    {
        switch (s.AudioTarget)
        {
            case AudioTarget.SystemOutput:
            {
                var d = audio.Output;
                AudioService.SetEndpointVolume(d, NewLevel(AudioService.GetEndpointVolume(d), s));
                break;
            }
            case AudioTarget.Microphone:
            {
                var d = audio.Microphone;
                AudioService.SetEndpointVolume(d, NewLevel(AudioService.GetEndpointVolume(d), s));
                break;
            }
            default:
                if (audio.ForApps(s.Target, g => g.Volume = NewLevel(g.Volume, s)) == 0)
                    Log.Info($"Volume: no running audio session for '{s.Target}'");
                break;
        }
    }

    private static bool NewMute(bool current, MuteMode m) => m switch
    {
        MuteMode.Mute => true,
        MuteMode.Unmute => false,
        _ => !current,
    };

    private static void ApplyMute(AudioService audio, ActionStep s)
    {
        switch (s.AudioTarget)
        {
            case AudioTarget.SystemOutput:
            {
                var d = audio.Output;
                AudioService.SetEndpointMute(d, NewMute(AudioService.GetEndpointMute(d), s.MuteMode));
                break;
            }
            case AudioTarget.Microphone:
            {
                var d = audio.Microphone;
                bool muted = NewMute(AudioService.GetEndpointMute(d), s.MuteMode);
                AudioService.SetEndpointMute(d, muted);
                Notifier.Show(Loc.T(muted ? "Toast_MicMuted" : "Toast_MicLive"));
                break;
            }
            default:
                audio.ForApps(s.Target, g => g.Mute = NewMute(g.Mute, s.MuteMode));
                break;
        }
    }
}
