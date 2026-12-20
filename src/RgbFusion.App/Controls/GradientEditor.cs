using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using RgbFusion.App.Services;
using RgbFusion.Core.Color;

namespace RgbFusion.App.Controls;

/// <summary>
/// Éditeur de dégradé : cliquer sur la barre ajoute un arrêt, glisser un repère le déplace,
/// la pastille modifie sa couleur, « Retirer » le supprime (deux arrêts minimum).
/// </summary>
public sealed class GradientEditor : UserControl
{
    private readonly List<Stop> _stops = new();
    private readonly Border _bar = new() { Height = 26, CornerRadius = new CornerRadius(7), Cursor = Cursors.Cross, BorderThickness = new Thickness(1) };
    private readonly Canvas _handles = new() { Height = 16, Background = Brushes.Transparent };
    private readonly ColorButton _color = new(RgbColor.White);
    private readonly TextBlock _position = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0), FontSize = 12 };
    private int _selected;
    private int _dragging = -1;

    private sealed class Stop
    {
        public double Position;
        public RgbColor Color;
    }

    public GradientEditor(string serialized)
    {
        var root = new StackPanel { MinWidth = 220 };
        _bar.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        root.Children.Add(_bar);
        root.Children.Add(_handles);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        row.Children.Add(_color);
        _position.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        row.Children.Add(_position);
        var remove = Ui.MakeButton("Retirer", (_, _) => RemoveSelected(), tooltip: "Supprimer l'arrêt sélectionné");
        remove.Padding = new Thickness(10, 4, 10, 4);
        remove.Margin = new Thickness(0);
        row.Children.Add(remove);
        root.Children.Add(row);
        Content = root;

        Load(serialized);
        _bar.MouseLeftButtonDown += (_, e) =>
        {
            double x = Math.Clamp(e.GetPosition(_bar).X / Math.Max(1, _bar.ActualWidth), 0, 1);
            var g = ToGradient();
            _stops.Add(new Stop { Position = x, Color = g.Evaluate(x) });
            _selected = _stops.Count - 1;
            Commit();
        };
        _color.ColorChanged += c =>
        {
            if (_selected < 0 || _selected >= _stops.Count) return;
            _stops[_selected].Color = c;
            Commit();
        };
        _handles.SizeChanged += (_, _) => Render();
        _handles.MouseMove += (_, e) =>
        {
            if (_dragging < 0) return;
            _stops[_dragging].Position = Math.Clamp(e.GetPosition(_handles).X / Math.Max(1, _handles.ActualWidth), 0, 1);
            Commit();
        };
        _handles.MouseLeftButtonUp += (_, _) => { _dragging = -1; _handles.ReleaseMouseCapture(); };
    }

    public event Action<string>? GradientChanged;

    public string Value => ToGradient().Serialize();

    public void Load(string serialized)
    {
        _stops.Clear();
        var g = Gradient.TryParse(serialized, out var parsed) ? parsed : Gradient.FromColors(RgbColor.Black, RgbColor.White);
        foreach (var s in g.Stops) _stops.Add(new Stop { Position = s.Position, Color = s.Color });
        _selected = 0;
        Render();
    }

    private Gradient ToGradient() => new(_stops.Select(s => new Core.Color.GradientStop(s.Position, s.Color)));

    private void RemoveSelected()
    {
        if (_stops.Count <= 2 || _selected < 0 || _selected >= _stops.Count) return;
        _stops.RemoveAt(_selected);
        _selected = 0;
        Commit();
    }

    private void Commit()
    {
        Render();
        GradientChanged?.Invoke(Value);
    }

    private void Render()
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        foreach (var s in _stops.OrderBy(s => s.Position))
            brush.GradientStops.Add(new System.Windows.Media.GradientStop(s.Color.ToMedia(), s.Position));
        _bar.Background = brush;

        _handles.Children.Clear();
        double w = Math.Max(1, _handles.ActualWidth);
        for (int i = 0; i < _stops.Count; i++)
        {
            int index = i;
            var h = new Border
            {
                Width = 12,
                Height = 14,
                CornerRadius = new CornerRadius(0, 0, 6, 6),
                Background = new SolidColorBrush(_stops[i].Color.ToMedia()),
                BorderThickness = new Thickness(i == _selected ? 2.5 : 1),
                Cursor = Cursors.SizeWE,
            };
            h.SetResourceReference(Border.BorderBrushProperty, i == _selected ? "AccentBrush" : "TextDimBrush");
            h.MouseLeftButtonDown += (_, e) =>
            {
                _selected = index;
                _dragging = index;
                _handles.CaptureMouse();
                Render();
                e.Handled = true;
            };
            Canvas.SetLeft(h, _stops[i].Position * w - 6);
            _handles.Children.Add(h);
        }
        if (_selected >= 0 && _selected < _stops.Count)
        {
            _color.Color = _stops[_selected].Color;
            _position.Text = (_stops[_selected].Position * 100).ToString("0", CultureInfo.CurrentCulture) + " %";
        }
    }
}
