using System;
using System.Collections.Generic;
using GHubClick.Core.Color;

namespace GHubClick.Core.Effects;

/// <summary>Moteur de rendu d'une instance d'effet. Une instance par calque (peut conserver un état).</summary>
public abstract class EffectRenderer
{
    public abstract void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> zones);
}

/// <summary>Rendu sans état basé sur une fonction.</summary>
public sealed class DelegateRenderer : EffectRenderer
{
    public delegate void RenderFunc(EffectContext ctx, ParameterValues p, Span<RgbColor> zones);
    private readonly RenderFunc _func;
    public DelegateRenderer(RenderFunc func) => _func = func;
    public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> zones) => _func(ctx, p, zones);
}

public static class EffectCategories
{
    public const string Base = "Base";
    public const string Ambient = "Ambiance";
    public const string Dynamic = "Dynamique";
    public const string Cosmic = "Cosmique";
    public const string Reactive = "Réactif clavier";
    public const string Music = "Musique";
    public const string System = "Système";
    public const string Custom = "Personnalisé";
}

/// <summary>Description d'un effet de la bibliothèque.</summary>
public sealed class EffectDescriptor
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public required string Description { get; init; }
    public EffectInputs Inputs { get; init; } = EffectInputs.None;
    public required IReadOnlyList<ParameterDefinition> Parameters { get; init; }
    public required Func<EffectRenderer> Factory { get; init; }

    public Dictionary<string, string> DefaultValues()
    {
        var d = new Dictionary<string, string>();
        foreach (var p in Parameters) d[p.Key] = p.Default;
        return d;
    }

    public ParameterValues CreateValues(IReadOnlyDictionary<string, string>? values) => new(Parameters, values);
}

/// <summary>Fonctions utilitaires communes aux effets.</summary>
public static class EffectMath
{
    public static readonly ParameterChoice[] Directions =
    {
        new("ltr", "Gauche → droite"),
        new("rtl", "Droite → gauche"),
        new("out", "Centre → extérieur"),
        new("in", "Extérieur → centre"),
    };

    public static ParameterDefinition SpeedParam(double def = 1) => ParameterDefinition.Number("vitesse", "Vitesse", def, 0.1, 5, 0.05, "×");
    public static ParameterDefinition IntensityParam(double def = 1) => ParameterDefinition.Number("intensite", "Intensité", def, 0, 1, 0.01);
    public static ParameterDefinition DirectionParam(string def = "ltr") => ParameterDefinition.Choice("direction", "Direction", def, Directions);

    /// <summary>Position (0..1) d'une zone selon la direction choisie.</summary>
    public static double Position(EffectContext ctx, int zone, string direction)
    {
        double c = ctx.ZoneCenters[zone];
        return direction switch
        {
            "rtl" => 1 - c,
            "out" => Math.Abs(c - 0.5) * 2,
            "in" => 1 - Math.Abs(c - 0.5) * 2,
            _ => c,
        };
    }

    public static double Frac(double x) => x - Math.Floor(x);

    public static double SmoothStep(double e0, double e1, double x)
    {
        double t = Math.Clamp((x - e0) / (e1 - e0), 0, 1);
        return t * t * (3 - 2 * t);
    }

    public static double Gaussian(double x, double width) => Math.Exp(-(x * x) / (2 * width * width));

    /// <summary>Lissage exponentiel indépendant de la cadence : smoothing 0 = instantané, 0.95 = très lent.</summary>
    public static double Smooth(double current, double target, double smoothing, double dt)
    {
        smoothing = Math.Clamp(smoothing, 0, 0.99);
        if (smoothing <= 0) return target;
        double tau = smoothing * smoothing * 1.5; // constante de temps en secondes
        double a = 1 - Math.Exp(-Math.Max(dt, 0) / Math.Max(tau, 1e-4));
        return current + (target - current) * a;
    }

    public static RgbColor SmoothColor(RgbColor current, RgbColor target, double smoothing, double dt)
    {
        smoothing = Math.Clamp(smoothing, 0, 0.99);
        if (smoothing <= 0) return target;
        double tau = smoothing * smoothing * 1.5;
        double a = 1 - Math.Exp(-Math.Max(dt, 0) / Math.Max(tau, 1e-4));
        return RgbColor.Lerp(current, target, a);
    }

    private static double Hash(int x, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + seed * 668265263);
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (double)0xFFFFFF;
        }
    }

    private static double Hash2(int x, int y, int seed) => Hash(x * 73856093 ^ y * 19349663, seed);

    /// <summary>Bruit de valeur 1D lissé, résultat 0..1.</summary>
    public static double Noise(double x, int seed = 0)
    {
        int i = (int)Math.Floor(x);
        double f = x - i;
        double u = f * f * (3 - 2 * f);
        return Hash(i, seed) * (1 - u) + Hash(i + 1, seed) * u;
    }

    /// <summary>Bruit de valeur 2D lissé, résultat 0..1.</summary>
    public static double Noise2(double x, double y, int seed = 0)
    {
        int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
        double fx = x - ix, fy = y - iy;
        double ux = fx * fx * (3 - 2 * fx), uy = fy * fy * (3 - 2 * fy);
        double a = Hash2(ix, iy, seed), b = Hash2(ix + 1, iy, seed);
        double c = Hash2(ix, iy + 1, seed), d = Hash2(ix + 1, iy + 1, seed);
        return (a * (1 - ux) + b * ux) * (1 - uy) + (c * (1 - ux) + d * ux) * uy;
    }

    /// <summary>Bruit fractal (somme d'octaves), résultat 0..1.</summary>
    public static double Fbm(double x, double y, int seed, int octaves = 3)
    {
        double sum = 0, amp = 0.5, norm = 0, freq = 1;
        for (int o = 0; o < octaves; o++)
        {
            sum += Noise2(x * freq, y * freq, seed + o * 31) * amp;
            norm += amp;
            amp *= 0.5;
            freq *= 2.03;
        }
        return sum / norm;
    }

    /// <summary>Niveau moyen des bandes audio dans [fmin, fmax], multiplié par la sensibilité, borné 0..1.</summary>
    public static double AudioLevel(Audio.AudioSnapshot audio, double fmin, double fmax, double sensitivity)
    {
        if (!audio.IsActive) return 0;
        double sum = 0, peak = 0;
        int n = 0;
        var bands = audio.Bands;
        var freqs = audio.BandFrequencies;
        for (int i = 0; i < bands.Count; i++)
        {
            if (freqs[i] < fmin || freqs[i] > fmax) continue;
            sum += bands[i];
            peak = Math.Max(peak, bands[i]);
            n++;
        }
        if (n == 0) return 0;
        double v = 0.5 * (sum / n) + 0.5 * peak;
        return Math.Clamp(v * sensitivity, 0, 1);
    }
}
