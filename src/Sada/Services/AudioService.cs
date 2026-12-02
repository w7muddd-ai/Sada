using System.Diagnostics;
using NAudio.CoreAudioApi;

namespace Sada.Services;

/// <summary>
/// One application in the mixer. Several WASAPI sessions of the same program
/// (e.g. Chrome tabs) are grouped and controlled together.
/// </summary>
public sealed class AppAudioGroup : IDisposable
{
    public string Key { get; init; } = "";
    public string ProcessName { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string? ExePath { get; init; }
    public bool IsSystemSounds { get; init; }
    public List<AudioSessionControl> Sessions { get; } = new();

    public bool IsPlaying
    {
        get
        {
            try { return Sessions.Any(s => s.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive); }
            catch { return false; }
        }
    }

    public float Volume
    {
        get { try { return Sessions.Count > 0 ? Sessions[0].SimpleAudioVolume.Volume : 0f; } catch { return 0f; } }
        set
        {
            float v = Math.Clamp(value, 0f, 1f);
            foreach (var s in Sessions)
                try { s.SimpleAudioVolume.Volume = v; } catch { /* session went away */ }
        }
    }

    public bool Mute
    {
        get { try { return Sessions.Count > 0 && Sessions[0].SimpleAudioVolume.Mute; } catch { return false; } }
        set
        {
            foreach (var s in Sessions)
                try { s.SimpleAudioVolume.Mute = value; } catch { }
        }
    }

    public float Peak
    {
        get
        {
            float max = 0;
            foreach (var s in Sessions)
                try { max = Math.Max(max, s.AudioMeterInformation.MasterPeakValue); } catch { }
            return max;
        }
    }

    public void Dispose()
    {
        foreach (var s in Sessions)
            try { s.Dispose(); } catch { }
        Sessions.Clear();
    }
}

/// <summary>
/// Real audio control through the Windows Core Audio APIs (WASAPI: IMMDeviceEnumerator,
/// IAudioEndpointVolume, IAudioSessionManager2, ISimpleAudioVolume), accessed via NAudio's wrappers.
/// All calls are made from the UI (STA) thread.
/// </summary>
public sealed class AudioService : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private MMDevice? _output;
    private MMDevice? _mic;
    private DateTime _lastDeviceCheck = DateTime.MinValue;
    private readonly Dictionary<uint, (string name, string display, string? path)> _processCache = new();

    public MMDevice? Output { get { EnsureDevices(); return _output; } }
    public MMDevice? Microphone { get { EnsureDevices(); return _mic; } }

