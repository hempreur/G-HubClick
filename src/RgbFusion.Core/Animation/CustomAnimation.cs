using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using RgbFusion.Core.Color;
using RgbFusion.Core.Composition;
using RgbFusion.Core.Layout;

namespace RgbFusion.Core.Animation;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EasingKind
{
    Lineaire,
    Palier,
    EntreeDouce,
    SortieDouce,
    EntreeSortieDouces,
    Sinusoidale,
    Exponentielle,
    Rebond,
    Elastique,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LoopMode
{
    Infinie,
    Limitee,
    AllerRetour,
}

public static class Easing
{
    public static readonly (EasingKind Kind, string Label)[] Labels =
    {
        (EasingKind.Lineaire, "Linéaire"),
        (EasingKind.Palier, "Palier (sans transition)"),
        (EasingKind.EntreeDouce, "Entrée douce"),
        (EasingKind.SortieDouce, "Sortie douce"),
        (EasingKind.EntreeSortieDouces, "Entrée et sortie douces"),
        (EasingKind.Sinusoidale, "Sinusoïdale"),
        (EasingKind.Exponentielle, "Exponentielle"),
        (EasingKind.Rebond, "Rebond"),
        (EasingKind.Elastique, "Élastique"),
    };

    public static string Label(EasingKind k) => Labels.First(l => l.Kind == k).Label;

    /// <summary>Applique une courbe d'interpolation à t ∈ [0,1].</summary>
    public static double Apply(EasingKind kind, double t)
    {
        t = Math.Clamp(t, 0, 1);
        switch (kind)
        {
            case EasingKind.Palier: return t >= 1 ? 1 : 0;
            case EasingKind.EntreeDouce: return t * t * t;
            case EasingKind.SortieDouce: return 1 - Math.Pow(1 - t, 3);
            case EasingKind.EntreeSortieDouces: return t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
            case EasingKind.Sinusoidale: return -(Math.Cos(Math.PI * t) - 1) / 2;
            case EasingKind.Exponentielle:
                if (t <= 0) return 0;
                if (t >= 1) return 1;
                return (Math.Pow(2, 10 * t - 10) - 0.0009765625) / (1 - 0.0009765625);
            case EasingKind.Rebond: return Bounce(t);
            case EasingKind.Elastique:
                if (t <= 0) return 0;
                if (t >= 1) return 1;
                return Math.Clamp(Math.Pow(2, -10 * t) * Math.Sin((t * 10 - 0.75) * (2 * Math.PI / 3)) + 1, 0, 1.0);
            default: return t;
        }
    }

    private static double Bounce(double t)
    {
        const double n = 7.5625, d = 2.75;
        if (t < 1 / d) return n * t * t;
        if (t < 2 / d) { t -= 1.5 / d; return n * t * t + 0.75; }
        if (t < 2.5 / d) { t -= 2.25 / d; return n * t * t + 0.9375; }
        t -= 2.625 / d;
        return n * t * t + 0.984375;
    }
}

/// <summary>Image clé : une couleur à un instant donné sur une piste.</summary>
public sealed class Keyframe
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public double Time { get; set; }
    public string Color { get; set; } = "#FFFFFF";
    /// <summary>Courbe utilisée pour la transition vers l'image clé suivante.</summary>
    public EasingKind Easing { get; set; } = EasingKind.Lineaire;
    /// <summary>Interpolation par la teinte (HSV) plutôt que composante par composante (RGB).</summary>
    public bool HueInterpolation { get; set; }

    public Keyframe Clone() => new() { Id = Id, Time = Time, Color = Color, Easing = Easing, HueInterpolation = HueInterpolation };

    [JsonIgnore]
    public RgbColor ParsedColor => RgbColor.TryParseHex(Color, out var c) ? c : RgbColor.Black;
}

/// <summary>Piste correspondant à une zone physique (1..5).</summary>
public sealed class AnimationTrack
{
    public int Zone { get; set; } = 1;
    public bool Muted { get; set; }
    public List<Keyframe> Keyframes { get; set; } = new();

    public AnimationTrack Clone() => new() { Zone = Zone, Muted = Muted, Keyframes = Keyframes.Select(k => k.Clone()).ToList() };

    public void Sort() => Keyframes.Sort((a, b) => a.Time.CompareTo(b.Time));

