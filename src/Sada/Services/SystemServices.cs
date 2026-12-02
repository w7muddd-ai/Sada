using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace Sada.Services;

/// <summary>Short user feedback: in-app toast when the window is visible, tray balloon otherwise.</summary>
public static class Notifier
{
    public static event Action<string, bool>? Toast;

    public static void Show(string message, bool isError = false)
    {
        var app = System.Windows.Application.Current;
        if (app == null) return;
        app.Dispatcher.InvokeAsync(() =>
        {
            var main = app.MainWindow;
            if (main is { IsVisible: true, WindowState: not WindowState.Minimized })
                Toast?.Invoke(message, isError);
            else
                TrayService.Instance?.Balloon(message, isError);
        });
    }
}

public static class ScreenshotService
{
    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Sada Screenshots");

    /// <summary>Captures all monitors, saves a PNG and copies the image to the clipboard.</summary>
    public static string CaptureAll()
    {
        var bounds = WinForms.SystemInformation.VirtualScreen;  // physical pixels (app is Per-Monitor DPI aware)
        using var bmp = new Drawing.Bitmap(bounds.Width, bounds.Height, Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Drawing.Graphics.FromImage(bmp))
            g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, Drawing.CopyPixelOperation.SourceCopy);

        Directory.CreateDirectory(Folder);
        var file = Path.Combine(Folder, $"Screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png");
        bmp.Save(file, Drawing.Imaging.ImageFormat.Png);

        try { WinForms.Clipboard.SetImage(bmp); }
        catch (Exception ex) { Log.Warn("Clipboard busy: " + ex.Message); }
        return file;
    }
}

/// <summary>Loads custom images and extracts program icons (cached).</summary>
public static class IconService
{
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static string Folder
    {
        get
        {
            var f = Path.Combine(AppState.DataDir, "icons");
            Directory.CreateDirectory(f);
            return f;
        }
    }

    public static ImageSource? LoadImage(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        return Cache.GetOrAdd(path, p =>
        {
            try
            {
                if (!File.Exists(p)) return null;
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;    // don't keep the file locked
                bi.DecodePixelWidth = 128;
                bi.UriSource = new Uri(p, UriKind.Absolute);
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch (Exception ex)
            {
                Log.Warn($"Image load failed {p}: {ex.Message}");
                return null;
            }
        });
    }

    /// <summary>Icon of an exe/file as a WPF image (for the mixer list).</summary>
    public static ImageSource? FromExe(string? exePath)
    {
        if (string.IsNullOrEmpty(exePath)) return null;
        return Cache.GetOrAdd("exe|" + exePath, _ =>
        {
            try
            {
                using var icon = Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (icon == null) return null;
                var src = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            catch { return null; }
        });
    }

    /// <summary>Copies a picture into the app's icon folder and returns the stored path.</summary>
    public static string ImportImage(string sourceFile)
    {
        var dest = Path.Combine(Folder, ActionItemId() + Path.GetExtension(sourceFile).ToLowerInvariant());
        File.Copy(sourceFile, dest, true);
        return dest;
    }

    /// <summary>Saves the icon of an exe/shortcut as PNG and returns the stored path (or null).</summary>
    public static string? SaveExeIcon(string file)
    {
        try
        {
            using var icon = Drawing.Icon.ExtractAssociatedIcon(file);
            if (icon == null) return null;
            using var bmp = icon.ToBitmap();
            var dest = Path.Combine(Folder, ActionItemId() + ".png");
            bmp.Save(dest, Drawing.Imaging.ImageFormat.Png);
            return dest;
        }
        catch (Exception ex)
        {
            Log.Warn("Icon extract failed: " + ex.Message);
            return null;
        }
    }

    private static string ActionItemId() => Models.ActionItem.NewId();
}

/// <summary>"Start with Windows" through HKCU\...\Run (no admin rights needed).</summary>
public static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Sada";

    public static void Apply(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (enable)
            {
                var exe = Environment.ProcessPath ?? "";
                key.SetValue(ValueName, $"\"{exe}\" --minimized");
            }
            else if (key.GetValue(ValueName) != null)
            {
                key.DeleteValue(ValueName, false);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Startup registration failed", ex);
        }
    }

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) != null;
        }
        catch { return false; }
    }
}

/// <summary>Notification-area icon with a quick menu (open, switch profile, toggle hotkeys, exit).</summary>
public sealed class TrayService : IDisposable
{
    public static TrayService? Instance { get; private set; }

    private readonly WinForms.NotifyIcon _icon;
    private readonly Action _showWindow;
    private readonly Action _exit;

    public TrayService(Action showWindow, Action exit)
    {
        Instance = this;
        _showWindow = showWindow;
        _exit = exit;

        _icon = new WinForms.NotifyIcon { Text = "Sada", Visible = true };
        var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/sada.ico"));
        if (res != null)
        {
            using var s = res.Stream;
            _icon.Icon = new Drawing.Icon(s);
        }
        _icon.DoubleClick += (_, _) => _showWindow();
        _icon.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) _showWindow(); };
        _icon.ContextMenuStrip = new WinForms.ContextMenuStrip();
        _icon.ContextMenuStrip.Opening += (_, _) => BuildMenu();
        BuildMenu();
    }

    private void BuildMenu()
    {
        var L = Localization.Loc.I;
        var menu = _icon.ContextMenuStrip!;
        menu.Items.Clear();
        menu.RightToLeft = L.IsRtl ? WinForms.RightToLeft.Yes : WinForms.RightToLeft.No;

        menu.Items.Add(L["Tray_Open"], null, (_, _) => _showWindow());
        menu.Items.Add(new WinForms.ToolStripSeparator());

        var profiles = new WinForms.ToolStripMenuItem(L["Nav_Profiles"]);
        foreach (var p in AppState.Current.Profiles)
        {
            var item = new WinForms.ToolStripMenuItem(p.Name) { Checked = p.IsActive };
            var target = p;
            item.Click += (_, _) => AppState.Current.ActivateProfile(target);
            profiles.DropDownItems.Add(item);
        }
        menu.Items.Add(profiles);

        var hk = new WinForms.ToolStripMenuItem(L["Tray_Hotkeys"]) { Checked = AppState.Current.Settings.HotkeysEnabled };
        hk.Click += (_, _) => AppState.Current.Settings.HotkeysEnabled = !AppState.Current.Settings.HotkeysEnabled;
        menu.Items.Add(hk);

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(L["Tray_Exit"], null, (_, _) => _exit());
    }

    public void UpdateTooltip(string profileName)
    {
        var text = $"Sada — {profileName}";
        _icon.Text = text.Length > 63 ? text[..63] : text;
    }

    public void Balloon(string message, bool isError)
    {
        try
        {
            _icon.ShowBalloonTip(2500, "Sada", message, isError ? WinForms.ToolTipIcon.Warning : WinForms.ToolTipIcon.None);
        }
        catch { }
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        Instance = null;
    }
}
