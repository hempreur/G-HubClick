using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GHubClick.App.Services;
using GHubClick.Core.Animation;
using GHubClick.Core.Color;
using GHubClick.Core.Effects;
using GHubClick.Core.Layout;

namespace GHubClick.App.Controls;

/// <summary>
/// Timeline interactive : une piste par zone, images clés déplaçables (temps et zone), superpositions d'effets
/// redimensionnables, règle cliquable et tête de lecture.
/// Double-clic sur une piste : ajoute une image clé. Glisser : déplace la sélection. Ctrl+clic : sélection multiple.
/// </summary>
public sealed class TimelineControl : FrameworkElement
{
    private const double HeaderWidth = 118;
    private const double RulerHeight = 30;
    private const double TrackHeight = 46;
    private const double OverlayHeight = 22;
    private const double KeySize = 9;

    private CustomAnimation? _anim;
    private readonly HashSet<string> _selection = new();
    private string? _selectedOverlay;
    private double _playhead;

    // État du glisser
    private enum DragKind { None, Keys, Seek, OverlayMove, OverlayStart, OverlayEnd }
    private DragKind _drag;
    private Point _dragOrigin;
    private double _appliedDt;
    private int _appliedDz;
    private double _overlayStartOrig, _overlayEndOrig;
    private bool _changeStarted;

    public TimelineControl()
    {
        Focusable = true;
        ClipToBounds = true;
        Cursor = Cursors.Arrow;
    }

    /// <summary>Couleur utilisée pour les nouvelles images clés.</summary>
    public RgbColor NewKeyColor { get; set; } = new(0, 229, 255);

    public IReadOnlyCollection<string> Selection => _selection;
    public string? SelectedOverlay => _selectedOverlay;

    public event Action? BeforeChange;
    public event Action? Changed;
    public event Action? SelectionChanged;
    public event Action<double>? SeekRequested;

    public void SetAnimation(CustomAnimation anim)
    {
        _anim = anim;
        _selection.RemoveWhere(id => !anim.Tracks.SelectMany(t => t.Keyframes).Any(k => k.Id == id));
        if (_selectedOverlay != null && anim.Overlays.All(o => o.Id != _selectedOverlay)) _selectedOverlay = null;
        InvalidateMeasure();
        InvalidateVisual();
    }

    public void SetPlayhead(double localTime)
    {
        if (Math.Abs(localTime - _playhead) < 1e-4) return;
        _playhead = localTime;
        InvalidateVisual();
    }

    public void Select(IEnumerable<string> ids)
    {
        _selection.Clear();
        foreach (var id in ids) _selection.Add(id);
        _selectedOverlay = null;
        InvalidateVisual();
        SelectionChanged?.Invoke();
    }

    public void SelectOverlay(string? id)
    {
        _selectedOverlay = id;
        _selection.Clear();
        InvalidateVisual();
        SelectionChanged?.Invoke();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        int overlays = _anim?.Overlays.Count ?? 0;
        double h = RulerHeight + TrackHeight * G213Layout.ZoneCount + (overlays > 0 ? 8 + overlays * (OverlayHeight + 4) : 0) + 6;
        double w = double.IsInfinity(availableSize.Width) ? 800 : availableSize.Width;
        return new Size(w, h);
    }

    private double PixelsPerSecond => _anim is null ? 1 : Math.Max(1, (ActualWidth - HeaderWidth - 16) / _anim.Duration);
    private double TimeToX(double t) => HeaderWidth + t * PixelsPerSecond;
    private double XToTime(double x) => _anim is null ? 0 : Math.Clamp((x - HeaderWidth) / PixelsPerSecond, 0, _anim.Duration);
    private static double TrackTop(int zone) => RulerHeight + (zone - 1) * TrackHeight;
    private double OverlayTop(int index) => RulerHeight + TrackHeight * G213Layout.ZoneCount + 8 + index * (OverlayHeight + 4);

