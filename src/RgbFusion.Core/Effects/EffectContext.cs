using System;
using System.Collections.Generic;
using RgbFusion.Core.Animation;
using RgbFusion.Core.Audio;
using RgbFusion.Core.Input;
using RgbFusion.Core.Layout;
using RgbFusion.Core.Screen;

namespace RgbFusion.Core.Effects;

[Flags]
public enum EffectInputs
{
    None = 0,
    Audio = 1,
    Screen = 2,
    Keyboard = 4,
    Sensors = 8,
}

/// <summary>Mesures système (température du processeur si disponible, charge processeur).</summary>
public sealed record SensorSnapshot(double? CpuTemperatureCelsius, double CpuLoad, string TemperatureSource)
{
    public static SensorSnapshot Empty { get; } = new(null, 0, "Indisponible");
    public bool HasTemperature => CpuTemperatureCelsius.HasValue;
}

/// <summary>Accès aux animations personnalisées par identifiant.</summary>
public interface IAnimationLookup
{
    CustomAnimation? Find(string id);
}

public sealed class EmptyAnimationLookup : IAnimationLookup
{
    public static EmptyAnimationLookup Instance { get; } = new();
    public CustomAnimation? Find(string id) => null;
}

/// <summary>Contexte transmis à un effet pour le rendu d'une image.</summary>
public sealed class EffectContext
{
    /// <summary>Temps écoulé (s) depuis le démarrage du calque.</summary>
    public double Time { get; set; }
    /// <summary>Durée (s) depuis l'image précédente.</summary>
    public double DeltaTime { get; set; }
    /// <summary>Horloge absolue du moteur (s), même référence que les frappes clavier.</summary>
    public double Now { get; set; }
    public AudioSnapshot Audio { get; set; } = AudioSnapshot.Silent;
    public ScreenSnapshot Screen { get; set; } = ScreenSnapshot.Empty;
    public KeyboardSnapshot Keyboard { get; set; } = KeyboardSnapshot.Empty;
    public SensorSnapshot Sensors { get; set; } = SensorSnapshot.Empty;
    public IAnimationLookup Animations { get; set; } = EmptyAnimationLookup.Instance;
    public Random Random { get; set; } = new(1234);
    public IReadOnlyList<double> ZoneCenters { get; set; } = G213Layout.ZoneCenters;
    public int ZoneCount => G213Layout.ZoneCount;
}