    /// <summary>Couleur de la piste à l'instant local t.</summary>
    public RgbColor Evaluate(double t)
    {
        if (Muted || Keyframes.Count == 0) return RgbColor.Black;
        var first = Keyframes[0];
        if (t <= first.Time) return first.ParsedColor;
        for (int i = 1; i < Keyframes.Count; i++)
        {
            var b = Keyframes[i];
            if (t <= b.Time)
            {
                var a = Keyframes[i - 1];
                double span = b.Time - a.Time;
                double k = span <= 1e-9 ? 1 : (t - a.Time) / span;
                k = Easing.Apply(a.Easing, k);
                return a.HueInterpolation ? RgbColor.LerpHsv(a.ParsedColor, b.ParsedColor, k) : RgbColor.Lerp(a.ParsedColor, b.ParsedColor, k);
            }
        }
        return Keyframes[^1].ParsedColor;
    }
}

/// <summary>Effet de la bibliothèque superposé à l'animation sur un intervalle de temps.</summary>
public sealed class AnimationOverlay
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string EffectId { get; set; } = "lightning";
    public Dictionary<string, string> Parameters { get; set; } = new();
    public BlendMode Blend { get; set; } = BlendMode.Ecran;
    public double Opacity { get; set; } = 1;
    public double Start { get; set; }
    public double End { get; set; } = 1;
    public bool[] Zones { get; set; } = { true, true, true, true, true };

    public AnimationOverlay Clone() => new()
    {
        Id = Id, EffectId = EffectId, Parameters = new Dictionary<string, string>(Parameters), Blend = Blend,
        Opacity = Opacity, Start = Start, End = End, Zones = (bool[])Zones.Clone(),
    };
}

/// <summary>Animation créée par l'utilisateur dans l'éditeur (cinq pistes, images clés, superpositions).</summary>
public sealed class CustomAnimation
{
    public const double MinDuration = 0.1;
    public const double MaxDuration = 600;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Nouvelle animation";
    public double Duration { get; set; } = 4;
    public LoopMode Loop { get; set; } = LoopMode.Infinie;
    public int LoopCount { get; set; } = 3;
    public List<AnimationTrack> Tracks { get; set; } = new();
    public List<AnimationOverlay> Overlays { get; set; } = new();

    public static CustomAnimation CreateEmpty(string name = "Nouvelle animation")
    {
        var a = new CustomAnimation { Name = name };
        a.EnsureTracks();
        return a;
    }

    public CustomAnimation Clone() => new()
    {
        Id = Id, Name = Name, Duration = Duration, Loop = Loop, LoopCount = LoopCount,
        Tracks = Tracks.Select(t => t.Clone()).ToList(),
        Overlays = Overlays.Select(o => o.Clone()).ToList(),
    };

    /// <summary>Garantit exactement cinq pistes (une par zone), triées, et des valeurs valides.</summary>
    public void EnsureTracks()
    {
        Duration = Math.Clamp(double.IsNaN(Duration) ? 4 : Duration, MinDuration, MaxDuration);
        LoopCount = Math.Clamp(LoopCount, 1, 10000);
        Tracks ??= new List<AnimationTrack>();
        Overlays ??= new List<AnimationOverlay>();
        var result = new List<AnimationTrack>();
        for (int z = 1; z <= G213Layout.ZoneCount; z++)
        {
            var t = Tracks.FirstOrDefault(x => x.Zone == z) ?? new AnimationTrack { Zone = z };
            t.Keyframes ??= new List<Keyframe>();
            foreach (var k in t.Keyframes)
            {
                k.Time = Math.Clamp(k.Time, 0, Duration);
                if (!RgbColor.TryParseHex(k.Color, out var c)) c = RgbColor.Black;
                k.Color = c.ToHex();
            }
            t.Sort();
            result.Add(t);
        }
        Tracks = result;
        foreach (var o in Overlays)
        {
            o.Parameters ??= new Dictionary<string, string>();
            o.Start = Math.Clamp(o.Start, 0, Duration);
            o.End = Math.Clamp(o.End, o.Start, Duration);
            o.Opacity = Math.Clamp(o.Opacity, 0, 1);
            if (o.Zones is null || o.Zones.Length != G213Layout.ZoneCount) o.Zones = new[] { true, true, true, true, true };
        }
    }

    /// <summary>Convertit un temps de lecture global en temps local ; finished = vrai si la lecture limitée est terminée.</summary>
    public (double Local, bool Finished) LocalTime(double t)
    {
        double d = Duration;
        if (t < 0) t = 0;
        switch (Loop)
        {
            case LoopMode.Limitee:
                if (t >= d * LoopCount) return (d, true);
                return (t % d, false);
            case LoopMode.AllerRetour:
                double m = t % (2 * d);
                return (m <= d ? m : 2 * d - m, false);
            default:
                return (t % d, false);
        }
    }

    public AnimationTrack Track(int zone) => Tracks.First(t => t.Zone == zone);
}
