using System;
using System.Globalization;

namespace GHubClick.Core.Color;

/// <summary>Couleur 24 bits (16,8 millions de couleurs) immuable.</summary>
public readonly struct RgbColor : IEquatable<RgbColor>
{
    public byte R { get; }
    public byte G { get; }
    public byte B { get; }

    public RgbColor(byte r, byte g, byte b)
    {
        R = r;
        G = g;
        B = b;
    }

    public static RgbColor Black => new(0, 0, 0);
    public static RgbColor White => new(255, 255, 255);

    /// <summary>Crée une couleur à partir de composantes réelles 0..1 (bornées).</summary>
    public static RgbColor FromFloats(double r, double g, double b)
        => new(ToByte(r), ToByte(g), ToByte(b));

    private static byte ToByte(double v)
    {
        if (double.IsNaN(v)) return 0;
        v = Math.Clamp(v, 0.0, 1.0);
        return (byte)Math.Round(v * 255.0);
    }

    /// <summary>HSV : teinte 0..360, saturation et valeur 0..1.</summary>
    public static RgbColor FromHsv(double hue, double saturation, double value)
    {
        hue = ((hue % 360.0) + 360.0) % 360.0;
        saturation = Math.Clamp(saturation, 0.0, 1.0);
        value = Math.Clamp(value, 0.0, 1.0);
        double c = value * saturation;
        double hp = hue / 60.0;
        double x = c * (1 - Math.Abs(hp % 2 - 1));
        double r1, g1, b1;
        switch ((int)Math.Floor(hp))
        {
            case 0: r1 = c; g1 = x; b1 = 0; break;
            case 1: r1 = x; g1 = c; b1 = 0; break;
            case 2: r1 = 0; g1 = c; b1 = x; break;
            case 3: r1 = 0; g1 = x; b1 = c; break;
            case 4: r1 = x; g1 = 0; b1 = c; break;
            default: r1 = c; g1 = 0; b1 = x; break;
        }
        double m = value - c;
        return FromFloats(r1 + m, g1 + m, b1 + m);
    }

    public HsvColor ToHsv()
    {
        double r = R / 255.0, g = G / 255.0, b = B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;
        double h = 0;
        if (delta > 1e-9)
        {
            if (max == r) h = 60 * (((g - b) / delta) % 6);
            else if (max == g) h = 60 * (((b - r) / delta) + 2);
            else h = 60 * (((r - g) / delta) + 4);
        }
        if (h < 0) h += 360;
        double s = max <= 1e-9 ? 0 : delta / max;
        return new HsvColor(h, s, max);
    }

    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

    public override string ToString() => ToHex();

    public static bool TryParseHex(string? text, out RgbColor color)
    {
        color = Black;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length == 3)
            s = string.Concat(s[0], s[0], s[1], s[1], s[2], s[2]);
        if (s.Length != 6) return false;
        if (!int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v)) return false;
        color = new RgbColor((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public static RgbColor ParseHex(string text)
        => TryParseHex(text, out var c) ? c : throw new FormatException($"Couleur HEX invalide : '{text}'.");

    public static RgbColor Lerp(RgbColor a, RgbColor b, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return new RgbColor(
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    /// <summary>Interpolation dans l'espace HSV par le plus court chemin de teinte.</summary>
    public static RgbColor LerpHsv(RgbColor a, RgbColor b, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        var ha = a.ToHsv();
        var hb = b.ToHsv();
        if (ha.S < 0.01) ha = new HsvColor(hb.H, ha.S, ha.V);
        if (hb.S < 0.01) hb = new HsvColor(ha.H, hb.S, hb.V);
        double dh = hb.H - ha.H;
        if (dh > 180) dh -= 360;
        if (dh < -180) dh += 360;
        return FromHsv(ha.H + dh * t, ha.S + (hb.S - ha.S) * t, ha.V + (hb.V - ha.V) * t);
    }

    public RgbColor Scale(double factor)
    {
        factor = Math.Max(0.0, factor);
        return new RgbColor(
            (byte)Math.Min(255, Math.Round(R * factor)),
            (byte)Math.Min(255, Math.Round(G * factor)),
            (byte)Math.Min(255, Math.Round(B * factor)));
    }

    public RgbColor AddSaturating(RgbColor o)
        => new((byte)Math.Min(255, R + o.R), (byte)Math.Min(255, G + o.G), (byte)Math.Min(255, B + o.B));

    /// <summary>Distance maximale par canal, utile pour ignorer les variations imperceptibles.</summary>
    public int MaxChannelDifference(RgbColor o)
        => Math.Max(Math.Abs(R - o.R), Math.Max(Math.Abs(G - o.G), Math.Abs(B - o.B)));

    /// <summary>Luminance relative 0..1.</summary>
    public double Luminance => (0.2126 * R + 0.7152 * G + 0.0722 * B) / 255.0;

    public bool Equals(RgbColor other) => R == other.R && G == other.G && B == other.B;
    public override bool Equals(object? obj) => obj is RgbColor c && Equals(c);
    public override int GetHashCode() => (R << 16) | (G << 8) | B;
    public static bool operator ==(RgbColor a, RgbColor b) => a.Equals(b);
    public static bool operator !=(RgbColor a, RgbColor b) => !a.Equals(b);
}

/// <summary>Teinte 0..360, saturation 0..1, valeur 0..1.</summary>
public readonly record struct HsvColor(double H, double S, double V)
{
    public RgbColor ToRgb() => RgbColor.FromHsv(H, S, V);
}
