using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GHubClick.App.Services;
using GHubClick.Core.Audio;
using GHubClick.Core.Color;
using GHubClick.Core.Effects;
using GHubClick.Core.Input;
using GHubClick.Core.Screen;

namespace GHubClick.App.Controls;

/// <summary>
/// Entrées simulées partagées par les mini-aperçus (musique, frappes, écran, capteurs), afin que les effets
/// réactifs s'animent dans la liste sans démarrer de capture réelle.
/// </summary>
public sealed class SyntheticInputs
{
    private readonly KeyboardActivity _keyboard = new();
    private readonly Random _random = new(7);
    private double _nextPress;
    private readonly double[] _freqs = Enumerable.Range(0, AudioAnalyzer.BandCount)
        .Select(i => AudioAnalyzer.MinFrequency * Math.Pow(AudioAnalyzer.MaxFrequency / AudioAnalyzer.MinFrequency, (i + 0.5) / AudioAnalyzer.BandCount))
        .ToArray();
    private readonly byte[] _screen = new byte[16 * 9 * 3];
    private long _screenSeq;

    public AudioSnapshot Audio { get; private set; } = AudioSnapshot.Silent;
    public ScreenSnapshot Screen { get; private set; } = ScreenSnapshot.Empty;
    public KeyboardSnapshot Keyboard { get; private set; } = KeyboardSnapshot.Empty;
    public SensorSnapshot Sensors { get; private set; } = SensorSnapshot.Empty;

    public void Update(double now)
    {
        // Musique : temps fort toutes les 0,5 s (120 BPM), spectre qui respire.
        double beatPhase = now * 2 % 1;
        double kick = Math.Exp(-beatPhase * 6);
        var bands = new double[AudioAnalyzer.BandCount];
        for (int i = 0; i < bands.Length; i++)
        {
            double low = i < 8 ? kick : 0;
            bands[i] = Math.Clamp(0.25 + 0.2 * Math.Sin(now * 3 + i * 0.6) + 0.5 * low, 0, 1);
        }
        Audio = new AudioSnapshot
        {
            Bands = bands,
            BandFrequencies = _freqs,
            Bass = bands.Take(8).Average(),
            Mid = bands.Skip(8).Take(12).Average(),
            Treble = bands.Skip(20).Average(),
            Level = 0.35 + 0.45 * kick,
            BeatCounter = (long)(now * 2),
            PeakCounter = (long)(now * 2),
            IsActive = true,
        };

        // Frappes : une touche au hasard environ trois fois par seconde.
        if (now >= _nextPress)
        {
            _keyboard.RegisterPress(_random.Next(5), now);
            _nextPress = now + 0.15 + _random.NextDouble() * 0.4;
        }
        Keyboard = _keyboard.Snapshot(now);

        // Écran : bandes de couleur qui défilent lentement.
        long seq = (long)(now * 10);
        if (seq != _screenSeq)
        {
            _screenSeq = seq;
            for (int y = 0; y < 9; y++)
                for (int x = 0; x < 16; x++)
                {
                    var c = RgbColor.FromHsv(now * 30 + x * 18, 0.9, 0.9);
                    int o = (y * 16 + x) * 3;
                    _screen[o] = c.R; _screen[o + 1] = c.G; _screen[o + 2] = c.B;
                }
            Screen = new ScreenSnapshot(16, 9, (byte[])_screen.Clone(), seq);
        }

        Sensors = new SensorSnapshot(60 + 30 * Math.Sin(now * 0.7), 0.5 + 0.45 * Math.Sin(now * 0.7), "Simulation");
    }
}

/// <summary>Mini-aperçu animé d'un effet : cinq pastilles, une par zone.</summary>
public sealed class EffectThumbnail : StackPanel
{
    private readonly EffectRenderer _renderer;
    private readonly ParameterValues _values;
    private readonly EffectContext _ctx = new() { Random = new Random(11) };
    private readonly SolidColorBrush[] _brushes = new SolidColorBrush[5];
    private readonly RgbColor[] _zones = new RgbColor[5];
    private double _start = double.NaN;
    private double _last;

    public EffectThumbnail(EffectDescriptor descriptor)
    {
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Center;
        IsHitTestVisible = false;
        var values = descriptor.DefaultValues();
        if (descriptor.Id == EffectLibrary.AnimationId && AppServices.Instance.Animations.All.FirstOrDefault() is { } a)
            values["animation"] = a.Id;
        _values = descriptor.CreateValues(values);
        _renderer = descriptor.Factory();
        _ctx.Animations = AppServices.Instance.Animations;
        for (int i = 0; i < 5; i++)
        {
            _brushes[i] = new SolidColorBrush(Colors.Black);
            Children.Add(new Border
            {
                Width = i == 4 ? 9 : 12,
                Height = 18,
                Margin = new Thickness(0, 0, 2, 0),
                CornerRadius = new CornerRadius(3),
                Background = _brushes[i],
            });
        }
    }

    public void Step(double now, SyntheticInputs inputs)
    {
        if (double.IsNaN(_start)) { _start = now; _last = now; }
        _ctx.Time = now - _start;
        _ctx.Now = now;
        _ctx.DeltaTime = Math.Clamp(now - _last, 0, 0.5);
        _last = now;
        _ctx.Audio = inputs.Audio;
        _ctx.Screen = inputs.Screen;
        _ctx.Keyboard = inputs.Keyboard;
        _ctx.Sensors = inputs.Sensors;
        try
        {
            _renderer.Render(_ctx, _values, _zones);
        }
        catch (Exception)
        {
            return;
        }
        for (int i = 0; i < 5; i++)
        {
            var c = _zones[i];
            if (_brushes[i].Color.R != c.R || _brushes[i].Color.G != c.G || _brushes[i].Color.B != c.B)
                _brushes[i].Color = Color.FromRgb(c.R, c.G, c.B);
        }
    }
}
