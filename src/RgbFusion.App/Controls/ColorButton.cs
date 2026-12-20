using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using RgbFusion.App.Services;
using RgbFusion.Core.Color;

namespace RgbFusion.App.Controls;

/// <summary>Pastille de couleur qui ouvre un sélecteur complet dans une fenêtre surgissante.</summary>
public sealed class ColorButton : Border
{
    private readonly Popup _popup = new() { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom };
    private readonly ColorPicker _picker = new();
    private readonly TextBlock _text = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(36, 0, 10, 0), FontSize = 12 };
    private readonly Border _dot = new() { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 0, 0, 0), BorderThickness = new Thickness(1) };
    private RgbColor _color;

    public ColorButton(RgbColor initial)
    {
        Height = 32;
        MinWidth = 120;
        CornerRadius = new CornerRadius(8);
        BorderThickness = new Thickness(1);
        Cursor = Cursors.Hand;
        HorizontalAlignment = HorizontalAlignment.Left;
        SetResourceReference(BackgroundProperty, "Surface2Brush");
        SetResourceReference(BorderBrushProperty, "LineBrush");
        _dot.SetResourceReference(BorderBrushProperty, "LineBrush");
        var grid = new Grid();
        grid.Children.Add(_dot);
        grid.Children.Add(_text);
        Child = grid;

        var host = new Border { Padding = new Thickness(14), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Child = _picker };
        host.SetResourceReference(BackgroundProperty, "SurfaceBrush");
        host.SetResourceReference(BorderBrushProperty, "LineBrush");
        _popup.Child = host;
        _popup.PlacementTarget = this;
        _picker.ColorChanged += c =>
        {
            SetColor(c);
            ColorChanged?.Invoke(c);
        };
        MouseLeftButtonUp += (_, _) =>
        {
            _picker.Color = _color;
            _popup.IsOpen = true;
        };
        MouseEnter += (_, _) => SetResourceReference(BorderBrushProperty, "AccentBrush");
        MouseLeave += (_, _) => SetResourceReference(BorderBrushProperty, "LineBrush");
        SetColor(initial);
    }

    public event Action<RgbColor>? ColorChanged;

    public RgbColor Color
    {
        get => _color;
        set => SetColor(value);
    }

    private void SetColor(RgbColor c)
    {
        _color = c;
        _dot.Background = new SolidColorBrush(c.ToMedia());
        _text.Text = c.ToHex();
        _text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
    }
}
