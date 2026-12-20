using System.Collections.Generic;
using RgbFusion.Core.Composition;
using RgbFusion.Core.Effects;

namespace RgbFusion.Core.Profiles;

/// <summary>Profils RGB prédéfinis livrés avec l'application.</summary>
public static class PresetProfiles
{
    private static Profile Make(string id, string name, bool favorite, params Layer[] layers)
    {
        var p = new Profile
        {
            Id = id,
            Name = name,
            IsFavorite = favorite,
            Lighting = new LightingSetup { Layers = new List<Layer>(layers) },
        };
        p.Normalize();
        return p;
    }

    private static Layer L(string effectId, string? name = null, Dictionary<string, string>? overrides = null,
        BlendMode blend = BlendMode.Normal, double opacity = 1, bool[]? zones = null)
    {
        var d = EffectLibrary.Find(effectId)!;
        var values = d.DefaultValues();
        if (overrides != null) foreach (var kv in overrides) values[kv.Key] = kv.Value;
        return new Layer
        {
            Id = "preset-" + effectId + "-" + (name ?? d.Name).GetHashCode().ToString("x8"),
            Name = name ?? d.Name,
            EffectId = effectId,
            Parameters = values,
            Blend = blend,
            Opacity = opacity,
            Zones = zones ?? new[] { true, true, true, true, true },
        };
    }

    public static List<Profile> Create() => new()
    {
        Make("preset-fusion", "Fusion néon", true, L("zones")),
        Make("preset-arcenciel", "Arc-en-ciel", true, L("rainbow")),
        Make("preset-gaming", "Gaming cyberpunk", false,
            L("cyberpunk"),
            L("keyreactive", "Frappes lumineuses", new() { ["fond"] = "#000000", ["couleur"] = "#FFFFFF", ["duree"] = "0.35" }, BlendMode.Ecran)),
        Make("preset-frappes-arcenciel", "Frappes arc-en-ciel", true,
            L("keyreactive", "Impacts arc-en-ciel", new() { ["modecouleur"] = "arcenciel", ["fondmode"] = "arcenciel", ["duree"] = "0.8" }),
            L("keyripple", "Ondes arc-en-ciel", new() { ["modecouleur"] = "arcencielfrappe", ["fondmode"] = "eteint" }, BlendMode.Ecran)),
        Make("preset-detente", "Détente aurore", false, L("aurora")),
        Make("preset-travail", "Travail sobre", false,
            L("zones", "Blanc chaud", new() { ["zone1"] = "#FFB870", ["zone2"] = "#FFB870", ["zone3"] = "#FFB870", ["zone4"] = "#FFB870", ["zone5"] = "#FFB870" })),
        Make("preset-musique", "Soirée musique", false, L("disco")),
        Make("preset-spectre", "Spectre audio", false, L("audio_spectrum")),
        Make("preset-cinema", "Cinéma ambiant", false, L("screensync", "Écran (cinéma)", new() { ["mode"] = "cinema" })),
        Make("preset-feu", "Brasier", false, L("flames")),
        Make("preset-cosmos", "Cosmos", false,
            L("nebula"),
            L("meteors", "Météores", new() { ["fond"] = "#000000" }, BlendMode.Ecran)),
        Make("preset-systeme", "Surveillance processeur", false, L("cputemp")),
        Make("preset-surprise", "Surprise intelligente", false, L("smartrandom")),
    };
}
