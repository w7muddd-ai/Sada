using Sada.Core;

namespace Sada.Models;

public sealed class AppSettings : ObservableObject
{
    private string _language = "ar";
    private string _theme = "Dark";
    private int _iconSize = 1;
    private bool _startWithWindows;
    private bool _startMinimized = true;
    private bool _minimizeToTray = true;
    private bool _closeToTray = true;
    private bool _hotkeysEnabled = true;
    private bool _hotkeysInBackground = true;
    private bool _onlyPlayingSessions;
    private string _activeProfileId = "";
    private string _updateFeedUrl = "";
    private double _windowWidth = 1180;
    private double _windowHeight = 760;
    private bool _firstRunDone;

    /// <summary>"ar" or "en".</summary>
    public string Language { get => _language; set => Set(ref _language, value); }

    /// <summary>"Dark", "Midnight" or "Light".</summary>
    public string Theme { get => _theme; set => Set(ref _theme, value); }

    /// <summary>Dashboard tile size: 0 = small, 1 = medium, 2 = large.</summary>
    public int IconSize { get => _iconSize; set => Set(ref _iconSize, Math.Clamp(value, 0, 2)); }

    public bool StartWithWindows { get => _startWithWindows; set => Set(ref _startWithWindows, value); }
    public bool StartMinimized { get => _startMinimized; set => Set(ref _startMinimized, value); }
    public bool MinimizeToTray { get => _minimizeToTray; set => Set(ref _minimizeToTray, value); }
    public bool CloseToTray { get => _closeToTray; set => Set(ref _closeToTray, value); }
    public bool HotkeysEnabled { get => _hotkeysEnabled; set => Set(ref _hotkeysEnabled, value); }
    public bool HotkeysInBackground { get => _hotkeysInBackground; set => Set(ref _hotkeysInBackground, value); }
    public bool OnlyPlayingSessions { get => _onlyPlayingSessions; set => Set(ref _onlyPlayingSessions, value); }
    public string ActiveProfileId { get => _activeProfileId; set => Set(ref _activeProfileId, value ?? ""); }

    /// <summary>Optional URL of an update manifest (JSON). Empty = update check disabled.</summary>
    public string UpdateFeedUrl { get => _updateFeedUrl; set => Set(ref _updateFeedUrl, value ?? ""); }

    public double WindowWidth { get => _windowWidth; set => Set(ref _windowWidth, value); }
    public double WindowHeight { get => _windowHeight; set => Set(ref _windowHeight, value); }
    public bool FirstRunDone { get => _firstRunDone; set => Set(ref _firstRunDone, value); }
}
