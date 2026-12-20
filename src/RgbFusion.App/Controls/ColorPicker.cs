using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MColor = System.Windows.Media.Color;
using RgbFusion.App.Services;
using RgbFusion.Core.Color;

namespace RgbFusion.App.Controls;

/// <summary>
/// Sélecteur de couleur 24 bits (16,8 millions de couleurs) : carré saturation/valeur, barre de teinte,
/// saisie HEX, RGB et HSV, palettes favorites et couleurs récentes.
/// </summary>
public sealed class ColorPicker : UserControl
{
    private double _h, _s = 1, _v = 1;
    private bool _updating;
    private readonly Rectangle _hueLayer = new();
    private readonly Canvas _svCanvas = new() { Width = 220, Height = 150, ClipToBounds = true, Background = Brushes.Transparent };
    private readonly Ellipse _svThumb = new() { Width = 14, Height = 14, Stroke = Brushes.White, StrokeThickness = 2.5, IsHitTestVisible = false };
    private readonly Canvas _hueCanvas = new() { Width = 220, Height = 16, Background = Brushes.Transparent };
    private readonly Border _hueThumb = new() { Width = 6, Height = 20, CornerRadius = new CornerRadius(3), BorderBrush = Brushes.White, BorderThickness = new Thickness(2), IsHitTestVisible = false };
    private readonly Border _swatch = new() { Width = 46, Height = 46, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1) };
    private readonly TextBox _hex = new() { Width = 96 };
    private readonly TextBox _r = new() { Width = 52 }, _g = new() { Width = 52 }, _b = new() { Width = 52 };
    private readonly TextBox _hh = new() { Width = 52 }, _ss = new() { Width = 52 }, _vv = new() { Width = 52 };
    private readonly ComboBox _palettes = new() { Width = 150, Margin = new Thickness(0, 0, 6, 0) };
    private readonly WrapPanel _paletteSwatches = new();
    private readonly WrapPanel _recent = new();

    public ColorPicker()
    {
        var root = new StackPanel();

        // Carré saturation / valeur
        var white = new LinearGradientBrush(Colors.White, MColor.FromArgb(0, 255, 255, 255), 0);
        var black = new LinearGradientBrush(MColor.FromArgb(0, 0, 0, 0), Colors.Black, 90);
        var svBorder = new Border { CornerRadius = new CornerRadius(8), ClipToBounds = true, Width = 220, Height = 150, HorizontalAlignment = HorizontalAlignment.Left, Cursor = Cursors.Cross };
        var svGrid = new Grid();
        _hueLayer.Fill = Brushes.Red;
        svGrid.Children.Add(_hueLayer);
        svGrid.Children.Add(new Rectangle { Fill = white });
        svGrid.Children.Add(new Rectangle { Fill = black });
        _svCanvas.Children.Add(_svThumb);
        svGrid.Children.Add(_svCanvas);
        svBorder.Child = svGrid;
        svBorder.MouseLeftButtonDown += (_, e) => { svBorder.CaptureMouse(); PickSv(e.GetPosition(_svCanvas)); };
        svBorder.MouseMove += (_, e) => { if (svBorder.IsMouseCaptured) PickSv(e.GetPosition(_svCanvas)); };
        svBorder.MouseLeftButtonUp += (_, _) => { svBorder.ReleaseMouseCapture(); CommitRecent(); };
        root.Children.Add(svBorder);

        // Barre de teinte
        var hueBrush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i <= 6; i++) hueBrush.GradientStops.Add(new System.Windows.Media.GradientStop(RgbColor.FromHsv(i * 60, 1, 1).ToMedia(), i / 6.0));
        var hueRect = new Border { Background = hueBrush, CornerRadius = new CornerRadius(8), Width = 220, Height = 16 };
        var hueHost = new Grid { Width = 220, Height = 20, Margin = new Thickness(0, 10, 0, 10), HorizontalAlignment = HorizontalAlignment.Left, Cursor = Cursors.Hand };
        hueHost.Children.Add(hueRect);
        _hueCanvas.Children.Add(_hueThumb);
        hueHost.Children.Add(_hueCanvas);
        hueHost.MouseLeftButtonDown += (_, e) => { hueHost.CaptureMouse(); PickHue(e.GetPosition(_hueCanvas)); };
        hueHost.MouseMove += (_, e) => { if (hueHost.IsMouseCaptured) PickHue(e.GetPosition(_hueCanvas)); };
        hueHost.MouseLeftButtonUp += (_, _) => { hueHost.ReleaseMouseCapture(); CommitRecent(); };
        root.Children.Add(hueHost);

        // Aperçu + HEX
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        _swatch.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        row.Children.Add(_swatch);
        var hexPanel = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
        hexPanel.Children.Add(Ui.Caption("HEX"));
        hexPanel.Children.Add(_hex);
        row.Children.Add(hexPanel);
        root.Children.Add(row);

        root.Children.Add(Triple("R", _r, "G", _g, "B", _b));
        root.Children.Add(Triple("T (°)", _hh, "S (%)", _ss, "V (%)", _vv));

        Hook(_hex, ApplyHex);
        foreach (var t in new[] { _r, _g, _b }) Hook(t, ApplyRgb);
        foreach (var t in new[] { _hh, _ss, _vv }) Hook(t, ApplyHsv);

        // Palettes favorites
        root.Children.Add(Ui.Caption("Palettes favorites"));
        var palRow = new StackPanel { Orientation = Orientation.Horizontal };
        palRow.Children.Add(_palettes);
        var add = Ui.MakeButton("+", (_, _) => AddToPalette(), tooltip: "Ajouter la couleur actuelle à la palette");
        add.Padding = new Thickness(10, 4, 10, 4);
        palRow.Children.Add(add);
        var newPal = Ui.MakeButton("Nouvelle", (_, _) => NewPalette(), tooltip: "Créer une palette");
        newPal.Padding = new Thickness(10, 4, 10, 4);
        palRow.Children.Add(newPal);
        root.Children.Add(palRow);
        _paletteSwatches.Margin = new Thickness(0, 2, 0, 0);
        root.Children.Add(_paletteSwatches);
        root.Children.Add(Ui.Caption("Couleurs récentes"));
        root.Children.Add(_recent);
        _palettes.SelectionChanged += (_, _) => RefreshPaletteSwatches();

        Content = root;
        Loaded += (_, _) => { RefreshPalettes(); RefreshRecent(); UpdateVisuals(); };
    }

    private static StackPanel Triple(string l1, TextBox t1, string l2, TextBox t2, string l3, TextBox t3)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (l, t) in new[] { (l1, t1), (l2, t2), (l3, t3) })
        {
            var s = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            s.Children.Add(Ui.Caption(l));
            s.Children.Add(t);
            p.Children.Add(s);
        }
        return p;
    }

    private static void Hook(TextBox box, Action apply)
    {
        box.LostFocus += (_, _) => apply();
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { apply(); e.Handled = true; } };
    }

    /// <summary>Déclenché à chaque modification (y compris pendant le glisser).</summary>
    public event Action<RgbColor>? ColorChanged;

    public RgbColor Color
    {
        get => RgbColor.FromHsv(_h, _s, _v);
        set
        {
            var hsv = value.ToHsv();
            // Conserve la teinte courante pour les gris (teinte indéfinie).
            if (hsv.S > 0.001 && hsv.V > 0.001) _h = hsv.H;
            _s = hsv.S;
            _v = hsv.V;
            UpdateVisuals();
        }
    }

    private void PickSv(Point p)
    {
        _s = Math.Clamp(p.X / _svCanvas.Width, 0, 1);
        _v = 1 - Math.Clamp(p.Y / _svCanvas.Height, 0, 1);
        Changed();
    }

    private void PickHue(Point p)
    {
        _h = Math.Clamp(p.X / _hueCanvas.Width, 0, 1) * 359.9;
        Changed();
    }

    private void ApplyHex()
    {
        if (_updating) return;
        if (RgbColor.TryParseHex(_hex.Text, out var c)) { Color = c; Changed(); CommitRecent(); }
        else UpdateVisuals();
    }

    private void ApplyRgb()
    {
        if (_updating) return;
        if (byte.TryParse(_r.Text, out var r) && byte.TryParse(_g.Text, out var g) && byte.TryParse(_b.Text, out var b))
        {
            Color = new RgbColor(r, g, b);
            Changed();
            CommitRecent();
        }
        else UpdateVisuals();
    }

    private void ApplyHsv()
    {
        if (_updating) return;
        if (double.TryParse(_hh.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var h)
            && double.TryParse(_ss.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var s)
            && double.TryParse(_vv.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var v))
        {
            _h = ((h % 360) + 360) % 360;
            _s = Math.Clamp(s / 100, 0, 1);
            _v = Math.Clamp(v / 100, 0, 1);
            Changed();
            CommitRecent();
        }
        else UpdateVisuals();
    }

    private void Changed()
    {
        UpdateVisuals();
        ColorChanged?.Invoke(Color);
    }

    private void UpdateVisuals()
    {
        _updating = true;
        var c = Color;
        _hueLayer.Fill = new SolidColorBrush(RgbColor.FromHsv(_h, 1, 1).ToMedia());
        Canvas.SetLeft(_svThumb, _s * _svCanvas.Width - 7);
        Canvas.SetTop(_svThumb, (1 - _v) * _svCanvas.Height - 7);
        Canvas.SetLeft(_hueThumb, _h / 360 * _hueCanvas.Width - 3);
        Canvas.SetTop(_hueThumb, -2);
        _swatch.Background = new SolidColorBrush(c.ToMedia());
        if (!_hex.IsKeyboardFocused) _hex.Text = c.ToHex();
        if (!_r.IsKeyboardFocused) _r.Text = c.R.ToString();
        if (!_g.IsKeyboardFocused) _g.Text = c.G.ToString();
        if (!_b.IsKeyboardFocused) _b.Text = c.B.ToString();
        if (!_hh.IsKeyboardFocused) _hh.Text = Math.Round(_h).ToString(CultureInfo.CurrentCulture);
        if (!_ss.IsKeyboardFocused) _ss.Text = Math.Round(_s * 100).ToString(CultureInfo.CurrentCulture);
        if (!_vv.IsKeyboardFocused) _vv.Text = Math.Round(_v * 100).ToString(CultureInfo.CurrentCulture);
        _updating = false;
    }

    // ----------------------------------------------------------- palettes et récents

    private void RefreshPalettes()
    {
        var settings = AppServices.Instance.Settings;
        int index = Math.Max(0, _palettes.SelectedIndex);
        _palettes.Items.Clear();
        foreach (var p in settings.Palettes) _palettes.Items.Add(p.Name);
        if (_palettes.Items.Count > 0) _palettes.SelectedIndex = Math.Min(index, _palettes.Items.Count - 1);
        RefreshPaletteSwatches();
    }

    private void RefreshPaletteSwatches()
    {
        _paletteSwatches.Children.Clear();
        var settings = AppServices.Instance.Settings;
        if (_palettes.SelectedIndex < 0 || _palettes.SelectedIndex >= settings.Palettes.Count) return;
        var palette = settings.Palettes[_palettes.SelectedIndex];
        foreach (var hex in palette.Colors.ToList())
        {
            var sw = MakeSwatch(hex);
            sw.ToolTip = hex + " — clic droit pour retirer";
            sw.MouseRightButtonUp += (_, e) =>
            {
                palette.Colors.Remove(hex);
                AppServices.Instance.SaveSettings();
                RefreshPaletteSwatches();
                e.Handled = true;
            };
            _paletteSwatches.Children.Add(sw);
        }
    }

    private Border MakeSwatch(string hex)
    {
        var c = RgbColor.TryParseHex(hex, out var parsed) ? parsed : RgbColor.Black;
        var b = new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(0, 0, 5, 5),
            Background = new SolidColorBrush(c.ToMedia()),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            ToolTip = hex,
        };
        b.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        b.MouseLeftButtonUp += (_, _) => { Color = c; Changed(); };
        return b;
    }

    private void AddToPalette()
    {
        var settings = AppServices.Instance.Settings;
        if (_palettes.SelectedIndex < 0 || _palettes.SelectedIndex >= settings.Palettes.Count) { NewPalette(); return; }
        var palette = settings.Palettes[_palettes.SelectedIndex];
        string hex = Color.ToHex();
        if (!palette.Colors.Contains(hex)) palette.Colors.Add(hex);
        AppServices.Instance.SaveSettings();
        RefreshPaletteSwatches();
    }

    private void NewPalette()
    {
        var name = Ui.Prompt(Window.GetWindow(this), "Nouvelle palette", "Nom de la palette :", "Ma palette");
        if (string.IsNullOrWhiteSpace(name)) return;
        var settings = AppServices.Instance.Settings;
        settings.Palettes.Add(new ColorPalette { Name = name, Colors = { Color.ToHex() } });
        AppServices.Instance.SaveSettings();
        RefreshPalettes();
        _palettes.SelectedIndex = _palettes.Items.Count - 1;
    }

    private void CommitRecent()
    {
        var settings = AppServices.Instance.Settings;
        string hex = Color.ToHex();
        settings.RecentColors.Remove(hex);
        settings.RecentColors.Insert(0, hex);
        while (settings.RecentColors.Count > 12) settings.RecentColors.RemoveAt(settings.RecentColors.Count - 1);
        RefreshRecent();
    }

    private void RefreshRecent()
    {
        _recent.Children.Clear();
        foreach (var hex in AppServices.Instance.Settings.RecentColors) _recent.Children.Add(MakeSwatch(hex));
    }
}
