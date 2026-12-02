using System.Windows;

namespace Sada;

/// <summary>Swaps the color dictionary (index 0 of App.Resources) at runtime.</summary>
public static class ThemeManager
{
    public static readonly string[] Themes = { "Dark", "Midnight", "Light" };

    public static void Apply(string theme)
    {
        if (!Themes.Contains(theme)) theme = "Dark";
        var app = System.Windows.Application.Current;
        if (app == null) return;
        var dict = new ResourceDictionary { Source = new Uri($"pack://application:,,,/Themes/{theme}.xaml", UriKind.Absolute) };
        var merged = app.Resources.MergedDictionaries;
        if (merged.Count > 0) merged[0] = dict;
        else merged.Insert(0, dict);
    }
}
