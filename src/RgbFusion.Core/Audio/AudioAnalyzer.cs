using System;
using System.Collections.Generic;

namespace RgbFusion.Core.Audio;

/// <summary>Transformée de Fourier rapide (radix 2, en place).</summary>
public static class Fft
{
    public static void Transform(double[] re, double[] im)
    {
        int n = re.Length;
        if (n == 0 || (n & (n - 1)) != 0) throw new ArgumentException("La taille doit être une puissance de 2.");
        if (im.Length != n) throw new ArgumentException("Tailles incohérentes.");
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2 * Math.PI / len;
            double wr = Math.Cos(ang), wi = Math.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                double cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = i + k + len / 2;
                    double tr = re[b] * cr - im[b] * ci;
                    double ti = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - tr; im[b] = im[a] - ti;
                    re[a] += tr; im[a] += ti;
                    double ncr = cr * wr - ci * wi;
                    ci = cr * wi + ci * wr;
                    cr = ncr;
                }
            }
        }
    }
}

/// <summary>
/// Analyseur spectral temps réel. Reçoit des échantillons mono et produit des niveaux par bande,
/// la détection des battements et des pics. Les échantillons ne sont conservés que dans une
/// fenêtre glissante de calcul (≈ 46 ms) et ne sont jamais écrits ni transmis.
/// </summary>
public sealed class AudioAnalyzer
{
    public const int FftSize = 2048;
    public const int BandCount = 32;
    public const double MinFrequency = 20;
    public const double MaxFrequency = 16000;
    private const double FloorDb = -66;

    private readonly object _lock = new();
    private readonly double[] _ring = new double[FftSize];
    private int _ringPos;
    private long _samplesSinceAnalysis;
    private readonly double[] _window = new double[FftSize];
    private readonly double[] _re = new double[FftSize];
    private readonly double[] _im = new double[FftSize];
    private readonly double[] _bands = new double[BandCount];
    private readonly double[] _bandFreq = new double[BandCount];
    private readonly double[] _bandLo = new double[BandCount];
    private readonly double[] _bandHi = new double[BandCount];
    private readonly Queue<double> _bassHistory = new();
    private readonly Queue<double> _levelHistory = new();
    private double _lastBeatTime = double.NegativeInfinity;
    private double _lastPeakTime = double.NegativeInfinity;
    private double _time;
    private long _beatCounter;
    private long _peakCounter;
    private double _lastSignalTime = double.NegativeInfinity;
    private AudioSnapshot _snapshot = AudioSnapshot.Silent;

    public int SampleRate { get; private set; } = 48000;

