using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using Sada.Localization;
using Sada.Models;
using Sada.Services;

namespace Sada.Views;

public partial class DashboardPage : UserControl
{
    private const string DragFormat = "Sada.DeckButton";

    private Point _pressPoint;
    private DeckButton? _pressed;
    private bool _dragging;

    private AppState State => AppState.Current;
    private Profile? Profile => State.ActiveProfile;
    private DeckPage? CurrentPage => PageTabs.SelectedItem as DeckPage;

    public DashboardPage()
    {
        InitializeComponent();
        State.ProfileActivated += LoadProfile;
        State.ItemsChanged += UpdateInfo;
        State.Executor.Started += PulseTile;
        Loc.I.LanguageChanged += UpdateInfo;
        LoadProfile();
    }

    private void LoadProfile()
    {
        if (Profile == null) return;
        PageTabs.ItemsSource = Profile.Pages;
        PageTabs.SelectedIndex = Profile.Pages.Count > 0 ? 0 : -1;
        UpdateInfo();
    }

    private void PageTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        Tiles.ItemsSource = CurrentPage?.Buttons;
        UpdateInfo();
    }

    private void UpdateInfo()
    {
        var count = CurrentPage?.Buttons.Count ?? 0;
        EmptyState.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Subtitle.Text = Loc.F("Dash_Subtitle", Profile?.Name ?? "", count);
    }

    private void Saved()
    {
        State.ProfileEdited();
        UpdateInfo();
    }

    // ───────────── run / click / drag ─────────────

    private static DeckButton? ItemOf(object sender) => (sender as FrameworkElement)?.Tag as DeckButton;

    private void Tile_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressed = ItemOf(sender);
        _pressPoint = e.GetPosition(this);
        _dragging = false;
        if (sender is Border b) Press(b, true);
    }

    private void Tile_MouseMove(object sender, MouseEventArgs e)
    {
        if (_pressed == null || e.LeftButton != MouseButtonState.Pressed || _dragging) return;
        var d = e.GetPosition(this) - _pressPoint;
        if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance * 2 &&
            Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance * 2) return;

        _dragging = true;
        var item = _pressed;
        if (sender is Border b) { Press(b, false); b.Opacity = 0.45; }
        try
        {
            DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(DragFormat, item), DragDropEffects.Move);
        }
        finally
        {
            if (sender is Border b2) b2.Opacity = 1;
            _pressed = null;
        }
    }

    private void Tile_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border b) Press(b, false);
        var item = ItemOf(sender);
        if (!_dragging && item != null && ReferenceEquals(item, _pressed))
            _ = State.Executor.RunAsync(item);
        _pressed = null;
        _dragging = false;
    }

    private static void Press(Border tile, bool down)
    {
        if (tile.RenderTransform is not ScaleTransform st) return; if (st.IsFrozen) tile.RenderTransform = st = st.Clone();
        var to = down ? 0.94 : 1.0;
        var anim = new DoubleAnimation(to, TimeSpan.FromMilliseconds(down ? 90 : 180))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = down ? 0 : 0.5 }
        };
        st.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
    }

    /// <summary>Flash the tile when its action runs (also when triggered by a hotkey).</summary>
    private void PulseTile(ActionItem item)
    {
        if (item is not DeckButton btn || CurrentPage?.Buttons.Contains(btn) != true) return;
        if (Tiles.ItemContainerGenerator.ContainerFromItem(btn) is not ContentPresenter cp) return;
        if (VisualTreeHelper.GetChildrenCount(cp) == 0 || VisualTreeHelper.GetChild(cp, 0) is not Border tile) return;
        if (tile.RenderTransform is not ScaleTransform st) return; if (st.IsFrozen) tile.RenderTransform = st = st.Clone();

        var pulse = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(380) };
        pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0.92, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90))));
        pulse.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(380)),
            new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 }));
        st.BeginAnimation(ScaleTransform.ScaleXProperty, pulse);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, pulse);
    }

    private void Tile_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DragFormat) ? DragDropEffects.Move
                  : e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy
                  : DragDropEffects.None;
        e.Handled = true;
    }

    private void Tile_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DragFormat)) return; // files bubble up to Page_Drop
        e.Handled = true;
        var source = e.Data.GetData(DragFormat) as DeckButton;
        var target = ItemOf(sender);
        var list = CurrentPage?.Buttons;
        if (source == null || target == null || list == null || ReferenceEquals(source, target)) return;
        int from = list.IndexOf(source), to = list.IndexOf(target);
        if (from < 0 || to < 0) return;
        list.Move(from, to);
        Saved();
    }

    // drop a dragged tile on another page tab → move it there
    private void Tab_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DragFormat) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void Tab_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(DragFormat) is not DeckButton btn) return;
        if ((sender as ListBoxItem)?.DataContext is not DeckPage target || Profile == null) return;
        var from = Profile.PageOf(btn);
        if (from == null || ReferenceEquals(from, target)) return;
        from.Buttons.Remove(btn);
        target.Buttons.Add(btn);
        Saved();
        Notifier.Show(Loc.F("Toast_MovedToPage", btn.Name, target.Name));
    }

    // drop files / programs from Explorer → create buttons automatically
    private void Page_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Page_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || CurrentPage == null) return;
        foreach (var f in files) CurrentPage.Buttons.Add(ButtonFromFile(f));
        Saved();
    }

    public static DeckButton ButtonFromFile(string file)
    {
        var ext = Path.GetExtension(file).ToLowerInvariant();
        bool isApp = ext is ".exe" or ".lnk" or ".bat" or ".cmd";
        var b = new DeckButton
        {
            Name = Path.GetFileNameWithoutExtension(file.TrimEnd('\\', '/')),
            Color = isApp ? "#6366F1" : "#0EA5E9",
            Icon = Directory.Exists(file) ? "" : "",
        };
        if (string.IsNullOrEmpty(b.Name)) b.Name = file;
        b.Steps.Add(new ActionStep { Type = isApp ? ActionType.OpenApplication : ActionType.LaunchFile, Target = file });
        if (File.Exists(file) && IconService.SaveExeIcon(file) is { } icon) b.Icon = "img:" + icon;
        return b;
    }

    // ───────────── add / edit / delete buttons ─────────────

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        menu.Items.Add(Mi("", Loc.T("Dash_NewEmpty"), () => AddAndEdit(new DeckButton { Name = Loc.T("Dash_NewButton") })));
        menu.Items.Add(Mi("", Loc.T("Dash_NewApp"), AddApplication));
        menu.Items.Add(Mi("", Loc.T("Dash_NewWebsite"), AddWebsite));
        menu.Items.Add(new Separator());
        menu.Items.Add(Mi("", Loc.T("Dash_PresetMic"), () => AddPreset("Mute Mic", "", "#F59E0B",
            new ActionStep { Type = ActionType.Mute, AudioTarget = AudioTarget.Microphone })));
        menu.Items.Add(Mi("", Loc.T("Dash_PresetShot"), () => AddPreset("Screenshot", "", "#0EA5E9",
            new ActionStep { Type = ActionType.Screenshot })));
        menu.Items.Add(Mi("", Loc.T("Dash_PresetMedia"), () => AddPreset("Play / Pause", "", "#14B8A6",
            new ActionStep { Type = ActionType.MediaKey })));
        menu.Items.Add(Mi("", Loc.T("Dash_PresetMacro"), () => AddAndEdit(new DeckButton
        {
            Name = Loc.T("Dash_NewMacro"), Icon = "", Color = "#8B5CF6",
        })));
        menu.IsOpen = true;
    }

    public static MenuItem Mi(string glyph, string text, Action onClick, bool enabled = true)
    {
        var mi = new MenuItem { Header = text, Tag = glyph, IsEnabled = enabled };
        mi.Click += (_, _) => onClick();
        return mi;
    }

    private void AddPreset(string name, string glyph, string color, ActionStep step)
    {
        if (CurrentPage == null) return;
        var b = new DeckButton { Name = name, Icon = glyph, Color = color };
        b.Steps.Add(step);
        CurrentPage.Buttons.Add(b);
        Saved();
    }

    private void AddApplication()
    {
        var dlg = new OpenFileDialog
        {
            Title = Loc.T("Dash_NewApp"),
            Filter = Loc.T("Filter_Programs") + "|*.exe;*.lnk;*.bat;*.cmd|" + Loc.T("Filter_All") + "|*.*",
        };
        if (dlg.ShowDialog(Window.GetWindow(this)) != true || CurrentPage == null) return;
        CurrentPage.Buttons.Add(ButtonFromFile(dlg.FileName));
        Saved();
    }

    private void AddWebsite()
    {
        var url = Dialogs.Prompt(Loc.T("Dash_NewWebsite"), Loc.T("Dash_EnterUrl"), "https://");
        if (string.IsNullOrWhiteSpace(url) || CurrentPage == null) return;
        string name = url;
        try { name = new Uri(url.Contains("://") ? url : "https://" + url).Host.Replace("www.", ""); } catch { }
        var b = new DeckButton { Name = name, Icon = "", Color = "#0EA5E9" };
        b.Steps.Add(new ActionStep { Type = ActionType.OpenWebsite, Target = url });
        CurrentPage.Buttons.Add(b);
        Saved();
    }

    private void AddAndEdit(DeckButton b)
    {
        if (CurrentPage == null) return;
        if (ActionEditorWindow.Edit(b, isNew: true) is DeckButton result)
        {
            CurrentPage.Buttons.Add(result);
            Saved();
        }
    }

    private void Edit(DeckButton b)
    {
        var list = CurrentPage?.Buttons;
        if (list == null) return;
        if (ActionEditorWindow.Edit(b, isNew: false) is DeckButton result)
        {
            int i = list.IndexOf(b);
            if (i >= 0) list[i] = result;
            Saved();
        }
    }

    private void Tile_RightClick(object sender, MouseButtonEventArgs e)
    {
        var b = ItemOf(sender);
        if (b == null || Profile == null) return;
        e.Handled = true;
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender };
        menu.Items.Add(Mi("", Loc.T("Menu_Run"), () => _ = State.Executor.RunAsync(b)));
        menu.Items.Add(Mi("", Loc.T("Menu_Edit"), () => Edit(b)));
        menu.Items.Add(Mi("", Loc.T("Menu_Duplicate"), () =>
        {
            var copy = Json.Clone(b);
            copy.Id = ActionItem.NewId();
            copy.Name += " 2";
            copy.Hotkey = null; // a duplicate must not steal the same shortcut
            var list = CurrentPage!.Buttons;
            list.Insert(list.IndexOf(b) + 1, copy);
            Saved();
        }));
        foreach (var page in Profile.Pages.Where(p => !ReferenceEquals(p, CurrentPage)))
        {
            var target = page;
            menu.Items.Add(Mi("", Loc.F("Menu_MoveTo", page.Name), () =>
            {
                CurrentPage!.Buttons.Remove(b);
                target.Buttons.Add(b);
                Saved();
            }));
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(Mi("", Loc.T("Menu_Delete"), () =>
        {
            if (!Dialogs.Confirm(Loc.T("Menu_Delete"), Loc.F("Confirm_DeleteButton", b.Name), danger: true, okText: Loc.T("Menu_Delete"))) return;
            CurrentPage!.Buttons.Remove(b);
            Saved();
        }));
        menu.IsOpen = true;
    }

    // ───────────── pages ─────────────

    private void AddPage_Click(object sender, RoutedEventArgs e)
    {
        if (Profile == null) return;
        var name = Dialogs.Prompt(Loc.T("Dash_AddPage"), Loc.T("Dash_PageName"), Loc.F("Dash_PageN", Profile.Pages.Count + 1));
        if (name == null) return;
        var page = new DeckPage { Name = name };
        Profile.Pages.Add(page);
        PageTabs.SelectedItem = page;
        Saved();
    }

    private void PageTabs_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (Profile == null) return;
        var container = ItemsControl.ContainerFromElement(PageTabs, (DependencyObject)e.OriginalSource) as ListBoxItem;
        if (container?.DataContext is not DeckPage page) return;
        PageTabs.SelectedItem = page;

        var menu = new ContextMenu { PlacementTarget = container };
        menu.Items.Add(Mi("", Loc.T("Menu_Rename"), () =>
        {
            var n = Dialogs.Prompt(Loc.T("Menu_Rename"), Loc.T("Dash_PageName"), page.Name);
            if (n != null) { page.Name = n; Saved(); }
        }));
        int idx = Profile.Pages.IndexOf(page);
        menu.Items.Add(Mi("", Loc.T("Menu_MoveLeft"), () => { Profile.Pages.Move(idx, idx - 1); Saved(); }, idx > 0));
        menu.Items.Add(Mi("", Loc.T("Menu_MoveRight"), () => { Profile.Pages.Move(idx, idx + 1); Saved(); }, idx < Profile.Pages.Count - 1));
        menu.Items.Add(new Separator());
        menu.Items.Add(Mi("", Loc.T("Menu_Delete"), () =>
        {
            if (!Dialogs.Confirm(Loc.T("Menu_Delete"), Loc.F("Confirm_DeletePage", page.Name, page.Buttons.Count), danger: true, okText: Loc.T("Menu_Delete"))) return;
            Profile.Pages.Remove(page);
            PageTabs.SelectedIndex = 0;
            Saved();
        }, Profile.Pages.Count > 1));
        menu.IsOpen = true;
        e.Handled = true;
    }
}
