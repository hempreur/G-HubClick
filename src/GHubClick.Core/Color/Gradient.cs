using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GHubClick.Core.Color;

public readonly record struct GradientStop(double Position, RgbColor Color);

/// <summary>Dégradé personnalisé composé d'arrêts de couleur.</summary>
public sealed class Gradient
{
    private readonly GradientStop[] _stops;

    public Gradient(IEnumerable<GradientStop> stops)
    {
        _stops = stops
            .Select(s => new GradientStop(Math.Clamp(s.Position, 0, 1), s.Color))
            .OrderBy(s => s.Position)
            .ToArray();
        if (_stops.Length == 0)
            _stops = new[] { new GradientStop(0, RgbColor.Black), new GradientStop(1, RgbColor.White) };
    }

    public IReadOnlyList<GradientStop> Stops => _stops;

    public static Gradient FromColors(params RgbColor[] colors)
    {
        if (colors.Length == 0) return new Gradient(Array.Empty<GradientStop>());
        if (colors.Length == 1) return new Gradient(new[] { new GradientStop(0, colors[0]), new GradientStop(1, colors[0]) });
        return new Gradient(colors.Select((c, i) => new GradientStop(i / (double)(colors.Length - 1), c)));
    }

    /// <summary>Évalue le dégradé en x (0..1).</summary>
    public RgbColor Evaluate(double x)
    {
        if (double.IsNaN(x)) x = 0;
        x = Math.Clamp(x, 0, 1);
        if (x <= _stops[0].Position) return _stops[0].Color;
        for (int i = 1; i < _stops.Length; i++)
        {
            if (x <= _stops[i].Position)
            {
                var a = _stops[i - 1];
                var b = _stops[i];
                double span = b.Position - a.Position;
                double t = span <= 1e-9 ? 1 : (x - a.Position) / span;
                return RgbColor.Lerp(a.Color, b.Color, t);
            }
        }
        return _stops[^1].Color;
    }

    /// <summary>Évaluation cyclique (x modulo 1) avec un raccord progressif entre la fin et le début.</summary>
    public RgbColor EvaluateCyclic(double x)
    {
        if (double.IsNaN(x) || double.IsInfinity(x)) x = 0;
        x -= Math.Floor(x);
        var first = _stops[0];
        var last = _stops[^1];
        if (first.Color == last.Color) return Evaluate(x);
        // Réserve une portion finale pour revenir en douceur à la première couleur.
        double gap = 1.0 / Math.Max(2, _stops.Length);
        if (x < 1 - gap) return Evaluate(x / (1 - gap));
        return RgbColor.Lerp(last.Color, first.Color, (x - (1 - gap)) / gap);
    }

    /// <summary>Format texte : "0:#FF0000;0.5:#00FF00;1:#0000FF".</summary>
    public string Serialize()
        => string.Join(';', _stops.Select(s => s.Position.ToString("0.###", CultureInfo.InvariantCulture) + ":" + s.Color.ToHex()));

    public static bool TryParse(string? text, out Gradient gradient)
    {
        gradient = FromColors(RgbColor.Black, RgbColor.White);
        if (string.IsNullOrWhiteSpace(text)) return false;
        var stops = new List<GradientStop>();
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split(':');
            if (kv.Length != 2) return false;
            if (!double.TryParse(kv[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var pos)) return false;
            if (!RgbColor.TryParseHex(kv[1], out var c)) return false;
            stops.Add(new GradientStop(pos, c));
        }
        if (stops.Count == 0) return false;
        gradient = new Gradient(stops);
        return true;
    }

    public static Gradient Parse(string text)
        => TryParse(text, out var g) ? g : throw new FormatException($"Dégradé invalide : '{text}'.");
}
