using System;
using System.Diagnostics;
using System.Threading;
using RgbFusion.Core.Animation;
using RgbFusion.Core.Audio;
using RgbFusion.Core.Color;
using RgbFusion.Core.Composition;
using RgbFusion.Core.Effects;
using RgbFusion.Core.Input;
using RgbFusion.Core.Layout;
using RgbFusion.Core.Screen;

namespace RgbFusion.Core.Engine;

/// <summary>Sources d'entrée des effets réactifs.</summary>
public interface IInputSource
{
    AudioSnapshot Audio { get; }
    ScreenSnapshot Screen { get; }
    KeyboardSnapshot Keyboard(double now);
    SensorSnapshot Sensors { get; }
}

public sealed class NullInputSource : IInputSource
{
    public static NullInputSource Instance { get; } = new();
    public AudioSnapshot Audio => AudioSnapshot.Silent;
    public ScreenSnapshot Screen => ScreenSnapshot.Empty;
    public KeyboardSnapshot Keyboard(double now) => KeyboardSnapshot.Empty;
    public SensorSnapshot Sensors => SensorSnapshot.Empty;
}

/// <summary>Source d'images (pile de calques, lecture de timeline...).</summary>
public interface IFrameSource
{
    EffectInputs Inputs(IAnimationLookup animations);
    void Render(EffectContext context, double now, Span<RgbColor> output);
}

/// <summary>Source d'images basée sur une pile de calques.</summary>
public sealed class SetupFrameSource : IFrameSource
{
    private readonly Compositor _compositor = new();
    private volatile LightingSetup _setup;

    public SetupFrameSource(LightingSetup setup)
    {
        setup.Normalize();
        _setup = setup;
    }

    public LightingSetup Setup => _setup;

    /// <summary>Remplace le réglage (copie conseillée). L'état des calques inchangés est conservé.</summary>
    public void Update(LightingSetup setup)
    {
        setup.Normalize();
        _setup = setup;
    }

    public void Restart() => _compositor.Reset();

    public EffectInputs Inputs(IAnimationLookup animations) => Compositor.RequiredInputs(_setup, animations);

    public void Render(EffectContext context, double now, Span<RgbColor> output) => _compositor.Render(_setup, context, now, output);
}

/// <summary>Lecture contrôlée d'une animation (lecture, pause, arrêt, déplacement de la tête de lecture).</summary>
public sealed class TimelineFrameSource : IFrameSource
{
    private readonly object _lock = new();
    private readonly AnimationPlayer _player = new();
    private CustomAnimation _animation = CustomAnimation.CreateEmpty();
    private bool _playing;
    private double _position;
    private double _playStartedAt;
    private double _positionAtStart;
    private double _lastNow;

    public bool IsPlaying { get { lock (_lock) return _playing; } }

    public void SetAnimation(CustomAnimation animation)
    {
        lock (_lock) _animation = animation;
    }

    public void Play(double now)
    {
        lock (_lock)
        {
            if (_playing) return;
            var (_, finished) = _animation.LocalTime(_position);
            if (finished) _position = 0;
            _playing = true;
            _playStartedAt = now;
            _positionAtStart = _position;
        }
    }

    public void Pause(double now)
    {
        lock (_lock)
        {
            if (!_playing) return;
            _position = _positionAtStart + (now - _playStartedAt);
            _playing = false;
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _playing = false;
            _position = 0;
            _player.Reset();
        }
    }

    public void Seek(double playTime, double now)
    {
        lock (_lock)
        {
            _position = Math.Max(0, playTime);
            _positionAtStart = _position;
            _playStartedAt = now;
        }
    }

    /// <summary>Temps de lecture total écoulé (boucles comprises).</summary>
    public double PlayTime(double now)
    {
        lock (_lock) return _playing ? _positionAtStart + (now - _playStartedAt) : _position;
    }

    /// <summary>Position locale dans l'animation (0..durée).</summary>
    public double LocalPosition(double now)
    {
        lock (_lock) return _animation.LocalTime(_playing ? _positionAtStart + (now - _playStartedAt) : _position).Local;
    }

    public EffectInputs Inputs(IAnimationLookup animations)
    {
        var inputs = EffectInputs.None;
        lock (_lock)
            foreach (var o in _animation.Overlays)
                inputs |= EffectLibrary.Find(o.EffectId)?.Inputs ?? EffectInputs.None;
        return inputs;
    }

    public void Render(EffectContext context, double now, Span<RgbColor> output)
    {
        lock (_lock)
        {
            double t = _playing ? _positionAtStart + (now - _playStartedAt) : _position;
            context.Now = now;
            context.DeltaTime = Math.Clamp(now - _lastNow, 0, 0.5);
            _lastNow = now;
            context.Time = t;
            bool finished = _player.Render(_animation, t, context, output);
            if (finished && _playing)
            {
                _playing = false;
                _position = t;
            }
        }
    }
}

