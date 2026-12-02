using System.Collections.ObjectModel;
using Sada.Localization;
using Sada.Models;

namespace Sada.Services;

/// <summary>The starter profiles created on first run (and by "Restore defaults").</summary>
public static class DefaultData
{
    // VK codes used below
    private const int VK_C = 0x43, VK_D = 0x44, VK_M = 0x4D, VK_S = 0x53, VK_R = 0x52, VK_G = 0x47;
    private const int VK_PRIOR = 0x21, VK_NEXT = 0x22, VK_END = 0x23;

    private static ActionStep App(string target, string args = "", int delay = 0)
        => new() { Type = ActionType.OpenApplication, Target = target, Arguments = args, DelayMs = delay };

    private static ActionStep Web(string url) => new() { Type = ActionType.OpenWebsite, Target = url };

    private static ActionStep Vol(AudioTarget t, VolumeMode m, int v, string app = "")
        => new() { Type = ActionType.VolumeControl, AudioTarget = t, VolumeMode = m, Value = v, Target = app };

    private static ActionStep MicToggle() => new() { Type = ActionType.Mute, AudioTarget = AudioTarget.Microphone, MuteMode = MuteMode.Toggle };

    private static DeckButton Btn(string name, string glyph, string color, params ActionStep[] steps)
        => new() { Name = name, Icon = glyph, Color = color, Steps = new ObservableCollection<ActionStep>(steps) };

    private static T WithKey<T>(T item, HotkeyModifiers m, int vk) where T : ActionItem
    {
        item.Hotkey = HotkeyCombo.Of(m, vk);
        return item;
    }

    private const HotkeyModifiers WinAlt = HotkeyModifiers.Win | HotkeyModifiers.Alt;

    public static List<Profile> Create()
    {
        // ─────────── Gaming ───────────
        var youtube = WithKey(Btn("YouTube", "", "#EF4444", Web("https://www.youtube.com")), WinAlt, VK_M);
        var discord = WithKey(Btn("Discord", "", "#6366F1", App("discord://")), WinAlt, VK_D);
        var spotify = WithKey(Btn("Spotify", "", "#22C55E", App("spotify:")), WinAlt, VK_S);
        var mute = Btn("Mute Mic", "", "#F59E0B", MicToggle());
        var shot = Btn("Screenshot", "", "#0EA5E9", new ActionStep { Type = ActionType.Screenshot });
        var calc = WithKey(Btn("Calculator", "", "#64748B", App("calc.exe")), WinAlt, VK_C);
        var gameMode = WithKey(Btn("Game Mode", "", "#8B5CF6",
            App("discord://", delay: 1500),
            App("spotify:", delay: 1500),
            App("steam://open/games", delay: 500),
            Vol(AudioTarget.Application, VolumeMode.Set, 80, "Discord"),
            Vol(AudioTarget.Application, VolumeMode.Set, 40, "Spotify")), HotkeyModifiers.Control | HotkeyModifiers.Alt, VK_G);

        var gaming = new Profile { Name = Loc.T("Def_Gaming"), Glyph = "" };
        gaming.Pages.Add(new DeckPage
        {
            Name = Loc.T("Def_Main"),
            Buttons = new ObservableCollection<DeckButton> { youtube, discord, spotify, mute, shot, calc, gameMode },
        });
        gaming.Pages.Add(new DeckPage
        {
            Name = Loc.T("Def_Media"),
            Buttons = new ObservableCollection<DeckButton>
            {
                Btn("Play / Pause", "", "#14B8A6", new ActionStep { Type = ActionType.MediaKey, MediaKey = MediaKeyKind.PlayPause }),
                Btn("Previous", "", "#14B8A6", new ActionStep { Type = ActionType.MediaKey, MediaKey = MediaKeyKind.Previous }),
                Btn("Next", "", "#14B8A6", new ActionStep { Type = ActionType.MediaKey, MediaKey = MediaKeyKind.Next }),
                Btn("Volume +10", "", "#3B82F6", Vol(AudioTarget.SystemOutput, VolumeMode.Increase, 10)),
                Btn("Volume −10", "", "#3B82F6", Vol(AudioTarget.SystemOutput, VolumeMode.Decrease, 10)),
                Btn("Mute PC", "", "#EF4444", new ActionStep { Type = ActionType.Mute, AudioTarget = AudioTarget.SystemOutput }),
            },
        });
        gaming.Hotkeys.Add(WithKey(new HotkeyEntry { Name = Loc.T("Def_VolUp"), Steps = { Vol(AudioTarget.SystemOutput, VolumeMode.Increase, 5) } }, WinAlt, VK_PRIOR));
        gaming.Hotkeys.Add(WithKey(new HotkeyEntry { Name = Loc.T("Def_VolDown"), Steps = { Vol(AudioTarget.SystemOutput, VolumeMode.Decrease, 5) } }, WinAlt, VK_NEXT));
        gaming.Hotkeys.Add(WithKey(new HotkeyEntry { Name = Loc.T("Def_MicToggle"), Steps = { MicToggle() } }, WinAlt, VK_END));

        // ─────────── Streaming ───────────
        var streaming = new Profile { Name = Loc.T("Def_Streaming"), Glyph = "" };
        streaming.Pages.Add(new DeckPage
        {
            Name = Loc.T("Def_Main"),
            Buttons = new ObservableCollection<DeckButton>
            {
                Btn("Mute Mic", "", "#F59E0B", MicToggle()),
                Btn("Record", "", "#EF4444",
                    new ActionStep { Type = ActionType.KeyboardShortcut, Keys = HotkeyCombo.Of(WinAlt, VK_R) }),
                Btn("OBS", "", "#334155", App(@"%ProgramFiles%\obs-studio\bin\64bit\obs64.exe")),
                Btn("Discord", "", "#6366F1", App("discord://")),
                Btn("Sound FX", "", "#EC4899",
                    new ActionStep { Type = ActionType.PlayAudio, Target = @"%WINDIR%\Media\tada.wav", Value = 80 }),
                Btn("Screenshot", "", "#0EA5E9", new ActionStep { Type = ActionType.Screenshot }),
                Btn("Volume +10", "", "#3B82F6", Vol(AudioTarget.SystemOutput, VolumeMode.Increase, 10)),
                Btn("Volume −10", "", "#3B82F6", Vol(AudioTarget.SystemOutput, VolumeMode.Decrease, 10)),
            },
        });
        streaming.Hotkeys.Add(WithKey(new HotkeyEntry { Name = Loc.T("Def_MicToggle"), Steps = { MicToggle() } }, WinAlt, VK_END));

        // ─────────── Daily ───────────
        var daily = new Profile { Name = Loc.T("Def_Daily"), Glyph = "" };
        daily.Pages.Add(new DeckPage
        {
            Name = Loc.T("Def_Main"),
            Buttons = new ObservableCollection<DeckButton>
            {
                Btn("Browser", "", "#0EA5E9", Web("https://www.google.com")),
                WithKey(Btn("YouTube", "", "#EF4444", Web("https://www.youtube.com")), WinAlt, VK_M),
                WithKey(Btn("Calculator", "", "#64748B", App("calc.exe")), WinAlt, VK_C),
                Btn("Notepad", "", "#14B8A6", App("notepad.exe")),
                Btn("Explorer", "", "#F59E0B", App("explorer.exe")),
                Btn("Settings", "", "#64748B", App("ms-settings:")),
                Btn("Morning", "", "#8B5CF6",
                    Web("https://mail.google.com"),
                    Web("https://calendar.google.com"),
                    Web("https://www.youtube.com")),
            },
        });

        return new List<Profile> { gaming, streaming, daily };
    }
}
