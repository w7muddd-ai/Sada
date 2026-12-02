using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using Sada.Core;
using Sada.Localization;
using Sada.Models;
using Sada.Services;

namespace Sada;

/// <summary>
/// Application-wide state: settings, profiles, active profile and the shared services.
/// Changes are written to SQLite through a short debounce so rapid edits (slider drags,
/// drag &amp; drop) don't hit the disk on every event, and everything is flushed on exit.
/// </summary>
public sealed class AppState : ObservableObject
{
    public static AppState Current { get; } = new();

    public static string DataDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sada");

    private readonly HashSet<Profile> _dirty = new();
    private bool _settingsDirty;
    private DispatcherTimer? _saveTimer;
    private Profile? _activeProfile;

    public Database Db { get; private set; } = null!;
    public AppSettings Settings { get; private set; } = new();
    public ObservableCollection<Profile> Profiles { get; } = new();
    public AudioService Audio { get; private set; } = null!;
    public HotkeyService Hotkeys { get; } = new();
    public ActionExecutor Executor { get; } = new();

    public Profile? ActiveProfile
    {
        get => _activeProfile;
        private set => Set(ref _activeProfile, value);
    }

    /// <summary>Dashboard tile edge length in DIPs, from the "icon size" setting.</summary>
    public double TileSize => Settings.IconSize switch { 0 => 96, 2 => 148, _ => 120 };

    /// <summary>Raised when buttons / hotkeys of the active profile changed (pages refresh lists).</summary>
    public event Action? ItemsChanged;
    public event Action? ProfileActivated;

    public void Initialize()
    {
        Directory.CreateDirectory(DataDir);
        Db = new Database(Path.Combine(DataDir, "sada.db"));
        Audio = new AudioService();

        var json = Db.GetSetting("app");
        if (json != null)
        {
            try { Settings = Json.Deserialize<AppSettings>(json) ?? new AppSettings(); }
            catch (Exception ex) { Log.Error("Settings corrupt, using defaults", ex); Settings = new AppSettings(); }
        }
        else
        {
            // First run: pick the language from Windows
            Settings.Language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar" ? "ar" : "en";
        }
        Loc.I.SetLanguage(Settings.Language);

        foreach (var pj in Db.LoadProfileJson())
        {
            try
            {
                var p = Json.Deserialize<Profile>(pj);
                if (p != null) Profiles.Add(p);
            }
            catch (Exception ex) { Log.Error("Skipping unreadable profile", ex); }
        }

        if (Profiles.Count == 0)
        {
            foreach (var p in DefaultData.Create()) Profiles.Add(p);
            SaveAllNow();
        }

        foreach (var p in Profiles) EnsurePage(p);

        var active = Profiles.FirstOrDefault(p => p.Id == Settings.ActiveProfileId) ?? Profiles[0];
        ActivateProfile(active, runActions: false);

        Settings.PropertyChanged += OnSettingsChanged;
        Settings.StartWithWindows = StartupService.IsEnabled() || Settings.StartWithWindows;
        SaveSettingsNow();
    }

