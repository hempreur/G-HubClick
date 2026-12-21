using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using GHubClick.Core.Color;
using GHubClick.Core.Layout;

namespace GHubClick.App.Controls;

/// <summary>
/// Représentation fidèle du Logitech G213 Prodigy en disposition AZERTY.
/// Chaque touche prend la couleur de sa zone physique (5 zones) ; un clic sélectionne la zone entière.
/// </summary>
public sealed class KeyboardView : Viewbox
{
    private const double U = 40;
    private const double Margin0 = 22;
    private const double TopBar = 46;

    private readonly Canvas _canvas = new();
    private readonly SolidColorBrush[] _legend = new SolidColorBrush[G213Layout.ZoneCount];
    private readonly SolidColorBrush[] _rim = new SolidColorBrush[G213Layout.ZoneCount];
    private readonly SolidColorBrush[] _glow = new SolidColorBrush[G213Layout.ZoneCount];
    private readonly List<(Border Key, int Zone)> _keys = new();
    private readonly bool[] _selected = new bool[G213Layout.ZoneCount];
    private readonly bool[] _disabled = new bool[G213Layout.ZoneCount];
    private readonly TextBlock _badge = new();
    private readonly RgbColor[] _colors = new RgbColor[G213Layout.ZoneCount];
    private bool _initialized;

    public KeyboardView()
    {
        Stretch = Stretch.Uniform;
        StretchDirection = StretchDirection.Both;
        Child = _canvas;
        double width = G213Layout.TotalWidth * U + Margin0 * 2;
        double height = G213Layout.TotalHeight * U + Margin0 * 2 + TopBar;
        _canvas.Width = width;
        _canvas.Height = height;
        for (int i = 0; i < G213Layout.ZoneCount; i++)
        {
            _legend[i] = new SolidColorBrush(Colors.Gray);
            _rim[i] = new SolidColorBrush(Colors.Transparent);
            _glow[i] = new SolidColorBrush(Colors.Transparent);
        }
        Build(width, height);
    }

    /// <summary>Autorise la sélection des zones par clic.</summary>
    public bool SelectionEnabled { get; set; }

    /// <summary>Clic sur une zone : (index 0..4, touche Ctrl enfoncée).</summary>
    public event Action<int, bool>? ZoneClicked;

    public IReadOnlyList<bool> SelectedZones => _selected;

    public void SetSelection(IReadOnlyList<bool> selected)
    {
        for (int i = 0; i < _selected.Length; i++) _selected[i] = i < selected.Count && selected[i];
        RefreshBorders();
    }

    public void SetDisabledZones(IReadOnlyList<bool> enabled)
    {
        for (int i = 0; i < _disabled.Length; i++) _disabled[i] = i < enabled.Count && !enabled[i];
        foreach (var (key, zone) in _keys) key.Opacity = _disabled[zone - 1] ? 0.35 : 1;
    }

    /// <summary>Texte affiché en haut à droite (ex. « APERÇU »).</summary>
    public string Badge
    {
        get => _badge.Text;
        set => _badge.Text = value;
    }

    public void SetColors(IReadOnlyList<RgbColor> colors)
    {
        if (colors.Count < G213Layout.ZoneCount) return;
        for (int i = 0; i < G213Layout.ZoneCount; i++)
        {
            if (_initialized && _colors[i] == colors[i]) continue;
            _colors[i] = colors[i];
            var c = colors[i];
            double lum = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0;
            _legend[i].Color = lum < 0.08 ? Color.FromArgb(255, 58, 62, 74) : Color.FromRgb(c.R, c.G, c.B);
            _rim[i].Color = Color.FromArgb((byte)(40 + 140 * lum), c.R, c.G, c.B);
            _glow[i].Color = Color.FromArgb((byte)(170 * lum), c.R, c.G, c.B);
        }
        _initialized = true;
    }

    private void Build(double width, double height)
    {
        // Corps du clavier
        var body = new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(18),
            BorderThickness = new Thickness(1.5),
        };
        body.SetResourceReference(Border.BackgroundProperty, "KeyboardBodyBrush");
        body.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        _canvas.Children.Add(body);

