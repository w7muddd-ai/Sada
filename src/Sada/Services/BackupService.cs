using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using Sada.Models;

namespace Sada.Services;

public sealed class ProfileFile
{
    public string Format { get; set; } = "sada-profile";
    public int Version { get; set; } = 1;
    public Profile Profile { get; set; } = new();
    /// <summary>Custom button pictures embedded as base64 so the file works on another PC.</summary>
    public Dictionary<string, string> Images { get; set; } = new();
}

public sealed class BackupFile
{
    public string Format { get; set; } = "sada-backup";
    public int Version { get; set; } = 1;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public AppSettings Settings { get; set; } = new();
    public List<Profile> Profiles { get; set; } = new();
    public Dictionary<string, string> Images { get; set; } = new();
}

/// <summary>Export / import of single profiles (.sadaprofile) and full backups (.sadabackup).</summary>
public static class BackupService
{
    public const string ProfileExt = ".sadaprofile";
    public const string BackupExt = ".sadabackup";

    // ── images: absolute local paths are replaced by keys + embedded data ──
    private static void PackImages(IEnumerable<Profile> profiles, Dictionary<string, string> images)
    {
        foreach (var b in profiles.SelectMany(p => p.Pages).SelectMany(pg => pg.Buttons))
        {
            if (!b.IsImage) continue;
            var path = b.Icon[4..];
            if (!File.Exists(path)) { b.Icon = ""; continue; }
            var key = Path.GetFileName(path);
            images[key] = Convert.ToBase64String(File.ReadAllBytes(path));
            b.Icon = "img:" + key;
        }
    }

    private static void UnpackImages(IEnumerable<Profile> profiles, Dictionary<string, string> images)
    {
        foreach (var b in profiles.SelectMany(p => p.Pages).SelectMany(pg => pg.Buttons))
        {
            if (!b.IsImage) continue;
            var key = b.Icon[4..];
            if (images.TryGetValue(key, out var data))
            {
                var ext = Path.GetExtension(key);
                var dest = Path.Combine(IconService.Folder, ActionItem.NewId() + (string.IsNullOrEmpty(ext) ? ".png" : ext));
                File.WriteAllBytes(dest, Convert.FromBase64String(data));
                b.Icon = "img:" + dest;
            }
            else if (!File.Exists(key))
            {
                b.Icon = "";
            }
        }
    }

    public static void ExportProfile(Profile profile, string file)
    {
        var copy = Json.Clone(profile);
        var pf = new ProfileFile { Profile = copy };
        PackImages(new[] { copy }, pf.Images);
        File.WriteAllText(file, Json.Serialize(pf, pretty: true));
    }

    /// <summary>Reads a profile file and gives the profile a new id so it never overwrites an existing one.</summary>
    public static Profile ImportProfile(string file)
    {
        var pf = Json.Deserialize<ProfileFile>(File.ReadAllText(file));
        if (pf == null || pf.Format != "sada-profile" || pf.Profile == null)
            throw new InvalidDataException(Localization.Loc.T("Err_BadFile"));
        UnpackImages(new[] { pf.Profile }, pf.Images);
        pf.Profile.Id = ActionItem.NewId();
        return pf.Profile;
    }

    public static void ExportBackup(string file)
    {
        var state = AppState.Current;
        state.FlushSaves();
        var b = new BackupFile
        {
            Settings = Json.Clone(state.Settings),
            Profiles = state.Profiles.Select(p => Json.Clone(p)).ToList(),
        };
        PackImages(b.Profiles, b.Images);
        File.WriteAllText(file, Json.Serialize(b, pretty: true));
    }

    public static BackupFile ReadBackup(string file)
    {
        var b = Json.Deserialize<BackupFile>(File.ReadAllText(file));
        if (b == null || b.Format != "sada-backup" || b.Profiles == null || b.Profiles.Count == 0)
            throw new InvalidDataException(Localization.Loc.T("Err_BadFile"));
        UnpackImages(b.Profiles, b.Images);
        return b;
    }
}

/// <summary>
/// Prepared for automatic updates: if an update feed URL is configured in Settings, the app can
/// check a small JSON manifest:  { "version": "1.1.0", "url": "https://.../SadaSetup-1.1.0.exe", "notes": "..." }
/// Nothing is contacted unless the user configures a feed and presses "Check for updates".
/// </summary>
public static class UpdateService
{
    public sealed record UpdateInfo(Version Version, string Url, string? Notes);

    public static Version CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);

    public static async Task<UpdateInfo?> CheckAsync(string feedUrl)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var json = await http.GetStringAsync(feedUrl);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var v = Version.Parse(root.GetProperty("version").GetString() ?? "0.0.0");
        var url = root.GetProperty("url").GetString() ?? "";
        var notes = root.TryGetProperty("notes", out var n) ? n.GetString() : null;
        return v > CurrentVersion ? new UpdateInfo(v, url, notes) : null;
    }
}
