using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Sada.Localization;
using Sada.Models;
using Sada.Services;

namespace Sada.Views;

public partial class ProfilesPage : UserControl
{
    private static readonly string[] ProfileGlyphs =
    {
        "", "", "", "", "", "", "", "", "", "", "", "",
    };

    private static AppState State => AppState.Current;

    public ProfilesPage()
    {
        InitializeComponent();
        Cards.ItemsSource = State.Profiles;
    }

    private static Profile? Of(object sender) => (sender as FrameworkElement)?.Tag as Profile;

    private void New_Click(object sender, RoutedEventArgs e)
    {
        var name = Dialogs.Prompt(Loc.T("Prof_New"), Loc.T("Prof_Name"), Loc.F("Prof_NewName", State.Profiles.Count + 1));
        if (name == null) return;
        var p = State.AddProfile(new Profile { Name = name, Glyph = "" });
        if (Dialogs.Confirm(Loc.T("Prof_New"), Loc.F("Prof_ActivateNow", p.Name), okText: Loc.T("Prof_Activate")))
            State.ActivateProfile(p);
    }

    private void Activate_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        State.ActivateProfile(p);
        Notifier.Show(Loc.F("Toast_ProfileActivated", p.Name));
    }

    private void Glyph_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender };
        var panel = new WrapPanel { Width = 6 * 40 };
        foreach (var g in ProfileGlyphs)
        {
            var b = new Button { Content = g, Width = 36, Height = 36, Margin = new Thickness(2), Padding = new Thickness(0), FontSize = 16 };
            b.SetResourceReference(FontFamilyProperty, "IconFont");
            b.Click += (_, _) => { p.Glyph = g; State.MarkDirty(p); menu.IsOpen = false; };
            panel.Children.Add(b);
        }
        menu.Items.Add(panel);
        menu.IsOpen = true;
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        var n = Dialogs.Prompt(Loc.T("Menu_Rename"), Loc.T("Prof_Name"), p.Name);
        if (n == null) return;
        p.Name = n;
        State.MarkDirty(p);
        TrayService.Instance?.UpdateTooltip(State.ActiveProfile?.Name ?? "");
    }

    private void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        var copy = Json.Clone(p);
        copy.Id = ActionItem.NewId();
        copy.Name = Loc.F("Prof_CopyOf", p.Name);
        State.AddProfile(copy);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        var dlg = new SaveFileDialog
        {
            FileName = MakeFileName(p.Name) + BackupService.ProfileExt,
            Filter = Loc.T("Filter_Profile") + "|*" + BackupService.ProfileExt,
        };
        if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            State.FlushSaves();
            BackupService.ExportProfile(p, dlg.FileName);
            Notifier.Show(Loc.F("Toast_Exported", Path.GetFileName(dlg.FileName)));
        }
        catch (Exception ex)
        {
            Log.Error("Export profile", ex);
            Dialogs.Info(Loc.T("Prof_Export"), ex.Message);
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("Filter_Profile") + "|*" + BackupService.ProfileExt + "|" + Loc.T("Filter_All") + "|*.*" };
        if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            var p = BackupService.ImportProfile(dlg.FileName);
            if (State.Profiles.Any(x => x.Name == p.Name)) p.Name = Loc.F("Prof_Imported", p.Name);
            State.AddProfile(p);
            Notifier.Show(Loc.F("Toast_Imported", p.Name));
        }
        catch (Exception ex)
        {
            Log.Error("Import profile", ex);
            Dialogs.Info(Loc.T("Prof_Import"), Loc.T("Err_BadFile") + "\n\n" + ex.Message);
        }
    }

    private void OnActivate_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        var steps = ActionEditorWindow.EditSteps(Loc.F("Prof_OnActivateTitle", p.Name), p.OnActivate);
        if (steps == null) return;
        p.OnActivate = steps;
        State.MarkDirty(p);
    }

    private void MoveLeft_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is { } p) State.MoveProfile(p, -1);
    }

    private void MoveRight_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is { } p) State.MoveProfile(p, 1);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        if (State.Profiles.Count <= 1)
        {
            Dialogs.Info(Loc.T("Menu_Delete"), Loc.T("Prof_LastOne"));
            return;
        }
        if (Dialogs.Confirm(Loc.T("Menu_Delete"), Loc.F("Prof_ConfirmDelete", p.Name), danger: true, okText: Loc.T("Menu_Delete")))
            State.DeleteProfile(p);
    }

    private static string MakeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name;
    }
}