    private static double Snap(double t) => Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) ? t : Math.Round(t / 0.05) * 0.05;

    private Brush Res(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

    protected override void OnRender(DrawingContext dc)
    {
        var bg = Res("SurfaceBrush", Brushes.Black);
        var line = Res("LineBrush", Brushes.DimGray);
        var text = Res("TextBrush", Brushes.White);
        var dim = Res("TextDimBrush", Brushes.Gray);
        var accent = Res("AccentBrush", Brushes.Cyan);
        var surface2 = Res("Surface2Brush", Brushes.Black);
        var linePen = new Pen(line, 1);
        dc.DrawRectangle(bg, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (_anim is null) return;

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface("Segoe UI");
        FormattedText Txt(string s, Brush b, double size = 11)
            => new(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, size, b, dpi);

        // Règle graduée
        dc.DrawRectangle(surface2, null, new Rect(0, 0, ActualWidth, RulerHeight));
        double step = NiceStep(_anim.Duration, (ActualWidth - HeaderWidth) / 70);
        for (double t = 0; t <= _anim.Duration + 1e-9; t += step)
        {
            double x = TimeToX(t);
            dc.DrawLine(linePen, new Point(x, RulerHeight - 8), new Point(x, RulerHeight));
            dc.DrawText(Txt(t.ToString(step < 1 ? "0.##" : "0", CultureInfo.CurrentCulture) + " s", dim, 10), new Point(x + 3, 6));
        }
        dc.DrawText(Txt("Temps", dim, 10), new Point(10, 8));

        // Pistes
        for (int z = 1; z <= G213Layout.ZoneCount; z++)
        {
            double top = TrackTop(z);
            var track = _anim.Track(z);
            dc.DrawLine(linePen, new Point(0, top), new Point(ActualWidth, top));
            dc.DrawText(Txt($"Zone {z}", track.Muted ? dim : text, 12), new Point(12, top + 8));
            dc.DrawText(Txt(ShortZone(z) + (track.Muted ? " (muette)" : ""), dim, 10), new Point(12, top + 25));

            // Bande d'aperçu des couleurs interpolées
            int samples = (int)Math.Clamp((ActualWidth - HeaderWidth) / 3, 20, 400);
            double w = (TimeToX(_anim.Duration) - HeaderWidth) / samples;
            for (int i = 0; i < samples; i++)
            {
                double t = _anim.Duration * (i + 0.5) / samples;
                var c = track.Evaluate(t);
                var brush = new SolidColorBrush(c.ToMedia());
                brush.Freeze();
                dc.DrawRectangle(brush, null, new Rect(HeaderWidth + i * w, top + 14, w + 0.6, TrackHeight - 28));
            }

            foreach (var k in track.Keyframes)
            {
                double x = TimeToX(k.Time);
                double y = top + TrackHeight / 2;
                bool sel = _selection.Contains(k.Id);
                var geo = new StreamGeometry();
                using (var g = geo.Open())
                {
                    g.BeginFigure(new Point(x, y - KeySize), true, true);
                    g.LineTo(new Point(x + KeySize, y), true, false);
                    g.LineTo(new Point(x, y + KeySize), true, false);
                    g.LineTo(new Point(x - KeySize, y), true, false);
                }
                geo.Freeze();
                var fill = new SolidColorBrush(k.ParsedColor.ToMedia());
                fill.Freeze();
                dc.DrawGeometry(fill, new Pen(sel ? accent : text, sel ? 3 : 1.4), geo);
            }
        }
        double tracksBottom = TrackTop(G213Layout.ZoneCount + 1);
        dc.DrawLine(linePen, new Point(0, tracksBottom), new Point(ActualWidth, tracksBottom));
        dc.DrawLine(linePen, new Point(HeaderWidth, 0), new Point(HeaderWidth, tracksBottom));

        // Superpositions
        for (int i = 0; i < _anim.Overlays.Count; i++)
        {
            var o = _anim.Overlays[i];
            double top = OverlayTop(i);
            var name = EffectLibrary.Find(o.EffectId)?.Name ?? o.EffectId;
            double x0 = TimeToX(o.Start), x1 = Math.Max(x0 + 6, TimeToX(o.End));
            bool sel = o.Id == _selectedOverlay;
            dc.DrawRoundedRectangle(Res("AccentSoftBrush", Brushes.Teal), new Pen(sel ? accent : line, sel ? 2 : 1), new Rect(x0, top, x1 - x0, OverlayHeight), 6, 6);
            dc.DrawText(Txt("✦ " + name, sel ? accent : text, 11), new Point(x0 + 8, top + 3));
            dc.DrawText(Txt("Superposition", dim, 10), new Point(12, top + 4));
        }

        // Tête de lecture
        double px = TimeToX(Math.Clamp(_playhead, 0, _anim.Duration));
        dc.DrawLine(new Pen(accent, 2), new Point(px, 0), new Point(px, ActualHeight));
        var head = new StreamGeometry();
        using (var g = head.Open())
        {
            g.BeginFigure(new Point(px - 7, 0), true, true);
            g.LineTo(new Point(px + 7, 0), true, false);
            g.LineTo(new Point(px, 10), true, false);
        }
        head.Freeze();
        dc.DrawGeometry(accent, null, head);
    }

    private static string ShortZone(int z) => z switch
    {
        1 => "Bloc gauche",
        2 => "Bloc central",
        3 => "Bloc droit",
        4 => "Navigation",
        _ => "Pavé num.",
    };

    private static double NiceStep(double duration, double maxTicks)
    {
        double raw = duration / Math.Max(1, maxTicks);
        foreach (var s in new[] { 0.05, 0.1, 0.25, 0.5, 1, 2, 5, 10, 15, 30, 60, 120 })
            if (s >= raw) return s;
        return 300;
    }

    // ---------------------------------------------------------------- souris

    private (AnimationTrack Track, Keyframe Key)? HitKey(Point p)
    {
        if (_anim is null) return null;
        for (int z = G213Layout.ZoneCount; z >= 1; z--)
        {
            double y = TrackTop(z) + TrackHeight / 2;
            if (Math.Abs(p.Y - y) > KeySize + 3) continue;
            foreach (var k in _anim.Track(z).Keyframes.AsEnumerable().Reverse())
                if (Math.Abs(p.X - TimeToX(k.Time)) <= KeySize + 3) return (_anim.Track(z), k);
        }
        return null;
    }

    private (AnimationOverlay Overlay, DragKind Part)? HitOverlay(Point p)
    {
        if (_anim is null) return null;
        for (int i = 0; i < _anim.Overlays.Count; i++)
        {
            var o = _anim.Overlays[i];
            double top = OverlayTop(i);
            if (p.Y < top || p.Y > top + OverlayHeight) continue;
            double x0 = TimeToX(o.Start), x1 = Math.Max(x0 + 6, TimeToX(o.End));
            if (Math.Abs(p.X - x0) <= 5) return (o, DragKind.OverlayStart);
            if (Math.Abs(p.X - x1) <= 5) return (o, DragKind.OverlayEnd);
            if (p.X > x0 && p.X < x1) return (o, DragKind.OverlayMove);
        }
        return null;
    }

    private int ZoneAt(double y) => (int)Math.Clamp(Math.Floor((y - RulerHeight) / TrackHeight) + 1, 1, G213Layout.ZoneCount);

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (_anim is null) return;
        Focus();
        var p = e.GetPosition(this);
        _dragOrigin = p;
        _changeStarted = false;
        _appliedDt = 0;
        _appliedDz = 0;

        if (p.Y < RulerHeight)
        {
            _drag = DragKind.Seek;
            SeekRequested?.Invoke(XToTime(p.X));
            CaptureMouse();
            return;
        }

        var hit = HitKey(p);
        if (hit != null)
        {
            var id = hit.Value.Key.Id;
            bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            if (ctrl)
            {
                if (!_selection.Remove(id)) _selection.Add(id);
            }
            else if (!_selection.Contains(id))
            {
                _selection.Clear();
                _selection.Add(id);
            }
            _selectedOverlay = null;
            _drag = DragKind.Keys;
            CaptureMouse();
            InvalidateVisual();
            SelectionChanged?.Invoke();
            return;
        }

        var ov = HitOverlay(p);
        if (ov != null)
        {
            _selectedOverlay = ov.Value.Overlay.Id;
            _selection.Clear();
            _drag = ov.Value.Part;
            _overlayStartOrig = ov.Value.Overlay.Start;
            _overlayEndOrig = ov.Value.Overlay.End;
            CaptureMouse();
            InvalidateVisual();
            SelectionChanged?.Invoke();
            return;
        }

        if (p.X > HeaderWidth && p.Y < TrackTop(G213Layout.ZoneCount + 1))
        {
            if (e.ClickCount == 2)
            {
                BeforeChange?.Invoke();
                var k = AnimationEditing.AddKeyframe(_anim, ZoneAt(p.Y), Snap(XToTime(p.X)), NewKeyColor);
                Select(new[] { k.Id });
                Changed?.Invoke();
                InvalidateVisual();
                return;
            }
            _selection.Clear();
            _selectedOverlay = null;
            SeekRequested?.Invoke(XToTime(p.X));
            InvalidateVisual();
            SelectionChanged?.Invoke();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_anim is null) return;
        var p = e.GetPosition(this);
        if (!IsMouseCaptured)
        {
            var ov = HitOverlay(p);
            Cursor = ov?.Part is DragKind.OverlayStart or DragKind.OverlayEnd ? Cursors.SizeWE
                : (HitKey(p) != null || ov != null ? Cursors.Hand : Cursors.Arrow);
            return;
        }

        switch (_drag)
        {
            case DragKind.Seek:
                SeekRequested?.Invoke(XToTime(p.X));
                break;
            case DragKind.Keys:
                {
                    double dt = Snap((p.X - _dragOrigin.X) / PixelsPerSecond);
                    int dz = ZoneAt(p.Y) - ZoneAt(_dragOrigin.Y);
                    if (Math.Abs(p.X - _dragOrigin.X) < 3 && dz == 0 && !_changeStarted) return;
                    if (!_changeStarted) { BeforeChange?.Invoke(); _changeStarted = true; }
                    double stepDt = dt - _appliedDt;
                    int stepDz = dz - _appliedDz;
                    if (Math.Abs(stepDt) > 1e-9 || stepDz != 0)
                    {
                        var before = AnimationEditing.FindKeys(_anim, _selection).Select(x => (x.Key.Time, x.Track.Zone)).ToList();
                        AnimationEditing.MoveKeyframes(_anim, _selection, stepDt, stepDz);
                        var after = AnimationEditing.FindKeys(_anim, _selection).ToList();
                        if (after.Count > 0 && before.Count > 0)
                        {
                            _appliedDt += after.Min(x => x.Key.Time) - before.Min(x => x.Time);
                            _appliedDz += after.Min(x => x.Track.Zone) - before.Min(x => x.Zone);
                        }
                        Changed?.Invoke();
                        InvalidateVisual();
                    }
                    break;
                }
            case DragKind.OverlayMove:
            case DragKind.OverlayStart:
            case DragKind.OverlayEnd:
                {
                    var o = _anim.Overlays.FirstOrDefault(x => x.Id == _selectedOverlay);
                    if (o is null) return;
                    if (!_changeStarted) { BeforeChange?.Invoke(); _changeStarted = true; }
                    double dt = Snap((p.X - _dragOrigin.X) / PixelsPerSecond);
                    if (_drag == DragKind.OverlayMove)
                    {
                        double len = _overlayEndOrig - _overlayStartOrig;
                        double start = Math.Clamp(_overlayStartOrig + dt, 0, _anim.Duration - len);
                        o.Start = start;
                        o.End = start + len;
                    }
                    else if (_drag == DragKind.OverlayStart) o.Start = Math.Clamp(_overlayStartOrig + dt, 0, o.End);
                    else o.End = Math.Clamp(_overlayEndOrig + dt, o.Start, _anim.Duration);
                    Changed?.Invoke();
                    InvalidateVisual();
                    break;
                }
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _drag = DragKind.None;
        if (IsMouseCaptured) ReleaseMouseCapture();
    }
}
