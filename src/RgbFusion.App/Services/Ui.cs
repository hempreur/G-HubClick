using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using RgbFusion.Core.Color;
using RgbFusion.Core.Profiles;

namespace RgbFusion.App.Services;

/// <summary>Fonctions utilitaires d'interface.</summary>
public static class Ui
{
    public static Color ToMedia(this RgbColor c) => Color.FromRgb(c.R, c.G, c.B);
    public static RgbColor ToRgb(this Color c) => new(c.R, c.G, c.B);

    public static SolidColorBrush Brush(RgbColor c)
    {
        var b = new SolidColorBrush(c.ToMedia());
        b.Freeze();
        return b;
    }

    public static TextBlock Caption(string text, string? style = "FieldLabel")
    {
        var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        if (style != null) t.SetResourceReference(FrameworkElement.StyleProperty, style);
        return t;
    }

    public static Button MakeButton(string text, RoutedEventHandler click, string? style = null, string? tooltip = null)
    {
        var b = new Button { Content = text };
        if (style != null) b.SetResourceReference(FrameworkElement.StyleProperty, style);
        if (tooltip != null) b.ToolTip = tooltip;
        b.Click += click;
        return b;
    }

    public static CheckBox Switch(string text, bool value, Action<bool> changed)
    {
        var c = new CheckBox { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, IsChecked = value };
        c.SetResourceReference(FrameworkElement.StyleProperty, "Switch");
        c.Checked += (_, _) => changed(true);
        c.Unchecked += (_, _) => changed(false);
        return c;
    }

    /// <summary>Demande un texte à l'utilisateur dans une petite fenêtre modale.</summary>
    public static string? Prompt(Window? owner, string title, string message, string initial)
    {
        var box = new TextBox { Text = initial, Margin = new Thickness(0, 8, 0, 16), MinWidth = 320 };
        var ok = new Button { Content = "Valider", IsDefault = true };
        ok.SetResourceReference(FrameworkElement.StyleProperty, "AccentButton");
        var cancel = new Button { Content = "Annuler", IsCancel = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        var panel = new StackPanel { Margin = new Thickness(22) };
        panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(box);
        panel.Children.Add(buttons);
        var w = new Window
        {
            Title = title,
            Content = panel,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            Owner = owner,
            ShowInTaskbar = false,
        };
        w.SetResourceReference(Control.BackgroundProperty, "SurfaceBrush");
        w.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        ok.Click += (_, _) => w.DialogResult = true;
        w.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return w.ShowDialog() == true ? box.Text.Trim() : null;
    }

    public static bool Confirm(Window? owner, string title, string message)
        => MessageBox.Show(owner ?? Application.Current.MainWindow, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public static void Error(Window? owner, string message)
        => MessageBox.Show(owner ?? Application.Current.MainWindow, message, "RGB Fusion Studio", MessageBoxButton.OK, MessageBoxImage.Warning);

    public static Window? Owner => Application.Current?.MainWindow;

    /// <summary>Convertit un raccourci texte (« Ctrl+Alt+L ») en touche virtuelle et modificateurs Win32.</summary>
    public static bool TryGetHotkey(string gesture, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;
        if (!HotkeyParser.TryParse(gesture, out var mods, out var keyName)) return false;
        if (!Enum.TryParse<Key>(keyName, true, out var key))
        {
            if (keyName.Length == 1 && char.IsDigit(keyName[0])) key = Key.D0 + (keyName[0] - '0');
            else return false;
        }
        int vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0) return false;
        if (mods.HasFlag(HotkeyModifiers.Alt)) modifiers |= 0x1;
        if (mods.HasFlag(HotkeyModifiers.Ctrl)) modifiers |= 0x2;
        if (mods.HasFlag(HotkeyModifiers.Shift)) modifiers |= 0x4;
        if (mods.HasFlag(HotkeyModifiers.Win)) modifiers |= 0x8;
        modifiers |= 0x4000; // MOD_NOREPEAT
        virtualKey = (uint)vk;
        return true;
    }

    /// <summary>Construit un raccourci texte à partir d'une frappe (pour l'éditeur de raccourcis).</summary>
    public static string? GestureFromKeyEvent(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return null;
        var mods = HotkeyModifiers.None;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods |= HotkeyModifiers.Ctrl;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= HotkeyModifiers.Alt;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= HotkeyModifiers.Shift;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows)) mods |= HotkeyModifiers.Win;
        if (mods == HotkeyModifiers.None) return null;
        return HotkeyParser.Format(mods, key.ToString());
    }
}

/// <summary>Bascule entre les thèmes clair et sombre.</summary>
public static class ThemeManager
{
    public static void Apply(AppTheme theme)
    {
        var dicts = Application.Current.Resources.MergedDictionaries;
        var uri = new Uri($"pack://application:,,,/RGBFusionStudio;component/Themes/{(theme == AppTheme.Clair ? "Light" : "Dark")}.xaml", UriKind.Absolute);
        var existing = dicts.FirstOrDefault(d => d.Source != null && (d.Source.OriginalString.EndsWith("Dark.xaml") || d.Source.OriginalString.EndsWith("Light.xaml")));
        var replacement = new ResourceDictionary { Source = uri };
        if (existing != null) dicts[dicts.IndexOf(existing)] = replacement;
        else dicts.Insert(0, replacement);
    }
}