    public AudioAnalyzer()
    {
        for (int i = 0; i < FftSize; i++) _window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (FftSize - 1));
        double ratio = Math.Pow(MaxFrequency / MinFrequency, 1.0 / BandCount);
        for (int b = 0; b < BandCount; b++)
        {
            _bandLo[b] = MinFrequency * Math.Pow(ratio, b);
            _bandHi[b] = _bandLo[b] * ratio;
            _bandFreq[b] = Math.Sqrt(_bandLo[b] * _bandHi[b]);
        }
    }

    public void SetSampleRate(int sampleRate)
    {
        if (sampleRate < 8000 || sampleRate > 384000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        lock (_lock) SampleRate = sampleRate;
    }

    /// <summary>Ajoute des échantillons mono normalisés (−1..1) ; analyse toutes les ~512 échantillons.</summary>
    public void AddSamples(ReadOnlySpan<float> mono)
    {
        lock (_lock)
        {
            foreach (var s in mono)
            {
                _ring[_ringPos] = s;
                _ringPos = (_ringPos + 1) % FftSize;
                _samplesSinceAnalysis++;
                if (_samplesSinceAnalysis >= 512)
                {
                    _time += _samplesSinceAnalysis / (double)SampleRate;
                    _samplesSinceAnalysis = 0;
                    AnalyzeLocked();
                }
            }
        }
    }

    /// <summary>Signale un silence (pas de données reçues) afin de faire retomber les niveaux.</summary>
    public void AddSilence(int sampleCount)
    {
        if (sampleCount <= 0) return;
        Span<float> zeros = stackalloc float[Math.Min(sampleCount, 4096)];
        int remaining = sampleCount;
        while (remaining > 0)
        {
            int n = Math.Min(remaining, zeros.Length);
            AddSamples(zeros[..n]);
            remaining -= n;
        }
    }

    public AudioSnapshot Snapshot
    {
        get { lock (_lock) return _snapshot; }
    }

    /// <summary>Remet l'analyseur à zéro.</summary>
    public void Reset()
    {
        lock (_lock)
        {
            Array.Clear(_ring);
            Array.Clear(_bands);
            _bassHistory.Clear();
            _levelHistory.Clear();
            _snapshot = AudioSnapshot.Silent;
        }
    }

    private void AnalyzeLocked()
    {
        double sumSq = 0;
        for (int i = 0; i < FftSize; i++)
        {
            double v = _ring[(_ringPos + i) % FftSize];
            sumSq += v * v;
            _re[i] = v * _window[i];
            _im[i] = 0;
        }
        double rms = Math.Sqrt(sumSq / FftSize);
        Fft.Transform(_re, _im);

        double binHz = SampleRate / (double)FftSize;
        double norm = FftSize / 4.0; // amplitude d'une sinusoïde pleine échelle avec fenêtre de Hann
        for (int b = 0; b < BandCount; b++)
        {
            int lo = Math.Max(1, (int)Math.Floor(_bandLo[b] / binHz));
            int hi = Math.Min(FftSize / 2 - 1, Math.Max(lo, (int)Math.Ceiling(_bandHi[b] / binHz)));
            double peak = 0;
            for (int k = lo; k <= hi; k++)
            {
                double mag = Math.Sqrt(_re[k] * _re[k] + _im[k] * _im[k]) / norm;
                if (mag > peak) peak = mag;
            }
            double db = 20 * Math.Log10(peak + 1e-12);
            double level = Math.Clamp((db - FloorDb) / -FloorDb, 0, 1);
            // Attaque rapide, retombée progressive.
            _bands[b] = level > _bands[b] ? level : _bands[b] * 0.82 + level * 0.18;
        }

        double bass = Average(20, 150), mid = Average(250, 2000), treble = Average(2000, 16000);
        double overall = Average(20, 16000) * 0.5 + Math.Max(bass, Math.Max(mid, treble)) * 0.5;

        // Détection de battement : énergie des basses comparée à sa moyenne glissante (~1 s).
        _bassHistory.Enqueue(bass);
        while (_bassHistory.Count > 90) _bassHistory.Dequeue();
        double avg = 0;
        foreach (var v in _bassHistory) avg += v;
        avg /= _bassHistory.Count;
        if (bass > avg * 1.25 + 0.04 && bass > 0.25 && _time - _lastBeatTime > 0.22)
        {
            _beatCounter++;
            _lastBeatTime = _time;
        }

        // Détection de pic : niveau global nettement au-dessus de sa moyenne récente.
        _levelHistory.Enqueue(overall);
        while (_levelHistory.Count > 45) _levelHistory.Dequeue();
        double lavg = 0;
        foreach (var v in _levelHistory) lavg += v;
        lavg /= _levelHistory.Count;
        if (overall > lavg * 1.3 + 0.05 && overall > 0.3 && _time - _lastPeakTime > 0.12)
        {
            _peakCounter++;
            _lastPeakTime = _time;
        }

        if (rms > 1e-4) _lastSignalTime = _time;

        _snapshot = new AudioSnapshot
        {
            Bands = (double[])_bands.Clone(),
            BandFrequencies = _bandFreq,
            Bass = bass,
            Mid = mid,
            Treble = treble,
            Level = Math.Clamp(overall, 0, 1),
            BeatCounter = _beatCounter,
            PeakCounter = _peakCounter,
            IsActive = _time - _lastSignalTime < 2.0,
        };
    }

    private double Average(double fmin, double fmax)
    {
        double sum = 0;
        int n = 0;
        for (int b = 0; b < BandCount; b++)
        {
            if (_bandFreq[b] < fmin || _bandFreq[b] > fmax) continue;
            sum += _bands[b];
            n++;
        }
        return n == 0 ? 0 : sum / n;
    }
}
