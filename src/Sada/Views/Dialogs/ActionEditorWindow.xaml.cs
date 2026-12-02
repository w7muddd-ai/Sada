using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Sada.Core;
using Sada.Localization;
using Sada.Models;
using Sada.Services;

namespace Sada.Views;

/// <summary>
/// Editor for a dashboard button, a standalone hotkey/macro, or a plain list of steps.
/// Works on a deep copy, so "Cancel" never changes the original.
/// </summary>
public partial class ActionEditorWindow : SadaWindow
{
    private enum Mode { Button, Hotkey, StepsOnly }

    private static readonly string[] Glyphs =
    {
        "", "", "", "", "", "", "", "", "", "",
        "", "", "", "", "", "", "", "", "", "",
        "", "", "", "", "", "", "", "", "", "",
        "", "", "", "", "", "", "", "", "", "",
    };

    private static readonly string[] Colors =
    {
        "#2DD4BF", "#14B8A6", "#0EA5E9", "#3B82F6", "#6366F1", "#8B5CF6", "#A855F7", "#EC4899",
        "#EF4444", "#F97316", "#F59E0B", "#84CC16", "#22C55E", "#64748B", "#334155", "#111827",
    };

    private readonly ActionItem _item;
    private readonly string? _originalId;
    private readonly Mode _mode;

    private ActionEditorWindow(ActionItem item, Mode mode, string title, string? originalId)
    {
        InitializeComponent();
        _item = item;
        _mode = mode;
        _originalId = originalId;
        Title = title;
        DataContext = item;
        Owner = DialogOwner();
        if (Owner == null) WindowStartupLocation = WindowStartupLocation.CenterScreen;

        StepEditorView.OwnerId = item.Id;
        AppearanceCard.Visibility = mode == Mode.Button ? Visibility.Visible : Visibility.Collapsed;
        NameCard.Visibility = mode == Mode.Hotkey ? Visibility.Visible : Visibility.Collapsed;
        HotkeyCard.Visibility = mode == Mode.StepsOnly ? Visibility.Collapsed : Visibility.Visible;
        if (mode == Mode.StepsOnly)
        {
            LeftColumn.Visibility = Visibility.Collapsed;
            Width = 860;
            MinWidth = 760;
        }

        BuildGlyphs();
        BuildColors();
        HotkeyField.ComboChanged += _ => CheckHotkey();
        HotkeyField.Rejected += msg => ShowWarning(msg);
        item.Steps.CollectionChanged += (_, _) => UpdateEmpty();
        StepList.SelectionChanged += (_, _) => UpdateEmpty();
        UpdateEmpty();
        CheckHotkey();

        if (item.Steps.Count > 0) StepList.SelectedIndex = 0;
        Loaded += (_, _) => { if (mode == Mode.Button) { NameBox.Focus(); NameBox.SelectAll(); } };
    }

    // ───────────── public entry points ─────────────

    /// <summary>Edits a copy of a button or hotkey entry. Returns the edited copy, or null on cancel.</summary>
    public static ActionItem? Edit(ActionItem item, bool isNew)
    {
        ActionItem copy = item is DeckButton b ? Json.Clone(b) : Json.Clone((HotkeyEntry)item);
        var mode = item is DeckButton ? Mode.Button : Mode.Hotkey;
        string title = Loc.T(isNew
            ? (mode == Mode.Button ? "Ed_TitleNewButton" : "Ed_TitleNewHotkey")
            : (mode == Mode.Button ? "Ed_TitleEditButton" : "Ed_TitleEditHotkey"));
        var w = new ActionEditorWindow(copy, mode, title, isNew ? null : item.Id);
        return w.ShowDialog() == true ? copy : null;
    }

    /// <summary>Edits a list of steps (e.g. profile activation actions). Returns the new list or null.</summary>
    public static ObservableCollection<ActionStep>? EditSteps(string title, IEnumerable<ActionStep> steps)
    {
        var holder = new HotkeyEntry { Name = title, Steps = new ObservableCollection<ActionStep>(steps.Select(s => Json.Clone(s))) };
        var w = new ActionEditorWindow(holder, Mode.StepsOnly, title, null);
        return w.ShowDialog() == true ? holder.Steps : null;
    }

    // ───────────── appearance ─────────────

    private void BuildGlyphs()
    {
        foreach (var g in Glyphs)
        {
            var btn = new Button
            {
                Content = g,
                Width = 34,
                Height = 34,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 4, 4),
                FontSize = 15,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            btn.SetResourceReference(FontFamilyProperty, "IconFont");
            btn.SetResourceReference(BackgroundProperty, "Surface2Brush");
            btn.Click += (_, _) => { if (_item is DeckButton b) b.Icon = g; };
            GlyphPanel.Children.Add(btn);
        }
    }