    /// <summary>Re-reads the default devices at most once per second (cheap, handles device switches).</summary>
    public void EnsureDevices(bool force = false)
    {
        if (!force && (DateTime.UtcNow - _lastDeviceCheck).TotalMilliseconds < 1000) return;
        _lastDeviceCheck = DateTime.UtcNow;
        _output = Swap(_output, () => _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia));
        _mic = Swap(_mic, () =>
        {
            try { return _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications); }
            catch { return _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console); }
        });
    }

    private static MMDevice? Swap(MMDevice? current, Func<MMDevice> getDefault)
    {
        MMDevice? fresh;
        try { fresh = getDefault(); }
        catch
        {
            // no device of this kind is present
            try { current?.Dispose(); } catch { }
            return null;
        }
        if (current != null)
        {
            bool same;
            try { same = current.ID == fresh.ID; } catch { same = false; }
            if (same)
            {
                try { fresh.Dispose(); } catch { }
                return current;
            }
            try { current.Dispose(); } catch { }
        }
        return fresh;
    }

    // ───────────── endpoint (speakers / microphone) ─────────────

    public static string DeviceName(MMDevice? d)
    {
        try { return d?.FriendlyName ?? ""; } catch { return ""; }
    }

    public static float GetEndpointVolume(MMDevice? d)
    {
        try { return d?.AudioEndpointVolume.MasterVolumeLevelScalar ?? 0f; } catch { return 0f; }
    }

    public static void SetEndpointVolume(MMDevice? d, float v)
    {
        try { if (d != null) d.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(v, 0f, 1f); }
        catch (Exception ex) { Log.Error("SetEndpointVolume", ex); }
    }

    public static bool GetEndpointMute(MMDevice? d)
    {
        try { return d?.AudioEndpointVolume.Mute ?? false; } catch { return false; }
    }

    public static void SetEndpointMute(MMDevice? d, bool mute)
    {
        try { if (d != null) d.AudioEndpointVolume.Mute = mute; }
        catch (Exception ex) { Log.Error("SetEndpointMute", ex); }
    }

    public static float GetEndpointPeak(MMDevice? d)
    {
        try { return d?.AudioMeterInformation.MasterPeakValue ?? 0f; } catch { return 0f; }
    }

    // ───────────── per-application sessions ─────────────

    /// <summary>
    /// Enumerates audio sessions on the default output device, grouped per program.
    /// The caller owns the returned groups and must dispose them.
    /// </summary>
    public List<AppAudioGroup> GetAppGroups()
    {
        var result = new Dictionary<string, AppAudioGroup>(StringComparer.OrdinalIgnoreCase);
        var device = Output;
        if (device == null) return new List<AppAudioGroup>();

        try
        {
            var manager = device.AudioSessionManager;
            manager.RefreshSessions();
            var sessions = manager.Sessions;
            for (int i = 0; i < sessions.Count; i++)
            {
                AudioSessionControl s = sessions[i];
                try
                {
                    if (s.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateExpired)
                    {
                        s.Dispose();
                        continue;
                    }

                    if (s.IsSystemSoundsSession)
                    {
                        if (!result.TryGetValue("__system", out var sys))
                        {
                            sys = new AppAudioGroup
                            {
                                Key = "__system",
                                ProcessName = "system",
                                DisplayName = Localization.Loc.T("Mix_SystemSounds"),
                                IsSystemSounds = true,
                            };
                            result["__system"] = sys;
                        }
                        sys.Sessions.Add(s);
                        continue;
                    }

                    uint pid = s.GetProcessID;
                    var (name, display, path) = DescribeProcess(pid, s.DisplayName);
                    if (string.IsNullOrEmpty(name))
                    {
                        s.Dispose();
                        continue; // process already exited
                    }

                    if (!result.TryGetValue(name, out var g))
                    {
                        g = new AppAudioGroup { Key = name, ProcessName = name, DisplayName = display, ExePath = path };
                        result[name] = g;
                    }
                    g.Sessions.Add(s);
                }
                catch (Exception ex)
                {
                    Log.Warn("Audio session skipped: " + ex.Message);
                    try { s.Dispose(); } catch { }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("GetAppGroups", ex);
        }

        return result.Values
            .OrderBy(g => g.IsSystemSounds ? 1 : 0)
            .ThenBy(g => g.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private (string name, string display, string? path) DescribeProcess(uint pid, string? sessionName)
    {
        if (_processCache.TryGetValue(pid, out var cached))
        {
            // PIDs get reused – make sure the cached process still exists with the same name
            try
            {
                using var check = Process.GetProcessById((int)pid);
                if (string.Equals(check.ProcessName, cached.name, StringComparison.OrdinalIgnoreCase))
                    return cached;
            }
            catch { }
            _processCache.Remove(pid);
        }

        try
        {
            using var p = Process.GetProcessById((int)pid);
            string name = p.ProcessName;
            string? path = NativeMethods.GetProcessPath(pid);
            string display = name;
            if (path != null)
            {
                try
                {
                    var info = FileVersionInfo.GetVersionInfo(path);
                    if (!string.IsNullOrWhiteSpace(info.FileDescription)) display = info.FileDescription!.Trim();
                }
                catch { }
            }
            if (!string.IsNullOrWhiteSpace(sessionName) && !sessionName.StartsWith("@", StringComparison.Ordinal))
                display = sessionName!;
            var entry = (name, display, path);
            _processCache[pid] = entry;
            return entry;
        }
        catch
        {
            return ("", "", null);
        }
    }

    /// <summary>Runs an operation on every program whose process name is in the list (e.g. "discord, spotify").</summary>
    public int ForApps(string processNames, Action<AppAudioGroup> action)
    {
        var wanted = processNames.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(n => n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n[..^4] : n)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        var groups = GetAppGroups();
        try
        {
            foreach (var g in groups)
            {
                if (wanted.Contains(g.ProcessName) || wanted.Contains(g.DisplayName))
                {
                    action(g);
                    count++;
                }
            }
        }
        finally
        {
            foreach (var g in groups) g.Dispose();
        }
        return count;
    }

    public void Dispose()
    {
        try { _output?.Dispose(); } catch { }
        try { _mic?.Dispose(); } catch { }
        try { _enumerator.Dispose(); } catch { }
    }
}