        // Halo lumineux sous chaque zone (la lumière du G213 diffuse sous les touches)
        for (int z = 1; z <= G213Layout.ZoneCount; z++)
        {
            double minX = double.MaxValue, maxX = 0, minY = double.MaxValue, maxY = 0;
            foreach (var k in G213Layout.KeysInZone(z))
            {
                minX = Math.Min(minX, k.X); maxX = Math.Max(maxX, k.X + k.Width);
                minY = Math.Min(minY, k.Y); maxY = Math.Max(maxY, k.Y + k.Height);
            }
            var glow = new Rectangle
            {
                Width = (maxX - minX) * U,
                Height = (maxY - minY) * U,
                RadiusX = 14,
                RadiusY = 14,
                Fill = _glow[z - 1],
                Opacity = 0.55,
                Effect = new BlurEffect { Radius = 26, RenderingBias = RenderingBias.Performance },
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(glow, Margin0 + minX * U);
            Canvas.SetTop(glow, Margin0 + TopBar + minY * U);
            _canvas.Children.Add(glow);
        }

        // Bandeau supérieur : marque, voyants et touches multimédias (rétroéclairage non RGB)
        var brand = new TextBlock { Text = "G213 PRODIGY", FontSize = 15, FontWeight = FontWeights.Bold, Opacity = 0.7 };
        brand.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        Canvas.SetLeft(brand, Margin0 + 4);
        Canvas.SetTop(brand, 16);
        _canvas.Children.Add(brand);

        _badge.FontSize = 13;
        _badge.FontWeight = FontWeights.SemiBold;
        _badge.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        Canvas.SetLeft(_badge, Margin0 + 6.5 * U);
        Canvas.SetTop(_badge, 17);
        _canvas.Children.Add(_badge);

        string[] media = { "⏮", "⏯", "⏭", "■", "🔇" };
        for (int i = 0; i < media.Length; i++)
        {
            var m = new Border { Width = 26, Height = 20, CornerRadius = new CornerRadius(5), Opacity = 0.75, ToolTip = "Touche multimédia (rétroéclairage non RGB)" };
            m.SetResourceReference(Border.BackgroundProperty, "KeyCapBrush");
            m.Child = new TextBlock { Text = media[i], FontSize = 10, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Canvas.SetLeft(m, Margin0 + (18.5 + i * 0.8) * U);
            Canvas.SetTop(m, 14);
            _canvas.Children.Add(m);
        }

        // Touches
        foreach (var k in G213Layout.Keys)
        {
            int zone = k.Zone;
            var label = new TextBlock
            {
                Text = k.Label,
                FontSize = k.Label.Length > 4 ? 9 : (k.Label.Length > 2 ? 10 : 13),
                FontWeight = FontWeights.SemiBold,
                Foreground = _legend[zone - 1],
                HorizontalAlignment = k.Label.Length > 1 ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(k.Label.Length > 1 ? 6 : 0, 4, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var key = new Border
            {
                Width = k.Width * U - 4,
                Height = k.Height * U - 4,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1.2),
                BorderBrush = _rim[zone - 1],
                Child = label,
                Cursor = Cursors.Hand,
                ToolTip = $"{k.Label} — {G213Layout.ZoneNames[zone - 1]}",
            };
            key.SetResourceReference(Border.BackgroundProperty, "KeyCapBrush");
            key.MouseLeftButtonDown += (_, e) =>
            {
                if (!SelectionEnabled) return;
                ZoneClicked?.Invoke(zone - 1, Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
                e.Handled = true;
            };
            Canvas.SetLeft(key, Margin0 + k.X * U + 2);
            Canvas.SetTop(key, Margin0 + TopBar + k.Y * U + 2);
            _canvas.Children.Add(key);
            _keys.Add((key, zone));
        }
    }

    private void RefreshBorders()
    {
        var accent = TryFindResource("AccentBrush") as Brush ?? Brushes.Cyan;
        foreach (var (key, zone) in _keys)
        {
            bool sel = _selected[zone - 1];
            key.BorderBrush = sel ? accent : _rim[zone - 1];
            key.BorderThickness = new Thickness(sel ? 2.2 : 1.2);
        }
    }
}
