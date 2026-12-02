using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace Sada.Localization;

/// <summary>
/// Runtime-switchable localization. XAML uses {l:L Key}; it binds to the indexer so every
/// text updates immediately when the language changes, without restarting the app.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc I { get; } = new();

    private string _lang = "en";

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? LanguageChanged;

    public string Language => _lang;
    public bool IsRtl => _lang == "ar";
    public FlowDirection Direction => IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    public string this[string key] => Strings.Get(_lang, key);

    public void SetLanguage(string lang)
    {
        lang = lang == "ar" ? "ar" : "en";
        _lang = lang;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRtl)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Direction)));
        LanguageChanged?.Invoke();
    }

    public static string T(string key) => I[key];
    public static string F(string key, params object[] args) => string.Format(I[key], args);
}

/// <summary>Usage in XAML: Text="{l:L Nav_Dashboard}"</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class LExtension : MarkupExtension
{
    public LExtension() { }
    public LExtension(string key) { Key = key; }

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding("[" + Key + "]") { Source = Loc.I, Mode = BindingMode.OneWay };
        return binding.ProvideValue(serviceProvider);
    }
}
