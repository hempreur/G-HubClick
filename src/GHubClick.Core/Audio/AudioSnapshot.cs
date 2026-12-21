using System;
using System.Collections.Generic;

namespace GHubClick.Core.Audio;

/// <summary>
/// Résultat instantané de l'analyse audio. Ne contient que des niveaux agrégés :
/// aucun échantillon audio n'est conservé ni transmis.
/// </summary>
public sealed class AudioSnapshot
{
    public required IReadOnlyList<double> Bands { get; init; }
    public required IReadOnlyList<double> BandFrequencies { get; init; }
    public double Bass { get; init; }
    public double Mid { get; init; }
    public double Treble { get; init; }
    public double Level { get; init; }
    /// <summary>Compteur incrémenté à chaque temps fort (battement) détecté.</summary>
    public long BeatCounter { get; init; }
    /// <summary>Compteur incrémenté à chaque pic sonore détecté.</summary>
    public long PeakCounter { get; init; }
    public bool IsActive { get; init; }

    public static AudioSnapshot Silent { get; } = new()
    {
        Bands = Array.Empty<double>(),
        BandFrequencies = Array.Empty<double>(),
        IsActive = false,
    };
}
