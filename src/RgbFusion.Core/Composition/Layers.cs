using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using RgbFusion.Core.Color;
using RgbFusion.Core.Layout;

namespace RgbFusion.Core.Composition;

/// <summary>Mode de fusion d'un calque avec les calques inférieurs.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BlendMode
{
    Normal,
    Addition,
    Multiplication,
    Ecran,
    Maximum,
}

public static class Blending
{
    public static readonly (BlendMode Mode, string Label)[] Labels =
    {
        (BlendMode.Normal, "Normal"),
        (BlendMode.Addition, "Addition"),
        (BlendMode.Multiplication, "Multiplication"),
        (BlendMode.Ecran, "Écran"),
        (BlendMode.Maximum, "Maximum (éclaircir)"),
    };

    public static string Label(BlendMode m) => Labels.First(l => l.Mode == m).Label;

    public static RgbColor Blend(RgbColor below, RgbColor above, BlendMode mode, double opacity)
    {
        opacity = Math.Clamp(opacity, 0, 1);
        RgbColor mixed = mode switch
        {
            BlendMode.Addition => below.AddSaturating(above),
            BlendMode.Multiplication => new RgbColor((byte)(below.R * above.R / 255), (byte)(below.G * above.G / 255), (byte)(below.B * above.B / 255)),
            BlendMode.Ecran => new RgbColor(
                (byte)(255 - (255 - below.R) * (255 - above.R) / 255),
                (byte)(255 - (255 - below.G) * (255 - above.G) / 255),
                (byte)(255 - (255 - below.B) * (255 - above.B) / 255)),
            BlendMode.Maximum => new RgbColor(Math.Max(below.R, above.R), Math.Max(below.G, above.G), Math.Max(below.B, above.B)),
            _ => above,
        };
        return opacity >= 1 ? mixed : RgbColor.Lerp(below, mixed, opacity);
    }
}

/// <summary>Calque d'effet : un effet, ses paramètres, ses zones cibles et son mode de fusion.</summary>
public sealed class Layer
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Calque";
    public string EffectId { get; set; } = "zones";
    public Dictionary<string, string> Parameters { get; set; } = new();
    public BlendMode Blend { get; set; } = BlendMode.Normal;
    public double Opacity { get; set; } = 1;
    public bool Enabled { get; set; } = true;
    public bool[] Zones { get; set; } = { true, true, true, true, true };

    public Layer Clone() => new()
    {
        Id = Id,
        Name = Name,
        EffectId = EffectId,
        Parameters = new Dictionary<string, string>(Parameters),
        Blend = Blend,
        Opacity = Opacity,
        Enabled = Enabled,
        Zones = (bool[])Zones.Clone(),
    };

    public bool AppliesToZone(int index) => Zones.Length <= index || Zones[index];
}

/// <summary>Réglage d'éclairage complet : pile de calques, luminosité globale, zones actives.</summary>
public sealed class LightingSetup
{
    public List<Layer> Layers { get; set; } = new();
    public double Brightness { get; set; } = 1;
    public bool[] ZoneEnabled { get; set; } = { true, true, true, true, true };

    public LightingSetup Clone() => new()
    {
        Layers = Layers.Select(l => l.Clone()).ToList(),
        Brightness = Brightness,
        ZoneEnabled = (bool[])ZoneEnabled.Clone(),
    };

    public bool IsZoneEnabled(int index) => ZoneEnabled.Length <= index || ZoneEnabled[index];

    public void Normalize()
    {
        Brightness = Math.Clamp(Brightness, 0, 1);
        if (ZoneEnabled is null || ZoneEnabled.Length != G213Layout.ZoneCount)
        {
            var z = new bool[G213Layout.ZoneCount];
            for (int i = 0; i < z.Length; i++) z[i] = ZoneEnabled is null || i >= ZoneEnabled.Length || ZoneEnabled[i];
            ZoneEnabled = z;
        }
        Layers ??= new List<Layer>();
        foreach (var l in Layers)
        {
            l.Parameters ??= new Dictionary<string, string>();
            l.Opacity = Math.Clamp(l.Opacity, 0, 1);
            if (l.Zones is null || l.Zones.Length != G213Layout.ZoneCount) l.Zones = new[] { true, true, true, true, true };
            if (string.IsNullOrWhiteSpace(l.Id)) l.Id = Guid.NewGuid().ToString("N");
        }
    }

    public static LightingSetup Single(string effectId, Dictionary<string, string>? parameters = null, string? name = null)
    {
        var d = Effects.EffectLibrary.Find(effectId) ?? throw new ArgumentException($"Effet inconnu : {effectId}");
        return new LightingSetup
        {
            Layers =
            {
                new Layer
                {
                    Name = name ?? d.Name,
                    EffectId = effectId,
                    Parameters = parameters ?? d.DefaultValues(),
                },
            },
        };
    }
}
