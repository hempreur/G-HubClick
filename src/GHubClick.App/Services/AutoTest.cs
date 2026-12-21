using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GHubClick.Core.Profiles;

namespace GHubClick.App.Services;

/// <summary>
/// Test de démarrage automatisé (utilisé par l'intégration continue) : ouvre chaque section,
/// laisse le moteur tourner, capture chaque écran en PNG et signale toute exception.
/// Lancement : G-HubClick.exe --autotest &lt;dossier de sortie&gt;
/// </summary>
public sealed class AutoTest
{
    private readonly MainWindow _window;
    private readonly string _output;
    private readonly List<string> _errors = new();
    private readonly Queue<Action> _steps = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(1200) };

    public AutoTest(MainWindow window, string output)
    {
        _window = window;
        _output = output;
        Directory.CreateDirectory(output);
    }

    public void RecordError(string message) => _errors.Add(message);

    public void Run()
    {
        var nav = new[]
        {
            "NavDashboard", "NavCustomize", "NavLibrary", "NavAnimator", "NavMusic",
            "NavScreen", "NavProfiles", "NavSettings", "NavDiagnostics",
        };
        // Tutoriel de premier lancement (données vierges) : quelques étapes capturées, puis « Passer ».
        _steps.Enqueue(() => { if (!_window.TutorialVisible) _errors.Add("Le tutoriel ne s'affiche pas au premier lancement."); });
        _steps.Enqueue(() => Capture("00-tutoriel-accueil"));
        _steps.Enqueue(() => { _window.TutorialNext(); _window.TutorialNext(); _window.TutorialNext(); });
        _steps.Enqueue(() => Capture("00-tutoriel-personnalisation"));
        _steps.Enqueue(() => { _window.SkipTutorial(); if (_window.TutorialVisible) _errors.Add("Le tutoriel ne se ferme pas."); });
        int index = 1;
        foreach (var name in nav)
        {
            string n = name;
            int i = index++;
            _steps.Enqueue(() => Select(n));
            _steps.Enqueue(() => Capture($"{i:00}-{n[3..].ToLowerInvariant()}-sombre"));
        }
        _steps.Enqueue(() => { ThemeManager.Apply(AppTheme.Clair); Select("NavDashboard"); });
        _steps.Enqueue(() => Capture("10-dashboard-clair"));
        _steps.Enqueue(() => Select("NavAnimator"));
        _steps.Enqueue(() => Capture("11-animator-clair"));
        // Retours sur des pages déjà construites (régression : reconstruction de Paramètres).
        _steps.Enqueue(() => Select("NavSettings"));
        _steps.Enqueue(() => Select("NavLibrary"));
        _steps.Enqueue(() => Select("NavSettings"));
        _steps.Enqueue(() => Select("NavCustomize"));
        _steps.Enqueue(() => Select("NavSettings"));
        _steps.Enqueue(() => Capture("12-parametres-revisite"));
        _steps.Enqueue(Finish);
        _timer.Tick += (_, _) =>
        {
            if (_steps.Count == 0) { _timer.Stop(); return; }
            try { _steps.Dequeue()(); }
            catch (Exception ex) { _errors.Add(ex.ToString()); }
        };
        _timer.Start();
    }

    private void Select(string name)
    {
        if (_window.FindName(name) is RadioButton rb) rb.IsChecked = true;
        else _errors.Add("Élément de navigation introuvable : " + name);
    }

    private void Capture(string name)
    {
        var root = (FrameworkElement)_window.Content;
        root.UpdateLayout();
        int w = Math.Max(1, (int)root.ActualWidth), h = Math.Max(1, (int)root.ActualHeight);
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(_window.Background, null, new Rect(0, 0, w, h));
            dc.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, w, h));
        }
        bmp.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(Path.Combine(_output, name + ".png"));
        encoder.Save(f);
    }

    private void Finish()
    {
        var s = AppServices.Instance;
        if (s.Engine.MeasuredFps <= 5) _errors.Add("Le moteur ne produit pas d'images.");
        var report = new List<string>
        {
            $"Images moteur mesurées : {s.Engine.MeasuredFps:0.0}/s",
            $"Mode périphérique : {s.Devices.Mode}",
            $"Profils : {s.Profiles.Count}, animations : {s.Animations.All.Count}",
            $"Erreurs : {_errors.Count}",
        };
        report.AddRange(s.Log.Entries.Where(e => e.Level == Core.Diagnostics.LogLevel.Erreur).Select(e => "Journal : " + e));
        report.AddRange(_errors);
        File.WriteAllLines(Path.Combine(_output, "rapport.txt"), report);
        File.WriteAllText(Path.Combine(_output, "journal.txt"), s.Log.Export());
        Application.Current.Shutdown(_errors.Count == 0 ? 0 : 2);
    }
}
