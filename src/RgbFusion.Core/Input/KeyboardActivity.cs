using System;
using System.Collections.Generic;
using RgbFusion.Core.Layout;

namespace RgbFusion.Core.Input;

/// <summary>Appui détecté : seule la zone physique et l'instant sont conservés, jamais la touche.</summary>
public readonly record struct ZonePress(int ZoneIndex, double Time);

public sealed class KeyboardSnapshot
{
    public required IReadOnlyList<double> LastPress { get; init; }
    public required IReadOnlyList<ZonePress> Recent { get; init; }
    public double TypingSpeed { get; init; }
    public long TotalPresses { get; init; }

    public static KeyboardSnapshot Empty { get; } = new()
    {
        LastPress = new[] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity },
        Recent = Array.Empty<ZonePress>(),
    };
}

/// <summary>
/// Activité clavier agrégée et anonymisée pour les effets réactifs.
/// Le contenu des frappes n'est jamais enregistré : chaque appui est immédiatement converti en numéro de zone.
/// </summary>
public sealed class KeyboardActivity
{
    private const int RecentCapacity = 32;
    private const double SpeedWindowSeconds = 3.0;

    private readonly object _lock = new();
    private readonly double[] _lastPress = new double[G213Layout.ZoneCount];
    private readonly Queue<ZonePress> _recent = new();
    private readonly Queue<double> _speedWindow = new();
    private long _total;

    public KeyboardActivity()
    {
        Array.Fill(_lastPress, double.NegativeInfinity);
    }

    /// <summary>Enregistre un appui dans une zone (index 0..4).</summary>
    public void RegisterPress(int zoneIndex, double time)
    {
        if (!G213Layout.IsValidZoneIndex(zoneIndex)) return;
        lock (_lock)
        {
            _lastPress[zoneIndex] = time;
            _recent.Enqueue(new ZonePress(zoneIndex, time));
            while (_recent.Count > RecentCapacity) _recent.Dequeue();
            _speedWindow.Enqueue(time);
            _total++;
        }
    }

    public KeyboardSnapshot Snapshot(double now)
    {
        lock (_lock)
        {
            while (_speedWindow.Count > 0 && now - _speedWindow.Peek() > SpeedWindowSeconds) _speedWindow.Dequeue();
            return new KeyboardSnapshot
            {
                LastPress = (double[])_lastPress.Clone(),
                Recent = _recent.ToArray(),
                TypingSpeed = _speedWindow.Count / SpeedWindowSeconds,
                TotalPresses = _total,
            };
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            Array.Fill(_lastPress, double.NegativeInfinity);
            _recent.Clear();
            _speedWindow.Clear();
        }
    }
}
