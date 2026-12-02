using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sada.Localization;

namespace Sada.Views;

/// <summary>Base window with Sada's own title bar (WindowChrome), theme and RTL support.</summary>
public class SadaWindow : Window
{
    public static readonly DependencyProperty CaptionBackgroundProperty = DependencyProperty.Register(
        nameof(CaptionBackground), typeof(Brush), typeof(SadaWindow), new PropertyMetadata(Brushes.Transparent));

    public static readonly DependencyProperty LogoVisibilityProperty = DependencyProperty.Register(
        nameof(LogoVisibility), typeof(Visibility), typeof(SadaWindow), new PropertyMetadata(Visibility.Visible));

    public Brush CaptionBackground
    {
        get => (Brush)GetValue(CaptionBackgroundProperty);
        set => SetValue(CaptionBackgroundProperty, value);
    }

    public Visibility LogoVisibility
    {
        get => (Visibility)GetValue(LogoVisibilityProperty);
        set => SetValue(LogoVisibilityProperty, value);
    }

    public SadaWindow()
    {
        SetResourceReference(StyleProperty, "SadaWindowStyle");
        FlowDirection = Loc.I.Direction;
        Loc.I.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => Loc.I.LanguageChanged -= OnLanguageChanged;

        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => SystemCommands.CloseWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand, (_, _) => SystemCommands.MinimizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MaximizeWindowCommand, (_, _) => SystemCommands.MaximizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.RestoreWindowCommand, (_, _) => SystemCommands.RestoreWindow(this)));
    }

    private void OnLanguageChanged() => FlowDirection = Loc.I.Direction;

    /// <summary>Owner for dialogs: the main window if it is visible.</summary>
    public static Window? DialogOwner()
    {
        var w = System.Windows.Application.Current?.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive)
                ?? System.Windows.Application.Current?.MainWindow;
        return w is { IsVisible: true } ? w : null;
    }
}

/// <summary>Themed message boxes and text prompts built in code.</summary>
public static class Dialogs
{
    private static SadaWindow Create(string title, double width)
    {
        var owner = SadaWindow.DialogOwner();
        return new SadaWindow
        {
            Title = title,
            Width = width,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = owner == null,
            Owner = owner,
            WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
        };
    }

    private static StackPanel Buttons(params Button[] buttons)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        foreach (var b in buttons)
        {
            b.Margin = new Thickness(8, 0, 0, 0);
            b.MinWidth = 90;
            panel.Children.Add(b);
        }
        return panel;
    }

    private static TextBlock Message(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        FontSize = 14,
        LineHeight = 22,
    };

    public static bool Confirm(string title, string message, bool danger = false, string? okText = null)
    {
        var w = Create(title, 440);
        bool result = false;
        var ok = new Button { Content = okText ?? Loc.T("Btn_OK"), IsDefault = true };
        ok.SetResourceReference(FrameworkElement.StyleProperty, danger ? "DangerButton" : "PrimaryButton");
        var cancel = new Button { Content = Loc.T("Btn_Cancel"), IsCancel = true };
        ok.Click += (_, _) => { result = true; w.Close(); };
        cancel.Click += (_, _) => w.Close();
        var root = new StackPanel { Margin = new Thickness(24, 8, 24, 22) };
        root.Children.Add(Message(message));
        root.Children.Add(Buttons(cancel, ok));
        w.Content = root;
        w.ShowDialog();
        return result;
    }

    public static void Info(string title, string message)
    {
        var w = Create(title, 440);
        var ok = new Button { Content = Loc.T("Btn_OK"), IsDefault = true, IsCancel = true };
        ok.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        ok.Click += (_, _) => w.Close();
        var root = new StackPanel { Margin = new Thickness(24, 8, 24, 22) };
        root.Children.Add(Message(message));
        root.Children.Add(Buttons(ok));
        w.Content = root;
        w.ShowDialog();
    }

    public static string? Prompt(string title, string label, string initial = "")
    {
        var w = Create(title, 420);
        string? result = null;
        var box = new TextBox { Text = initial, Margin = new Thickness(0, 6, 0, 0) };
        var ok = new Button { Content = Loc.T("Btn_Save"), IsDefault = true };
        ok.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        var cancel = new Button { Content = Loc.T("Btn_Cancel"), IsCancel = true };
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(box.Text)) { box.Focus(); return; }
            result = box.Text.Trim();
            w.Close();
        };
        cancel.Click += (_, _) => w.Close();
        var root = new StackPanel { Margin = new Thickness(24, 8, 24, 22) };
        var lbl = new TextBlock { Text = label };
        lbl.SetResourceReference(FrameworkElement.StyleProperty, "Muted");
        root.Children.Add(lbl);
        root.Children.Add(box);
        root.Children.Add(Buttons(cancel, ok));
        w.Content = root;
        w.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        w.ShowDialog();
        return result;
    }
}
