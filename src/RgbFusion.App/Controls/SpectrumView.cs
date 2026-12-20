using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using RgbFusion.App.Services;
using RgbFusion.Core.Audio;
using RgbFusion.Core.Color;

namespace RgbFusion.App.Controls;

/// <summary>Affichage du spectre audio analysé (niveaux agrégés uniquement).</summary>
public sealed class SpectrumView : FrameworkElement
{
    private AudioSnapshot _snapshot = AudioSnapshot.Silent;
    private long _lastBeat;
    private double _beatFlash;

    public SpectrumView()
    {
        Height = 140;
    }

    public void Update(AudioSnapshot s)
    {
        if (s.BeatCounter != _lastBeat) { _beatFlash = 1; _lastBeat = s.BeatCounter; }
        else _beatFlash *= 0.85;
        _snapshot = s;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var bg = TryFindResource("Surface2Brush") as Brush ?? Brushes.Black;
        var dim = TryFindResource("TextDimBrush") as Brush ?? Brushes.Gray;
        dc.DrawRoundedRectangle(bg, null, new Rect(0, 0, ActualWidth, ActualHeight), 10, 10);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var tf = new Typeface("Segoe UI");
        if (!_snapshot.IsActive || _snapshot.Bands.Count == 0)
        {
            var t = new FormattedText("Aucun son détecté — lancez une lecture audio sur le PC.", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, tf, 12, dim, dpi);
            dc.DrawText(t, new Point((ActualWidth - t.Width) / 2, (ActualHeight - t.Height) / 2));
            return;
        }
        IReadOnlyList<double> bands = _snapshot.Bands;
        double w = (ActualWidth - 20) / bands.Count;
        double h = ActualHeight - 34;
        for (int i = 0; i < bands.Count; i++)
        {
            double v = Math.Clamp(bands[i], 0, 1);
            var c = RgbColor.FromHsv(190 + 130.0 * i / bands.Count, 0.9, 1);
            var brush = new SolidColorBrush(c.ToMedia());
            brush.Freeze();
            dc.DrawRoundedRectangle(brush, null, new Rect(10 + i * w + 1, 10 + h * (1 - v), Math.Max(1, w - 2), Math.Max(1, h * v)), 2, 2);
        }
        string info = $"Basses {_snapshot.Bass * 100:0} %   Médiums {_snapshot.Mid * 100:0} %   Aigus {_snapshot.Treble * 100:0} %   Battements {_snapshot.BeatCounter}";
        dc.DrawText(new FormattedText(info, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, tf, 11, dim, dpi), new Point(12, ActualHeight - 20));
        if (_beatFlash > 0.05)
        {
            var accent = (TryFindResource("AccentBrush") as SolidColorBrush)?.Color ?? Colors.Cyan;
            var flash = new SolidColorBrush(Color.FromArgb((byte)(200 * _beatFlash), accent.R, accent.G, accent.B));
            dc.DrawEllipse(flash, null, new Point(ActualWidth - 18, ActualHeight - 14), 6, 6);
        }
    }
}
