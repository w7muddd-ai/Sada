using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Sada.Localization;
using Sada.Services;
using Sada.Views.Controls;

namespace Sada.Views;

public partial class SettingsPage : UserControl
{
    private bool _loading;
    private static AppState State => AppState.Current;

    public SettingsPage()
    {
        InitializeComponent();
        LanguageCombo.ItemsSource = new List<Option<string>>
        {
            new("ar", "العربية"),
            new("en", "English"),
        };
        DbPath.Text = State.Db.FilePath;
        VersionText.Text = $"v{UpdateService.CurrentVersion.ToString(3)}  ·  .NET {Environment.Version.ToString(2)}";
        SyncChips();
        State.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppState.Settings)) Rebind(); };
    }

    /// <summary>After a backup import the Settings object is replaced.</summary>
    private void Rebind() => SyncChips(); // the DataContext binding follows AppState.Settings automatically

    private void SyncChips()
    {
        _loading = true;
        var s = State.Settings;
        ThemeDark.IsChecked = s.Theme == "Dark";
        ThemeMidnight.IsChecked = s.Theme == "Midnight";
        ThemeLight.IsChecked = s.Theme == "Light";
        SizeSmall.IsChecked = s.IconSize == 0;
        SizeMedium.IsChecked = s.IconSize == 1;
        SizeLarge.IsChecked = s.IconSize == 2;
        _loading = false;
    }

    private void Theme_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        State.Settings.Theme = sender == ThemeMidnight ? "Midnight" : sender == ThemeLight ? "Light" : "Dark";
    }

    private void Size_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        State.Settings.IconSize = sender == SizeSmall ? 0 : sender == SizeLarge ? 2 : 1;
    }

    private void ExportBackup_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            FileName = $"Sada-backup-{DateTime.Now:yyyy-MM-dd}{BackupService.BackupExt}",
            Filter = Loc.T("Filter_Backup") + "|*" + BackupService.BackupExt,
        };
        if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            BackupService.ExportBackup(dlg.FileName);
            Notifier.Show(Loc.F("Toast_Exported", Path.GetFileName(dlg.FileName)));
        }
        catch (Exception ex)
        {
            Log.Error("Export backup", ex);
            Dialogs.Info(Loc.T("Set_ExportBackup"), ex.Message);
        }
    }

    private void ImportBackup_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("Filter_Backup") + "|*" + BackupService.BackupExt + "|" + Loc.T("Filter_All") + "|*.*" };
        if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            var backup = BackupService.ReadBackup(dlg.FileName);
            if (!Dialogs.Confirm(Loc.T("Set_ImportBackup"), Loc.F("Set_ImportConfirm", backup.Profiles.Count), danger: true))
                return;
            State.ReplaceAll(backup.Settings, backup.Profiles);
            Notifier.Show(Loc.T("Toast_BackupRestored"));
        }
        catch (Exception ex)
        {
            Log.Error("Import backup", ex);
            Dialogs.Info(Loc.T("Set_ImportBackup"), Loc.T("Err_BadFile") + "\n\n" + ex.Message);
        }
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (!Dialogs.Confirm(Loc.T("Set_Reset"), Loc.T("Set_ResetConfirm"), danger: true, okText: Loc.T("Set_Reset")))
            return;
        var fresh = new Models.AppSettings { Language = State.Settings.Language, FirstRunDone = true };
        State.ReplaceAll(fresh, DefaultData.Create());
        Notifier.Show(Loc.T("Toast_ResetDone"));
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(AppState.DataDir) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { Log.Error("Open folder", ex); }
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        var url = State.Settings.UpdateFeedUrl.Trim();
        if (url.Length == 0)
        {
            Dialogs.Info(Loc.T("Set_Updates"), Loc.T("Upd_NoFeed"));
            return;
        }
        try
        {
            var info = await UpdateService.CheckAsync(url);
            if (info == null)
            {
                Dialogs.Info(Loc.T("Set_Updates"), Loc.T("Upd_Latest"));
                return;
            }
            if (Dialogs.Confirm(Loc.T("Set_Updates"), Loc.F("Upd_Available", info.Version.ToString(3), info.Notes ?? ""), okText: Loc.T("Upd_Download")))
                Process.Start(new ProcessStartInfo(info.Url) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Error("Update check", ex);
            Dialogs.Info(Loc.T("Set_Updates"), Loc.T("Upd_Failed") + "\n\n" + ex.Message);
        }
    }
}