    private void BuildColors()
    {
        foreach (var hex in Colors)
        {
            var c = ColorUtil.Parse(hex, System.Windows.Media.Colors.Gray);
            var btn = new Button
            {
                Width = 26,
                Height = 26,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 6, 6),
                Background = new SolidColorBrush(c),
                ToolTip = hex,
            };
            btn.Click += (_, _) => { if (_item is DeckButton b) b.Color = hex; };
            ColorPanel.Children.Add(btn);
        }
    }

    private void PickImage_Click(object sender, RoutedEventArgs e)
    {
        if (_item is not DeckButton b) return;
        var dlg = new OpenFileDialog { Filter = Loc.T("Filter_Images") + "|*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif" };
        if (dlg.ShowDialog(this) != true) return;
        try { b.Icon = "img:" + IconService.ImportImage(dlg.FileName); }
        catch (Exception ex) { ShowWarning(ex.Message); }
    }

    private void IconFromApp_Click(object sender, RoutedEventArgs e)
    {
        if (_item is not DeckButton b) return;
        // first program/file used by this button, otherwise ask for one
        var path = _item.Steps.Where(s => s.Type is ActionType.OpenApplication or ActionType.LaunchFile)
                              .Select(s => ActionExecutor.Expand(s.Target))
                              .FirstOrDefault(File.Exists);
        if (path == null)
        {
            var dlg = new OpenFileDialog { Filter = Loc.T("Filter_Programs") + "|*.exe;*.lnk;*.ico|" + Loc.T("Filter_All") + "|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            path = dlg.FileName;
        }
        if (IconService.SaveExeIcon(path) is { } icon) b.Icon = "img:" + icon;
        else ShowWarning(Loc.T("Ed_NoIcon"));
    }

    // ───────────── shortcut validation ─────────────

    private void ShowWarning(string? text)
    {
        HotkeyWarning.Text = text ?? "";
        HotkeyWarning.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private ActionItem? ConflictingItem()
    {
        if (!_item.HasHotkey) return null;
        return AppState.Current.ActiveProfile?.AllItems()
            .FirstOrDefault(i => i.Id != _originalId && i.Id != _item.Id && i.Hotkey?.Matches(_item.Hotkey) == true);
    }

    private void CheckHotkey()
    {
        if (_mode == Mode.StepsOnly || !_item.HasHotkey) { ShowWarning(null); return; }
        var other = ConflictingItem();
        if (other != null) { ShowWarning(Loc.F("Hk_ConflictWith", other.Name)); return; }
        if (!AppState.Current.Hotkeys.IsFreeInSystem(_item.Hotkey!)) { ShowWarning(Loc.T("Hk_TakenBySystem")); return; }
        ShowWarning(null);
    }

    // ───────────── steps ─────────────

    private void UpdateEmpty()
    {
        NoSteps.Visibility = _item.Steps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoSelection.Visibility = StepList.SelectedItem == null ? Visibility.Visible : Visibility.Collapsed;
    }

    private ActionStep? Selected => StepList.SelectedItem as ActionStep;

    private void AddStep_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        foreach (var t in Enum.GetValues<ActionType>())
        {
            var type = t;
            menu.Items.Add(DashboardPage.Mi(ActionDescriber.Glyph(t), Loc.T("Act_" + t), () =>
            {
                var step = new ActionStep { Type = type };
                if (type == ActionType.Delay) step.Value = 1000;
                int at = Selected != null ? _item.Steps.IndexOf(Selected) + 1 : _item.Steps.Count;
                _item.Steps.Insert(at, step);
                StepList.SelectedItem = step;
                StepList.ScrollIntoView(step);
            }));
        }
        menu.IsOpen = true;
    }

    private void Up_Click(object sender, RoutedEventArgs e) => MoveSelected(-1);
    private void Down_Click(object sender, RoutedEventArgs e) => MoveSelected(1);

    private void MoveSelected(int delta)
    {
        if (Selected is not { } s) return;
        int i = _item.Steps.IndexOf(s), j = i + delta;
        if (j < 0 || j >= _item.Steps.Count) return;
        _item.Steps.Move(i, j);
        StepList.SelectedItem = s;
    }

    private void DuplicateStep_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } s) return;
        var copy = Json.Clone(s);
        _item.Steps.Insert(_item.Steps.IndexOf(s) + 1, copy);
        StepList.SelectedItem = copy;
    }

    private void DeleteStep_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } s) return;
        int i = _item.Steps.IndexOf(s);
        _item.Steps.Remove(s);
        if (_item.Steps.Count > 0) StepList.SelectedIndex = Math.Min(i, _item.Steps.Count - 1);
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        if (_item.Steps.Count == 0) return;
        await AppState.Current.Executor.RunStepsAsync(_item.Steps.ToList());
    }

    // ───────────── save / cancel ─────────────

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_mode != Mode.StepsOnly)
        {
            if (string.IsNullOrWhiteSpace(_item.Name))
                _item.Name = _mode == Mode.Button ? Loc.T("Dash_NewButton") : Loc.T("Hk_NewHotkey");

            if (ConflictingItem() is { } other)
            {
                if (!Dialogs.Confirm(Loc.T("Hk_ConflictTitle"),
                        Loc.F("Hk_ConflictQuestion", _item.HotkeyText, other.Name), okText: Loc.T("Hk_Reassign")))
                    return;
                other.Hotkey = null;
            }
        }
        DialogResult = true;
    }
}
