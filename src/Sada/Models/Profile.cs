using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using System.Windows.Media;
using Sada.Core;
using Sada.Services;

namespace Sada.Models;

/// <summary>Anything that runs a list of steps and can be bound to a global hotkey.</summary>
public abstract class ActionItem : ObservableObject
{
    private string _name = "";
    private HotkeyCombo? _hotkey;
    private bool _hotkeyEnabled = true;
    private string? _hotkeyStatus;

    public string Id { get; set; } = NewId();
    public string Name { get => _name; set => Set(ref _name, value ?? ""); }
    public ObservableCollection<ActionStep> Steps { get; set; } = new();

    public HotkeyCombo? Hotkey
    {
        get => _hotkey;
        set
        {
            _hotkey = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HotkeyText));
            OnPropertyChanged(nameof(HasHotkey));
        }
    }

    public bool HotkeyEnabled { get => _hotkeyEnabled; set => Set(ref _hotkeyEnabled, value); }

    [JsonIgnore] public string HotkeyText => Hotkey?.ToString() ?? "";
    [JsonIgnore] public bool HasHotkey => Hotkey is { IsValid: true };

    /// <summary>Runtime only: null = OK, otherwise a localized problem description.</summary>
    [JsonIgnore] public string? HotkeyStatus { get => _hotkeyStatus; set { if (Set(ref _hotkeyStatus, value)) OnPropertyChanged(nameof(HasHotkeyProblem)); } }
    [JsonIgnore] public bool HasHotkeyProblem => !string.IsNullOrEmpty(_hotkeyStatus);

    public static string NewId() => Guid.NewGuid().ToString("N")[..12];
}

/// <summary>A tile on the dashboard.</summary>
public sealed class DeckButton : ActionItem
{
    private string _icon = "";
    private string _color = "#2DD4BF";

    /// <summary>Either a Segoe Fluent/MDL2 glyph, or "img:&lt;absolute path&gt;" for a custom picture.</summary>
    public string Icon
    {
        get => _icon;
        set
        {
            if (Set(ref _icon, value ?? ""))
            {
                OnPropertyChanged(nameof(IsImage));
                OnPropertyChanged(nameof(Glyph));
                OnPropertyChanged(nameof(IconImage));
            }
        }
    }

    public string Color { get => _color; set => Set(ref _color, value ?? "#2DD4BF"); }

    [JsonIgnore] public bool IsImage => _icon.StartsWith("img:", StringComparison.Ordinal);
    [JsonIgnore] public string Glyph => IsImage ? "" : _icon;
    [JsonIgnore] public ImageSource? IconImage => IsImage ? IconService.LoadImage(_icon[4..]) : null;
}

/// <summary>A standalone macro / hotkey that is not shown on the dashboard.</summary>
public sealed class HotkeyEntry : ActionItem { }

public sealed class DeckPage : ObservableObject
{
    private string _name = "";
    public string Id { get; set; } = ActionItem.NewId();
    public string Name { get => _name; set => Set(ref _name, value ?? ""); }
    public ObservableCollection<DeckButton> Buttons { get; set; } = new();
}

public sealed class Profile : ObservableObject
{
    private string _name = "";
    private string _glyph = "";
    private bool _isActive;

    public string Id { get; set; } = ActionItem.NewId();
    public string Name { get => _name; set => Set(ref _name, value ?? ""); }
    public string Glyph { get => _glyph; set => Set(ref _glyph, value ?? ""); }
    public ObservableCollection<DeckPage> Pages { get; set; } = new();
    public ObservableCollection<HotkeyEntry> Hotkeys { get; set; } = new();

    /// <summary>Steps executed automatically when the profile becomes active (e.g. set volumes).</summary>
    public ObservableCollection<ActionStep> OnActivate { get; set; } = new();

    [JsonIgnore] public bool IsActive { get => _isActive; set => Set(ref _isActive, value); }

    [JsonIgnore] public int ButtonCount => Pages.Sum(p => p.Buttons.Count);
    [JsonIgnore] public int HotkeyCount => AllItems().Count(i => i.HasHotkey);

    public IEnumerable<ActionItem> AllItems()
    {
        foreach (var p in Pages)
            foreach (var b in p.Buttons)
                yield return b;
        foreach (var h in Hotkeys)
            yield return h;
    }

    public ActionItem? FindItem(string? id)
        => string.IsNullOrEmpty(id) ? null : AllItems().FirstOrDefault(i => i.Id == id);

    public DeckPage? PageOf(DeckButton b) => Pages.FirstOrDefault(p => p.Buttons.Contains(b));

    public void RefreshCounts()
    {
        OnPropertyChanged(nameof(ButtonCount));
        OnPropertyChanged(nameof(HotkeyCount));
    }
}
