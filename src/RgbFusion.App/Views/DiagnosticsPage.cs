using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using RgbFusion.App.Controls;
using RgbFusion.App.Services;
using RgbFusion.Core.Color;
using RgbFusion.Core.Diagnostics;
using RgbFusion.Core.Effects;
using RgbFusion.Core.Engine;
using RgbFusion.Core.Layout;
using RgbFusion.Devices;

namespace RgbFusion.App.Views;

/// <summary>Mire de test : allume chaque zone successivement puis le clavier en rouge, vert, bleu et blanc.</summary>
internal sealed class TestPatternSource : IFrameSource
{
    private readonly double _start;
    public TestPatternSource(double start) => _start = start;
    public const double StepSeconds = 1.0;
    public const int Steps = 9;

    public static string Describe(int step) => step switch
    {
        < 5 => $"Zone {step + 1} seule en blanc — {G213Layout.ZoneNames[step]}",
        5 => "Tout le clavier en rouge",
        6 => "Tout le clavier en vert",
        7 => "Tout le clavier en bleu",
        _ => "Tout le clavier en blanc",
    };

    public int Step(double now) => (int)Math.Floor((now - _start) / StepSeconds);

    public EffectInputs Inputs(IAnimationLookup animations) => EffectInputs.None;

    public void Render(EffectContext context, double now, Span<RgbColor> output)
    {
        int step = Step(now);
        for (int i = 0; i < output.Length; i++)
        {
            output[i] = step switch
            {
                < 5 => i == step ? RgbColor.White : RgbColor.Black,
                5 => new RgbColor(255, 0, 0),
                6 => new RgbColor(0, 255, 0),
                7 => new RgbColor(0, 0, 255),
                _ => RgbColor.White,
            };
        }
    }
}

