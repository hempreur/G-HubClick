using System;
using System.Runtime.Versioning;
using System.Threading;
using RgbFusion.Core.Audio;
using RgbFusion.Core.Diagnostics;
using RgbFusion.Core.Effects;
using RgbFusion.Core.Engine;
using RgbFusion.Core.Input;
using RgbFusion.Core.Screen;

namespace RgbFusion.Platform;

/// <summary>
/// Regroupe les entrées des effets réactifs. Les services (capture audio, analyse d'écran, capteurs)
/// ne fonctionnent que lorsqu'un effet en a besoin, afin de limiter la consommation.
/// Le crochet clavier est géré par l'application (thread de l'interface).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class InputHub : IInputSource, IDisposable
{
    private readonly DiagnosticLog _log;
    private readonly CpuSensors _sensors = new();
    private Timer? _sensorTimer;
    private volatile SensorSnapshot _sensorSnapshot = SensorSnapshot.Empty;
    private EffectInputs _active = EffectInputs.None;

    public InputHub(DiagnosticLog log)
    {
        _log = log;
        AudioAnalyzer = new AudioAnalyzer();
        Audio = new WasapiLoopbackCapture(AudioAnalyzer, log);
        ScreenCapture = new ScreenCapture(log);
    }

    public AudioAnalyzer AudioAnalyzer { get; }
    public WasapiLoopbackCapture Audio { get; }
    public ScreenCapture ScreenCapture { get; }
    public KeyboardActivity KeyboardActivity { get; } = new();

    public EffectInputs ActiveInputs => _active;

    /// <summary>Démarre ou arrête les services selon les entrées requises.</summary>
    public void Apply(EffectInputs required, bool suspended)
    {
        if (suspended) required = EffectInputs.None;
        bool audio = required.HasFlag(EffectInputs.Audio);
        bool screen = required.HasFlag(EffectInputs.Screen);
        bool sensors = required.HasFlag(EffectInputs.Sensors);

        if (audio && !Audio.IsRunning) { Audio.Start(); _log.Info("Entrées", "Analyse audio activée."); }
        else if (!audio && Audio.IsRunning) { Audio.Stop(); _log.Info("Entrées", "Analyse audio arrêtée."); }

        if (screen && !ScreenCapture.IsRunning) { ScreenCapture.Start(); _log.Info("Entrées", "Analyse d'écran activée."); }
        else if (!screen && ScreenCapture.IsRunning) { ScreenCapture.Stop(); _log.Info("Entrées", "Analyse d'écran arrêtée."); }

        if (sensors && _sensorTimer is null)
        {
            _sensorTimer = new Timer(_ => { try { _sensorSnapshot = _sensors.Read(); } catch (Exception) { } }, null, 0, 1000);
        }
        else if (!sensors && _sensorTimer != null)
        {
            _sensorTimer.Dispose();
            _sensorTimer = null;
        }
        _active = required;
    }


    AudioSnapshot IInputSource.Audio => Audio.IsRunning ? AudioAnalyzer.Snapshot : AudioSnapshot.Silent;
    public ScreenSnapshot Screen => ScreenCapture.Latest;
    public KeyboardSnapshot Keyboard(double now) => KeyboardActivity.Snapshot(now);
    public SensorSnapshot Sensors => _sensorSnapshot;

    /// <summary>Lecture ponctuelle des capteurs (outil de diagnostic).</summary>
    public SensorSnapshot ReadSensorsNow()
    {
        _sensors.Read();
        Thread.Sleep(250);
        return _sensors.Read();
    }

    public void Dispose()
    {
        Audio.Dispose();
        ScreenCapture.Dispose();
        _sensorTimer?.Dispose();
        _sensors.Dispose();
    }
}