    private static void EnsurePage(Profile p)
    {
        if (p.Pages.Count == 0) p.Pages.Add(new DeckPage { Name = Loc.T("Def_Main") });
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppSettings.Language):
                Loc.I.SetLanguage(Settings.Language);
                foreach (var step in Profiles.SelectMany(p => AllSteps(p))) step.RefreshText();
                Hotkeys.Refresh(); // re-localize status texts
                break;
            case nameof(AppSettings.Theme):
                ThemeManager.Apply(Settings.Theme);
                break;
            case nameof(AppSettings.IconSize):
                OnPropertyChanged(nameof(TileSize));
                break;
            case nameof(AppSettings.StartWithWindows):
                StartupService.Apply(Settings.StartWithWindows);
                break;
            case nameof(AppSettings.HotkeysEnabled):
            case nameof(AppSettings.HotkeysInBackground):
                Hotkeys.Refresh();
                break;
        }
        _settingsDirty = true;
        ScheduleSave();
    }

    private static IEnumerable<ActionStep> AllSteps(Profile p)
        => p.AllItems().SelectMany(i => i.Steps).Concat(p.OnActivate);

    // ───────────── profiles ─────────────

    public void ActivateProfile(Profile profile, bool runActions = true)
    {
        foreach (var p in Profiles) p.IsActive = ReferenceEquals(p, profile);
        ActiveProfile = profile;
        Settings.ActiveProfileId = profile.Id;
        Hotkeys.Refresh();
        TrayService.Instance?.UpdateTooltip(profile.Name);
        ProfileActivated?.Invoke();
        ItemsChanged?.Invoke();

        if (runActions && profile.OnActivate.Count > 0)
            _ = Executor.RunStepsAsync(profile.OnActivate.ToList());
    }

    /// <summary>Call after any edit of buttons / hotkeys / steps of a profile.</summary>
    public void ProfileEdited(Profile? profile = null)
    {
        profile ??= ActiveProfile;
        if (profile == null) return;
        profile.RefreshCounts();
        MarkDirty(profile);
        if (ReferenceEquals(profile, ActiveProfile)) Hotkeys.Refresh();
        ItemsChanged?.Invoke();
    }

    public void MarkDirty(Profile p)
    {
        _dirty.Add(p);
        ScheduleSave();
    }

    public Profile AddProfile(Profile p)
    {
        EnsurePage(p);
        Profiles.Add(p);
        MarkDirty(p);
        FlushSaves();
        return p;
    }

    public void DeleteProfile(Profile p)
    {
        if (Profiles.Count <= 1) return;
        bool wasActive = ReferenceEquals(p, ActiveProfile);
        Profiles.Remove(p);
        _dirty.Remove(p);
        Db.DeleteProfile(p.Id);
        if (wasActive) ActivateProfile(Profiles[0], runActions: false);
        FlushSaves();
    }

    public void MoveProfile(Profile p, int delta)
    {
        int i = Profiles.IndexOf(p);
        int j = Math.Clamp(i + delta, 0, Profiles.Count - 1);
        if (i < 0 || i == j) return;
        Profiles.Move(i, j);
        foreach (var x in Profiles) _dirty.Add(x);
        FlushSaves();
    }

    /// <summary>Replace all data (backup import / restore defaults).</summary>
    public void ReplaceAll(AppSettings? settings, List<Profile> profiles)
    {
        _saveTimer?.Stop();
        _dirty.Clear();

        Settings.PropertyChanged -= OnSettingsChanged;
        if (settings != null)
        {
            settings.ActiveProfileId = profiles.FirstOrDefault(p => p.Id == settings.ActiveProfileId)?.Id ?? profiles[0].Id;
            Settings = settings;
            OnPropertyChanged(nameof(Settings));
        }
        Settings.PropertyChanged += OnSettingsChanged;

        Profiles.Clear();
        foreach (var p in profiles) { EnsurePage(p); Profiles.Add(p); }

        Db.ReplaceAll(Json.Serialize(Settings), Rows());

        Loc.I.SetLanguage(Settings.Language);
        ThemeManager.Apply(Settings.Theme);
        StartupService.Apply(Settings.StartWithWindows);
        OnPropertyChanged(nameof(TileSize));

        var active = Profiles.FirstOrDefault(p => p.Id == Settings.ActiveProfileId) ?? Profiles[0];
        ActivateProfile(active, runActions: false);
    }

    // ───────────── persistence ─────────────

    private void ScheduleSave()
    {
        if (System.Windows.Application.Current == null) { FlushSaves(); return; }
        _saveTimer ??= CreateTimer();
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private DispatcherTimer CreateTimer()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        t.Tick += (_, _) => { t.Stop(); FlushSaves(); };
        return t;
    }

    private IEnumerable<(string, string, int, string)> Rows(IEnumerable<Profile>? only = null)
    {
        var list = (only ?? Profiles).ToList();
        foreach (var p in list)
            yield return (p.Id, p.Name, Profiles.IndexOf(p), Json.Serialize(p));
    }

    public void FlushSaves()
    {
        try
        {
            if (_dirty.Count > 0)
            {
                var items = _dirty.Where(p => Profiles.Contains(p)).ToList();
                _dirty.Clear();
                Db.SaveProfiles(Rows(items));
            }
            if (_settingsDirty)
            {
                _settingsDirty = false;
                SaveSettingsNow();
            }
        }
        catch (Exception ex)
        {
            Log.Error("Saving failed", ex);
            Notifier.Show(Loc.T("Err_SaveFailed") + " " + ex.Message, true);
        }
    }

    private void SaveAllNow() => Db.SaveProfiles(Rows());

    private void SaveSettingsNow() => Db.SetSetting("app", Json.Serialize(Settings));
}