/// <summary>Outil de diagnostic de la connexion au clavier.</summary>
public sealed class DiagnosticsPage : PageBase
{
    private readonly TextBlock _device = new() { TextWrapping = TextWrapping.Wrap, LineHeight = 21 };
    private readonly TextBlock _interfaces = new() { TextWrapping = TextWrapping.Wrap, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 11 };
    private readonly TextBlock _stats = new() { TextWrapping = TextWrapping.Wrap, LineHeight = 21 };
    private readonly TextBlock _inputs = new() { TextWrapping = TextWrapping.Wrap, LineHeight = 21 };
    private readonly TextBlock _testStatus = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) };
    private readonly ListBox _log = new() { Height = 260, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 11 };
    private readonly KeyboardView _keyboard = new() { MaxHeight = 200 };
    private readonly Button _resume;
    private readonly DispatcherTimer _testTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly TextBlock _probeStatus = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) };
    private readonly Button _probeSeen;
    private readonly DispatcherTimer _probeTimer = new() { Interval = TimeSpan.FromMilliseconds(1600) };
    private readonly System.Collections.Generic.List<int> _probeFound = new();
    private int _probeIndex;
    private const int ProbeFirst = 6, ProbeLast = 31;
    private TestPatternSource? _test;
    private bool _engineStopped;

    public DiagnosticsPage()
    {
        var root = new StackPanel { Margin = new Thickness(28, 24, 14, 24) };
        root.Children.Add(Header("Diagnostics",
            "Vérifiez la détection du clavier, testez chaque zone et consultez le journal. Les tests sur le clavier physique se valident visuellement : regardez le clavier pendant le test."));

        var cards = new System.Collections.Generic.List<UIElement>();
        var dev = new StackPanel();
        dev.Children.Add(_device);
        dev.Children.Add(Row(
            Ui.MakeButton("Rechercher le clavier", (_, _) => { S.Devices.Scan(); Refresh(); }),
            Ui.MakeButton("Lister les interfaces HID Logitech", (_, _) => ListInterfaces())));
        dev.Children.Add(_interfaces);
        cards.Add(Card(dev, "Connexion au clavier"));

        var test = new StackPanel();
        test.Children.Add(Ui.Caption("La mire allume chaque zone séparément puis tout le clavier en rouge, vert, bleu et blanc. Vérifiez que chaque étape correspond à ce que vous voyez.", "Dim"));
        test.Children.Add(Row(
            Ui.MakeButton("Lancer le test des zones", (_, _) => StartTest(), "AccentButton")));
        _testStatus.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        test.Children.Add(_testStatus);
        test.Children.Add(_keyboard);
        test.Children.Add(Ui.Caption("Effets matériels intégrés au G213 (fonctionnent sans le logiciel)"));
        _resume = Ui.MakeButton("Reprendre le contrôle logiciel", (_, _) => ResumeEngine(), "AccentButton");
        _resume.Visibility = Visibility.Collapsed;
        test.Children.Add(Row(
            Ui.MakeButton("Respiration matérielle", (_, _) => Hardware(k => k.StartHardwareBreathing(new RgbColor(0, 229, 255), 3000))),
            Ui.MakeButton("Cycle matériel", (_, _) => Hardware(k => k.StartHardwareCycle(6000))),
            _resume));
        cards.Add(Card(test, "Test de connexion"));

        var exp = new StackPanel();
        exp.Children.Add(Ui.Caption(
            "Le G213 est documenté avec 5 zones. Ces deux essais vérifient sur VOTRE clavier s'il accepte un découpage plus fin. " +
            "Ils n'envoient que des commandes de couleur (aucune écriture du firmware) ; « Reprendre le contrôle logiciel » rétablit votre profil.", "Dim"));
        _probeSeen = Ui.MakeButton("💡 Je vois une lumière", (_, _) => ProbeSeen(), "AccentButton");
        _probeSeen.Visibility = Visibility.Collapsed;
        exp.Children.Add(Row(
            Ui.MakeButton("1. Sonder des zones cachées (index 6 à 31)", (_, _) => StartZoneProbe()),
            Ui.MakeButton("2. Essai touche par touche (rangée en damier)", (_, _) => StartPerKeyTest())));
        _probeStatus.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        exp.Children.Add(_probeStatus);
        exp.Children.Add(Row(_probeSeen));
        cards.Add(Card(exp, "Expérimental — adressage touche par touche"));
        cards.Add(Card(_stats, "Communication USB"));
        var inputs = new StackPanel();
        inputs.Children.Add(_inputs);
        inputs.Children.Add(Row(Ui.MakeButton("Lire les capteurs maintenant", (_, _) => ReadSensors())));
        cards.Add(Card(inputs, "Entrées et services"));
        root.Children.Add(TwoColumns(cards.ToArray()));

        var log = new StackPanel();
        log.Children.Add(_log);
        log.Children.Add(Row(
            Ui.MakeButton("Exporter le rapport de diagnostic…", (_, _) => ExportReport()),
            Ui.MakeButton("Copier le journal", (_, _) => Clipboard.SetText(S.Log.Export()))));
        root.Children.Add(Card(log, "Journal"));
        Content = Scroll(root);

        _testTimer.Tick += (_, _) => TestTick();
        _probeTimer.Tick += (_, _) => ProbeTick();
        S.Log.EntryAdded += e => Dispatcher.BeginInvoke(() => AddLog(e));
        S.DeviceStatusChanged += () => { if (IsVisible) Refresh(); };
    }

    public override void OnShown()
    {
        _log.Items.Clear();
        foreach (var e in S.Log.Entries.TakeLast(300)) AddLog(e);
        Refresh();
    }

    public override void OnHidden()
    {
        if (_probeTimer.IsEnabled) FinishProbe(interrupted: true);
        StopTest();
        if (_engineStopped) ResumeEngine();
    }

    private void AddLog(LogEntry e)
    {
        if (!IsVisible) return;
        var t = new TextBlock { Text = e.ToString(), TextWrapping = TextWrapping.Wrap };
        if (e.Level == LogLevel.Erreur) t.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
        else if (e.Level == LogLevel.Avertissement) t.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
        _log.Items.Add(t);
        while (_log.Items.Count > 300) _log.Items.RemoveAt(0);
        _log.ScrollIntoView(t);
    }

    private void Refresh()
    {
        var d = S.Devices.Current;
        var sb = new StringBuilder();
        sb.AppendLine(S.Devices.Mode == DeviceMode.Reel ? "Mode : CONTRÔLE RÉEL" : "Mode : SIMULATION (aucune commande n'est envoyée à un clavier)");
        sb.AppendLine($"Périphérique : {d.Name}");
        sb.AppendLine($"Identifiant : {d.Identifier}");
        sb.AppendLine($"Zones RGB : {d.Capabilities.ZoneCount} — éclairage par touche : {(d.Capabilities.PerKeyLighting ? "oui" : "non")}");
        sb.AppendLine($"Effets matériels : {(d.Capabilities.HardwareEffects ? "oui" : "non")} — cadence max. : {d.Capabilities.MaxUpdatesPerSecond} mises à jour/s");
        sb.AppendLine($"Accès HID Windows : {(S.Devices.HidSupported ? "disponible" : "indisponible")}");
        if (S.Devices.LastFailure is { } f) sb.AppendLine("Dernier problème : " + f);
        _device.Text = sb.ToString().TrimEnd();
    }

    private void ListInterfaces()
    {
        try
        {
            var list = S.Devices.ListLogitechInterfaces();
            if (list.Count == 0)
            {
                _interfaces.Text = "Aucune interface HID Logitech trouvée. Vérifiez le câble USB et essayez un autre port.";
                return;
            }
            var sb = new StringBuilder();
            foreach (var i in list)
            {
                bool lighting = G213Protocol.IsLightingInterface(i);
                sb.AppendLine((lighting ? "► " : "  ") + i + (lighting ? "  ← interface d'éclairage G213" : ""));
            }
            _interfaces.Text = sb.ToString();
        }
        catch (Exception ex)
        {
            _interfaces.Text = "Énumération impossible : " + ex.Message;
        }
    }

    private void StartTest()
    {
        if (_engineStopped) ResumeEngine();
        _test = new TestPatternSource(S.Engine.Now);
        S.SetPreview(_test, onDevice: true);
        _testTimer.Start();
        if (S.Devices.Mode == DeviceMode.Simulation)
            S.Log.Warning("Diagnostic", "Test lancé en mode simulation : il ne s'affiche que sur le clavier virtuel.");
    }

    private void TestTick()
    {
        if (_test is null) return;
        if (S.LatestPreview is { } p) _keyboard.SetColors(p);
        int step = _test.Step(S.Engine.Now);
        if (step >= TestPatternSource.Steps)
        {
            StopTest();
            _testStatus.Text = S.Devices.Mode == DeviceMode.Reel
                ? "Test terminé. Si une étape ne correspondait pas au clavier, exportez le rapport de diagnostic."
                : "Test terminé en mode simulation (aucun clavier physique piloté).";
            return;
        }
        _testStatus.Text = $"Étape {step + 1}/{TestPatternSource.Steps} : {TestPatternSource.Describe(step)}";
    }

    private void StopTest()
    {
        _testTimer.Stop();
        if (_test != null && ReferenceEquals(S.Engine.PreviewSource, _test)) S.SetPreview(null, false);
        _test = null;
    }

    private void Hardware(Action<G213Keyboard> action)
    {
        if (S.Devices.RealDevice is not G213Keyboard kb)
        {
            Ui.Error(Window.GetWindow(this), "Aucun G213 physique connecté : les effets matériels ne peuvent pas être testés.");
            return;
        }
        StopTest();
        S.Engine.Stop();
        _engineStopped = true;
        try
        {
            action(kb);
            _resume.Visibility = Visibility.Visible;
            _testStatus.Text = "Effet matériel envoyé : le clavier anime lui-même l'éclairage. Le logiciel n'envoie plus rien jusqu'à « Reprendre le contrôle logiciel ».";
            S.Log.Info("Diagnostic", "Effet matériel envoyé au clavier.");
        }
        catch (Exception ex)
        {
            S.Log.Error("Diagnostic", "Échec de l'effet matériel : " + ex.Message);
            ResumeEngine();
        }
    }

    // ------------------------------------------------------------ expérimental : adressage fin

    private G213Keyboard? RequireRealKeyboard()
    {
        if (S.Devices.RealDevice is G213Keyboard kb) return kb;
        Ui.Error(Window.GetWindow(this), "Cet essai nécessite le G213 physique connecté (il est sans objet en mode simulation).");
        return null;
    }

    private void PauseEngineForExperiment()
    {
        StopTest();
        if (!_engineStopped)
        {
            S.Engine.Stop();
            _engineStopped = true;
        }
        _resume.Visibility = Visibility.Visible;
    }

    private void StartZoneProbe()
    {
        var kb = RequireRealKeyboard();
        if (kb is null) return;
        PauseEngineForExperiment();
        _probeFound.Clear();
        _probeIndex = ProbeFirst;
        try
        {
            kb.SetAllZones(RgbColor.Black);
            kb.SendExperimental(G213Protocol.ProbeZone((byte)_probeIndex, RgbColor.White));
        }
        catch (Exception ex)
        {
            S.Log.Error("Expérimental", "Sondage interrompu : " + ex.Message);
            ResumeEngine();
            return;
        }
        _probeSeen.Visibility = Visibility.Visible;
        UpdateProbeStatus();
        _probeTimer.Start();
        S.Log.Info("Expérimental", $"Sondage des index de zone {ProbeFirst} à {ProbeLast} (clavier éteint, chaque index envoyé en blanc).");
    }

    private void UpdateProbeStatus()
        => _probeStatus.Text = $"Index {_probeIndex} envoyé en blanc ({_probeIndex - ProbeFirst + 1}/{ProbeLast - ProbeFirst + 1}). " +
                               "Regardez le clavier : si une partie s'allume, cliquez « Je vois une lumière ».";

    private void ProbeSeen()
    {
        if (!_probeFound.Contains(_probeIndex)) _probeFound.Add(_probeIndex);
        S.Log.Info("Expérimental", $"Lumière signalée pour l'index {_probeIndex}.");
    }

    private void ProbeTick()
    {
        if (S.Devices.RealDevice is not G213Keyboard kb) { FinishProbe(interrupted: true); return; }
        try
        {
            kb.SetAllZones(RgbColor.Black);
            _probeIndex++;
            if (_probeIndex > ProbeLast) { FinishProbe(interrupted: false); return; }
            kb.SendExperimental(G213Protocol.ProbeZone((byte)_probeIndex, RgbColor.White));
            UpdateProbeStatus();
        }
        catch (Exception ex)
        {
            S.Log.Error("Expérimental", "Sondage interrompu : " + ex.Message);
            FinishProbe(interrupted: true);
        }
    }

    private void FinishProbe(bool interrupted)
    {
        _probeTimer.Stop();
        _probeSeen.Visibility = Visibility.Collapsed;
        string result = interrupted
            ? "Sondage interrompu."
            : _probeFound.Count == 0
                ? "Aucun index supplémentaire n'a allumé le clavier : votre G213 n'accepte que les zones 1 à 5."
                : "Index ayant allumé une partie du clavier : " + string.Join(", ", _probeFound) +
                  ". Notez quelles touches s'allumaient : ces zones supplémentaires pourront être ajoutées au logiciel.";
        _probeStatus.Text = result;
        S.Log.Info("Expérimental", result);
        ResumeEngine();
        _probeStatus.Text = result;
    }

    // Rangée « A Z E R T Y U I O P ^ $ » (codes d'usage HID des positions physiques).
    private static readonly byte[] TopLetterRow = { 0x14, 0x1A, 0x08, 0x15, 0x17, 0x1C, 0x18, 0x0C, 0x12, 0x13, 0x2F, 0x30 };

    private void StartPerKeyTest()
    {
        var kb = RequireRealKeyboard();
        if (kb is null) return;
        var opened = S.Devices.OpenInterfaceWithOutputLength(G213Protocol.PerKeyReportLength);
        if (opened is null)
        {
            const string msg = "Votre G213 n'expose aucune interface HID acceptant les trames « touche par touche » de 64 octets " +
                               "(celles des G410/G810). Le clavier ne peut donc pas recevoir de couleur par touche : c'est une limite matérielle, " +
                               "l'éclairage reste en 5 zones. Le sondage des zones cachées (essai 1) reste possible.";
            _probeStatus.Text = msg;
            S.Log.Info("Expérimental", msg);
            ListInterfaces();
            return;
        }
        PauseEngineForExperiment();
        try
        {
            using var transport = opened.Value.Transport;
            kb.SetAllZones(RgbColor.Black);
            var keys = TopLetterRow.Select((code, i) => (code, i % 2 == 0 ? new RgbColor(255, 0, 40) : new RgbColor(0, 90, 255))).ToList();
            transport.Write(G213Protocol.PerKeyFrame(keys));
            kb.SendExperimental(G213Protocol.PerKeyCommit());
            _probeStatus.Text = "Trame envoyée : la rangée A Z E R T Y U I O P ^ $ devrait s'afficher en damier rouge/bleu, le reste éteint. " +
                                "Si c'est le cas, l'éclairage par touche est possible sur votre clavier : signalez-le. Sinon, seules les 5 zones sont pilotables.";
            S.Log.Info("Expérimental", $"Trame par touche envoyée sur {opened.Value.Info}.");
        }
        catch (Exception ex)
        {
            _probeStatus.Text = "Le clavier a refusé la trame par touche : " + ex.Message + ". L'éclairage reste limité aux 5 zones.";
            S.Log.Info("Expérimental", _probeStatus.Text);
            ResumeEngine();
        }
    }

    private void ResumeEngine()
    {
        S.Dispatcher.ForceRefresh();
        S.Engine.Start();
        _engineStopped = false;
        _resume.Visibility = Visibility.Collapsed;
        _testStatus.Text = "Contrôle logiciel repris.";
    }

    private void ReadSensors()
    {
        var s = S.Inputs.ReadSensorsNow();
        S.Log.Info("Capteurs", s.HasTemperature
            ? $"Température : {s.CpuTemperatureCelsius:0.0} °C ({s.TemperatureSource}) — charge processeur {s.CpuLoad * 100:0} %"
            : $"Température indisponible sur ce PC (aucune zone thermique exposée par Windows) — charge processeur {s.CpuLoad * 100:0} %");
    }

    public override void OnFrame()
    {
        _stats.Text =
            $"Images moteur : {S.Engine.MeasuredFps:0} / s (cible {S.Engine.TargetFps})\n" +
            $"Images envoyées au clavier : {S.Dispatcher.FramesSent}\n" +
            $"Commandes USB envoyées : {S.Dispatcher.PacketsSent}\n" +
            $"Erreurs : {S.Dispatcher.Errors}" + (S.Dispatcher.LastError is { } e ? $" — dernière : {e}" : "");
        var a = S.Inputs.Audio;
        _inputs.Text =
            $"Audio (WASAPI loopback) : {(a.IsRunning ? "actif — " + (a.DeviceDescription ?? "initialisation") : "arrêté (aucun effet musical actif)")}{(a.LastError is { } ae ? " — " + ae : "")}\n" +
            $"Analyse d'écran : {(S.Inputs.ScreenCapture.IsRunning ? "active" : "arrêtée")}{(S.Inputs.ScreenCapture.LastError is { } se ? " — " + se : "")}\n" +
            $"Effets réactifs à la frappe : {(S.Hook.IsInstalled ? "actifs (zones uniquement)" : "inactifs")}\n" +
            $"Logiciels RGB détectés : {(S.Conflicts.Count == 0 ? "aucun" : string.Join(", ", S.Conflicts))}";
        if (_test is null && S.LatestActive is { } act) _keyboard.SetColors(act);
    }

    private void ExportReport()
    {
        var dlg = new SaveFileDialog { Filter = "Rapport texte (*.txt)|*.txt", FileName = $"RGBFusion-diagnostic-{DateTime.Now:yyyyMMdd-HHmm}.txt" };
        if (dlg.ShowDialog() != true) return;
        var sb = new StringBuilder();
        sb.AppendLine("RGB Fusion Studio — rapport de diagnostic");
        sb.AppendLine($"Date : {DateTime.Now:F}");
        sb.AppendLine($"Version : {typeof(DiagnosticsPage).Assembly.GetName().Version}");
        sb.AppendLine($"Système : {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture}) — .NET {Environment.Version}");
        sb.AppendLine();
        sb.AppendLine(_device.Text);
        sb.AppendLine();
        ListInterfaces();
        sb.AppendLine("Interfaces HID Logitech :");
        sb.AppendLine(_interfaces.Text);
        sb.AppendLine(_stats.Text);
        sb.AppendLine(_inputs.Text);
        sb.AppendLine();
        sb.AppendLine("Journal :");
        sb.Append(S.Log.Export());
        try { File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8); }
        catch (Exception ex) { Ui.Error(Window.GetWindow(this), "Écriture impossible : " + ex.Message); }
    }
}
