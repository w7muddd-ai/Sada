using System.Windows;
using System.Windows.Controls;
using Sada.Localization;
using Sada.Models;

namespace Sada.Views;

/// <summary>Row in the hotkey list: either a dashboard button with a shortcut, or a standalone macro.</summary>
public sealed class HotkeyRow
{
    public HotkeyRow(ActionItem item, string source)
    {
        Item = item;
        Source = source;
    }

    public ActionItem Item { get; }
    public string Source { get; }
    public bool IsButton => Item is DeckButton;
    public string Glyph => Item is DeckButton { IsImage: false } b ? b.Glyph : Item is DeckButton ? "" : "";
    public string Color => Item is DeckButton b ? b.Color : "#8B5CF6";
    public string DeleteText => Loc.T(IsButton ? "Hk_RemoveShortcut" : "Menu_Delete");
}

public partial class HotkeysPage : UserControl
{
    public static AppState State => AppState.Current;

    public HotkeysPage()
    {
        InitializeComponent();
        State.ItemsChanged += Rebuild;
        State.ProfileActivated += Rebuild;
        Loc.I.LanguageChanged += Rebuild;
        Rebuild();
    }

    private void Rebuild()
    {
        var profile = State.ActiveProfile;
        if (profile == null) return;
        var rows = new List<HotkeyRow>();
        foreach (var page in profile.Pages)
            foreach (var b in page.Buttons.Where(b => b.HasHotkey))
                rows.Add(new HotkeyRow(b, Loc.F("Hk_SourceButton", page.Name)));
        foreach (var h in profile.Hotkeys)
            rows.Add(new HotkeyRow(h, Loc.F("Hk_SourceMacro", h.Steps.Count)));

        Rows.ItemsSource = rows
            .OrderByDescending(r => r.Item.HasHotkey)
            .ThenBy(r => r.Item.HotkeyText, StringComparer.Ordinal)
            .ToList();
        EmptyState.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Subtitle.Text = Loc.F("Hk_Subtitle", profile.Name, rows.Count(r => r.Item.HasHotkey));
    }

    private static HotkeyRow? RowOf(object sender) => (sender as FrameworkElement)?.Tag as HotkeyRow;

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var profile = State.ActiveProfile;
        if (profile == null) return;
        if (ActionEditorWindow.Edit(new HotkeyEntry { Name = Loc.T("Hk_NewHotkey") }, isNew: true) is HotkeyEntry entry)
        {
            profile.Hotkeys.Add(entry);
            State.ProfileEdited();
        }
    }

    private void Enabled_Click(object sender, RoutedEventArgs e) => State.ProfileEdited();

    private void Run_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row) _ = State.Executor.RunAsync(row.Item);
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        var profile = State.ActiveProfile;
        if (RowOf(sender) is not { } row || profile == null) return;
        if (ActionEditorWindow.Edit(row.Item, isNew: false) is not { } edited) return;

        if (row.Item is DeckButton b && edited is DeckButton nb && profile.PageOf(b) is { } page)
        {
            int i = page.Buttons.IndexOf(b);
            if (i >= 0) page.Buttons[i] = nb;
        }
        else if (row.Item is HotkeyEntry h && edited is HotkeyEntry nh)
        {
            int i = profile.Hotkeys.IndexOf(h);
            if (i >= 0) profile.Hotkeys[i] = nh;
        }
        State.ProfileEdited();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var profile = State.ActiveProfile;
        if (RowOf(sender) is not { } row || profile == null) return;
        if (row.Item is DeckButton b)
        {
            b.Hotkey = null;
        }
        else if (row.Item is HotkeyEntry h)
        {
            if (!Dialogs.Confirm(Loc.T("Menu_Delete"), Loc.F("Confirm_DeleteButton", h.Name), danger: true, okText: Loc.T("Menu_Delete")))
                return;
            profile.Hotkeys.Remove(h);
        }
        State.ProfileEdited();
    }
}