/// <summary>
/// Moteur d'éclairage temps réel : calcule l'image active (envoyée au clavier) et une image d'aperçu
/// (affichée sur le clavier virtuel, et éventuellement sur le clavier physique).
/// </summary>
public sealed class LightingEngine : IDisposable
{
    private readonly FrameDispatcher _dispatcher;
    private readonly IInputSource _inputs;
    private readonly Func<double> _clock;
    private readonly EffectContext _activeContext = new();
    private readonly EffectContext _previewContext = new();
    private readonly RgbColor[] _active = new RgbColor[G213Layout.ZoneCount];
    private readonly RgbColor[] _preview = new RgbColor[G213Layout.ZoneCount];
    private readonly RgbColor[] _output = new RgbColor[G213Layout.ZoneCount];
    private readonly object _renderLock = new();
    private Thread? _thread;
    private volatile bool _running;
    private volatile IFrameSource _activeSource;
    private volatile IFrameSource? _previewSource;
    private volatile bool _previewOnDevice;
    private readonly Stopwatch _fpsWatch = Stopwatch.StartNew();
    private int _fpsFrames;

    public LightingEngine(FrameDispatcher dispatcher, IInputSource? inputs = null, Func<double>? clock = null)
    {
        _dispatcher = dispatcher;
        _inputs = inputs ?? NullInputSource.Instance;
        var sw = Stopwatch.StartNew();
        _clock = clock ?? (() => sw.Elapsed.TotalSeconds);
        _activeSource = new SetupFrameSource(new LightingSetup());
    }

    public double Now => _clock();

    /// <summary>Images par seconde visées (10 à 60).</summary>
    public int TargetFps { get; set; } = 30;

    /// <summary>Multiplicateur de luminosité appliqué en mode économie d'énergie (0..1).</summary>
    public double PowerBrightness { get; set; } = 1;

    /// <summary>Éclairage allumé. Éteint : le clavier reçoit du noir.</summary>
    public bool LightsOn { get; set; } = true;

    public IAnimationLookup Animations { get; set; } = EmptyAnimationLookup.Instance;

    /// <summary>Calibrage appliqué uniquement aux couleurs envoyées au clavier physique.</summary>
    public ColorLut Calibration { get; set; } = ColorLut.Identity;

    public double MeasuredFps { get; private set; }

    public IFrameSource ActiveSource => _activeSource;
    public IFrameSource? PreviewSource => _previewSource;
    public bool PreviewOnDevice => _previewOnDevice;

    /// <summary>Déclenché après chaque image : (image active, image d'aperçu ou null).</summary>
    public event Action<RgbColor[], RgbColor[]?>? FrameRendered;

    public void SetActiveSource(IFrameSource source)
    {
        _activeSource = source;
        _dispatcher.ForceRefresh();
    }

    public void SetPreview(IFrameSource? source, bool onDevice)
    {
        _previewSource = source;
        _previewOnDevice = source != null && onDevice;
        _dispatcher.ForceRefresh();
    }

    /// <summary>Entrées requises par les sources actuellement rendues.</summary>
    public EffectInputs RequiredInputs()
    {
        var inputs = _activeSource.Inputs(Animations);
        var p = _previewSource;
        if (p != null) inputs |= p.Inputs(Animations);
        return inputs;
    }

    /// <summary>Calcule et transmet une image (utilisé par la boucle et par les tests).</summary>
    public void RenderFrame(double now)
    {
        RgbColor[] activeCopy;
        RgbColor[]? previewCopy = null;
        lock (_renderLock)
        {
            Prepare(_activeContext, now);
            _activeSource.Render(_activeContext, now, _active);

            var preview = _previewSource;
            if (preview != null)
            {
                Prepare(_previewContext, now);
                preview.Render(_previewContext, now, _preview);
            }

            var deviceFrame = preview != null && _previewOnDevice ? _preview : _active;
            double factor = LightsOn ? Math.Clamp(PowerBrightness, 0, 1) : 0;
            var lut = Calibration;
            for (int i = 0; i < _output.Length; i++) _output[i] = lut.Apply(deviceFrame[i].Scale(factor));
            _dispatcher.Submit(_output, now);

            activeCopy = (RgbColor[])_active.Clone();
            if (preview != null) previewCopy = (RgbColor[])_preview.Clone();
        }

        _fpsFrames++;
        if (_fpsWatch.Elapsed.TotalSeconds >= 1)
        {
            MeasuredFps = _fpsFrames / _fpsWatch.Elapsed.TotalSeconds;
            _fpsFrames = 0;
            _fpsWatch.Restart();
        }
        FrameRendered?.Invoke(activeCopy, previewCopy);
    }

    private void Prepare(EffectContext ctx, double now)
    {
        ctx.Audio = _inputs.Audio;
        ctx.Screen = _inputs.Screen;
        ctx.Keyboard = _inputs.Keyboard(now);
        ctx.Sensors = _inputs.Sensors;
        ctx.Animations = Animations;
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _thread = new Thread(Loop) { IsBackground = true, Name = "RGB Fusion — moteur", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void Stop()
    {
        _running = false;
        _thread?.Join(1000);
        _thread = null;
    }

    private void Loop()
    {
        while (_running)
        {
            double start = _clock();
            try
            {
                RenderFrame(start);
            }
            catch (Exception)
            {
                // Le moteur ne s'arrête jamais sur une erreur ponctuelle ; le dispatcher journalise les erreurs USB.
            }
            double frame = 1.0 / Math.Clamp(TargetFps, 5, 60);
            double remaining = frame - (_clock() - start);
            if (remaining > 0) Thread.Sleep(TimeSpan.FromSeconds(remaining));
            else Thread.Yield();
        }
    }

    public void Dispose() => Stop();
}
