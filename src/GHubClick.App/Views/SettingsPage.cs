using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using GHubClick.App.Services;
using GHubClick.Core.Color;
using GHubClick.Core.Profiles;
using GHubClick.Platform;

namespace GHubClick.App.Views;

/// <summary>Mires affichées sur le clavier physique pendant le calibrage.</summary>
internal sealed class CalibrationPatternSource : GHubClick.Core.Engine.IFrameSource
{
    public string Pattern { get; set; } = "gris";

    public GHubClick.Core.Effects.EffectInputs Inputs(GHubClick.Core.Effects.IAnimationLookup animations) => GHubClick.Core.Effects.EffectInputs.None;

    public void Render(GHubClick.Core.Effects.EffectContext context, double now, Span<GHubClick.Core.Color.RgbColor> output)
    {
        for (int i = 0; i < output.Length; i++)
        {
            output[i] = Pattern switch
            {
                "blanc" => GHubClick.Core.Color.RgbColor.White,
                // Niveaux de gris : 10 %, 25 %, 50 %, 75 %, 100 % de gauche à droite.
                "gris" => GHubClick.Core.Color.RgbColor.White.Scale(new[] { 0.10, 0.25, 0.5, 0.75, 1.0 }[i]),
                "primaires" => new[]
                {
                    new GHubClick.Core.Color.RgbColor(255, 0, 0), new GHubClick.Core.Color.RgbColor(0, 255, 0), new GHubClick.Core.Color.RgbColor(0, 0, 255),
                    new GHubClick.Core.Color.RgbColor(255, 255, 0), new GHubClick.Core.Color.RgbColor(255, 128, 0),
                }[i],
                // Dégradé bleu → violet → rouge : vérifie que les tons intermédiaires ne sont pas délavés.
                _ => GHubClick.Core.Color.Gradient.FromColors(new GHubClick.Core.Color.RgbColor(0, 0, 255), new GHubClick.Core.Color.RgbColor(255, 0, 0)).Evaluate(i / 4.0),
            };
        }
    }
}

public sealed class SettingsPage : PageBase
{
    private readonly CalibrationPatternSource _pattern = new();
    private StackPanel _hotkeys = new();
    private readonly StackPanel _root = new() { Margin = new Thickness(28, 24, 14, 24) };

    public SettingsPage()
    {
        Content = Scroll(_root);
    }

    public override void OnShown() => Build();

    public override void OnHidden()
    {
        if (ReferenceEquals(S.Engine.PreviewSource, _pattern)) S.SetPreview(null, false);
    }

    private UIElement BuildCalibration()
    {
        var c = S.Settings.Calibration;
        var p = new StackPanel();
        p.Children.Add(Ui.Caption(
            "Les LED du G213 ne restituent pas les couleurs comme un écran : tons moyens trop clairs (dégradés délavés) et blanc souvent bleuté. " +
            "Ces réglages corrigent uniquement ce qui est envoyé au clavier. Affichez une mire, puis ajustez en regardant le clavier.", "Dim"));
        p.Children.Add(Ui.Switch("Appliquer le calibrage au clavier", c.Enabled, on => { c.Enabled = on; Save(); }));

        p.Children.Add(Ui.Caption("Mire affichée sur le clavier"));
        var mires = new WrapPanel();
        foreach (var (key, label) in new[] { ("aucune", "Aucune"), ("gris", "Niveaux de gris"), ("blanc", "Blanc"), ("degrade", "Dégradé bleu → rouge"), ("primaires", "Couleurs primaires") })
        {
            var rb = new RadioButton { Content = label, GroupName = "mire", IsChecked = ReferenceEquals(S.Engine.PreviewSource, _pattern) ? _pattern.Pattern == key : key == "aucune" };
            rb.SetResourceReference(StyleProperty, "ChipRadio");
            string k = key;
            rb.Checked += (_, _) =>
            {
                if (k == "aucune") { S.SetPreview(null, false); return; }
                _pattern.Pattern = k;
                S.SetPreview(_pattern, onDevice: true);
            };
            mires.Children.Add(rb);
        }
        p.Children.Add(mires);
        p.Children.Add(Ui.Caption("Niveaux de gris : les cinq zones doivent paraître régulièrement espacées, de très sombre (zone 1) à pleine intensité (zone 5). Blanc : ajustez les gains jusqu'à obtenir un blanc neutre.", "Dim"));

        Slider Add(string label, double min, double max, double value, string format, Action<double> set)
        {
            var text = Ui.Caption($"{label} : {value.ToString(format)}");
            var s = new Slider { Minimum = min, Maximum = max, Value = value, Width = 280, HorizontalAlignment = HorizontalAlignment.Left };
            s.ValueChanged += (_, e) => { text.Text = $"{label} : {e.NewValue.ToString(format)}"; set(e.NewValue); Save(); };
            p.Children.Add(text);
            p.Children.Add(s);
            return s;
        }
        Add("Gamma (1 = aucune correction)", ColorCalibration.MinGamma, ColorCalibration.MaxGamma, c.Gamma, "0.00", v => c.Gamma = v);
        Add("Gain rouge", ColorCalibration.MinGain, 1, c.RedGain, "0 %", v => c.RedGain = v);
        Add("Gain vert", ColorCalibration.MinGain, 1, c.GreenGain, "0 %", v => c.GreenGain = v);
        Add("Gain bleu", ColorCalibration.MinGain, 1, c.BlueGain, "0 %", v => c.BlueGain = v);
        p.Children.Add(Row(
            Ui.MakeButton("Point de départ G213", (_, _) => SetCalibration(ColorCalibration.G213Starting()), tooltip: "Gamma 1,8, vert 85 %, bleu 70 % — à affiner à l'œil"),
            Ui.MakeButton("Neutre", (_, _) => SetCalibration(ColorCalibration.Neutral()))));
        return p;
    }

    private void SetCalibration(ColorCalibration c)
    {
        S.Settings.Calibration = c;
        Save();
        Build();
    }

    private void Save() => S.ApplySettings();

    private void Build()
    {
        var st = S.Settings;
        _root.Children.Clear();
        _root.Children.Add(Header("Paramètres", "Tous les réglages sont enregistrés localement et appliqués immédiatement."));

        var cards = new System.Collections.Generic.List<UIElement>();

        // Apparence
        var look = new StackPanel();
        var dark = new RadioButton { Content = "Mode sombre", GroupName = "theme", IsChecked = st.Theme == AppTheme.Sombre };
        var light = new RadioButton { Content = "Mode clair", GroupName = "theme", IsChecked = st.Theme == AppTheme.Clair };
        dark.SetResourceReference(StyleProperty, "ChipRadio");
        light.SetResourceReference(StyleProperty, "ChipRadio");
        dark.Checked += (_, _) => { st.Theme = AppTheme.Sombre; ThemeManager.Apply(st.Theme); Save(); };
        light.Checked += (_, _) => { st.Theme = AppTheme.Clair; ThemeManager.Apply(st.Theme); Save(); };
        look.Children.Add(Row(dark, light));
        look.Children.Add(Ui.Caption("Transparence de la fenêtre (Windows 11)"));
        var transp = new WrapPanel();
        foreach (var (key, label) in new[] { ("acrylique", "Acrylique (transparent flouté)"), ("mica", "Mica (discret)"), ("aucune", "Opaque") })
        {
            var rb = new RadioButton { Content = label, GroupName = "transparence", IsChecked = st.Transparence == key };
            rb.SetResourceReference(StyleProperty, "ChipRadio");
            string k = key;
            rb.Checked += (_, _) => { st.Transparence = k; Save(); };
            transp.Children.Add(rb);
        }
        look.Children.Add(transp);
        look.Children.Add(Ui.Caption("Acrylique : ce qui se trouve derrière la fenêtre apparaît flouté, comme dans les menus de Windows. Mica : seul le fond d'écran teinte légèrement la fenêtre. Nécessite Windows 11 version 22H2 ou ultérieure.", "Dim"));
        look.Children.Add(Ui.Caption("Aide"));
        look.Children.Add(Row(Ui.MakeButton("Revoir le tutoriel", (_, _) =>
        {
            if (Window.GetWindow(this) is MainWindow w) w.StartTutorial();
        })));
        cards.Add(Card(look, "Apparence"));

        // Démarrage
        var start = new StackPanel();
        bool startup = OperatingSystem.IsWindows() && StartupManager.IsEnabled();
        start.Children.Add(Ui.Switch("Démarrer avec Windows", startup, on =>
        {
            try
            {
                StartupManager.SetEnabled(on, Environment.ProcessPath ?? "");
                st.StartWithWindows = on;
                Save();
            }
            catch (Exception ex)
            {
                Ui.Error(Window.GetWindow(this), "Modification du démarrage automatique impossible : " + ex.Message);
            }
        }));
        start.Children.Add(Ui.Switch("Démarrer réduit dans la zone de notification", st.StartMinimized, on => { st.StartMinimized = on; Save(); }));
        start.Children.Add(Ui.Switch("La fermeture de la fenêtre laisse l'application en arrière-plan", st.CloseToTray, on => { st.CloseToTray = on; Save(); }));
        start.Children.Add(Ui.Caption("Le dernier profil utilisé est toujours restauré au démarrage.", "Dim"));
        cards.Add(Card(start, "Démarrage et arrière-plan"));

        // Performances
        var perf = new StackPanel();
        perf.Children.Add(Ui.Caption("Images par seconde (moteur et USB)"));
        var fpsValue = Ui.Caption($"{st.TargetFps} images/s");
        var fps = new Slider { Minimum = 10, Maximum = 60, Value = st.TargetFps, TickFrequency = 5, IsSnapToTickEnabled = true, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
        fps.ValueChanged += (_, e) => { st.TargetFps = (int)e.NewValue; fpsValue.Text = $"{st.TargetFps} images/s"; Save(); };
        perf.Children.Add(fps);
        perf.Children.Add(fpsValue);
        perf.Children.Add(Ui.Caption("Le G213 est limité à 30 mises à jour par seconde ; seules les zones modifiées sont envoyées afin d'éviter un trafic USB excessif.", "Dim"));
        cards.Add(Card(perf, "Performances"));

        // Énergie
        var power = new StackPanel();
        power.Children.Add(Ui.Switch("Économie d'énergie sur batterie", st.PowerSavingOnBattery, on => { st.PowerSavingOnBattery = on; Save(); }));
        power.Children.Add(Ui.Switch("Économie d'énergie quand l'économiseur de batterie Windows est actif", st.PowerSavingOnBatterySaver, on => { st.PowerSavingOnBatterySaver = on; Save(); }));
        power.Children.Add(Ui.Caption("Luminosité en mode économie"));
        var psb = new Slider { Minimum = 5, Maximum = 100, Value = st.PowerSavingBrightness * 100, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
        psb.ValueChanged += (_, e) => { st.PowerSavingBrightness = e.NewValue / 100; Save(); };
        power.Children.Add(psb);
        power.Children.Add(Ui.Caption("Images par seconde en mode économie"));
        var psf = new Slider { Minimum = 5, Maximum = 30, Value = st.PowerSavingFps, TickFrequency = 5, IsSnapToTickEnabled = true, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
        psf.ValueChanged += (_, e) => { st.PowerSavingFps = (int)e.NewValue; Save(); };
        power.Children.Add(psf);
        power.Children.Add(Ui.Switch("Éteindre l'éclairage quand la session est verrouillée", st.TurnOffWhenLocked, on => { st.TurnOffWhenLocked = on; Save(); }));
        power.Children.Add(Ui.Switch("Éteindre l'éclairage à la mise en veille", st.TurnOffOnSleep, on => { st.TurnOffOnSleep = on; Save(); }));
        power.Children.Add(Ui.Caption("À la fermeture du logiciel"));
        var exit = new ComboBox { MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left };
        exit.Items.Add(new ComboBoxItem { Content = "Conserver les dernières couleurs", Tag = ExitBehavior.ConserverCouleurs });
        exit.Items.Add(new ComboBoxItem { Content = "Éteindre l'éclairage", Tag = ExitBehavior.Eteindre });
        exit.SelectedIndex = (int)st.OnExit;
        exit.SelectionChanged += (_, _) => { if (exit.SelectedItem is ComboBoxItem it) { st.OnExit = (ExitBehavior)it.Tag; Save(); } };
        power.Children.Add(exit);
        cards.Add(Card(power, "Énergie, veille et session"));

        // Périphérique
        var dev = new StackPanel();
        dev.Children.Add(Ui.Switch("Forcer le mode simulation (ne jamais piloter le clavier)", st.ForceSimulation, on => { st.ForceSimulation = on; Save(); }));
        dev.Children.Add(Ui.Switch("Signaler les autres logiciels RGB en cours d'exécution", st.WarnRgbConflicts, on => { st.WarnRgbConflicts = on; Save(); }));
        dev.Children.Add(Ui.Caption("G-HubClick communique directement avec le clavier par le pilote HID de Windows. G HUB et OpenRGB ne sont pas nécessaires ; s'ils sont ouverts, ils peuvent écraser les couleurs.", "Dim"));
        cards.Add(Card(dev, "Périphérique"));

        // Données
        var data = new StackPanel();
        data.Children.Add(Ui.Caption("Dossier des données (profils, animations, journaux) :", "Dim"));
        data.Children.Add(new TextBox { Text = S.Paths.Root, IsReadOnly = true });
        data.Children.Add(Row(
            Ui.MakeButton("Ouvrir le dossier", (_, _) => Process.Start(new ProcessStartInfo("explorer.exe", $"\"{S.Paths.Root}\"") { UseShellExecute = true })),
            Ui.MakeButton("Paramètres par défaut", (_, _) =>
            {
                if (!Ui.Confirm(Window.GetWindow(this), "Paramètres par défaut", "Rétablir tous les paramètres par défaut ? Les profils et animations ne sont pas modifiés.")) return;
                S.ResetSettings();
                ThemeManager.Apply(S.Settings.Theme);
                Build();
            })));
        cards.Add(Card(data, "Données locales"));
        _root.Children.Add(TwoColumns(cards.ToArray()));

        _root.Children.Add(Card(BuildCalibration(), "Calibrage des couleurs du clavier"));

        // Raccourcis
        var hk = new StackPanel();
        hk.Children.Add(Ui.Caption("Cliquez dans un champ puis appuyez sur la combinaison souhaitée (au moins un modificateur : Ctrl, Alt, Maj ou Win). Les raccourcis fonctionnent même lorsque la fenêtre est masquée.", "Dim"));
        // Nouveau conteneur à chaque reconstruction : un élément WPF ne peut avoir qu'un seul parent.
        _hotkeys = new StackPanel();
        hk.Children.Add(_hotkeys);
        _root.Children.Add(Card(hk, "Raccourcis clavier globaux"));
        BuildHotkeys();
    }

    private void BuildHotkeys()
    {
        _hotkeys.Children.Clear();
        foreach (var binding in S.Settings.Hotkeys.OrderBy(h => h.Action))
        {
            var b = binding;
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var enabled = new CheckBox { IsChecked = b.Enabled, VerticalAlignment = VerticalAlignment.Center };
            enabled.Checked += (_, _) => { b.Enabled = true; Save(); };
            enabled.Unchecked += (_, _) => { b.Enabled = false; Save(); };
            row.Children.Add(enabled);
            var box = new TextBox { Text = b.Gesture, Width = 200, IsReadOnly = true, Cursor = System.Windows.Input.Cursors.Hand };
            DockPanel.SetDock(box, Dock.Right);
            box.PreviewKeyDown += (_, e) =>
            {
                e.Handled = true;
                var g = Ui.GestureFromKeyEvent(e);
                if (g is null || !Ui.TryGetHotkey(g, out uint _mods, out uint _vk)) return;
                b.Gesture = g;
                box.Text = g;
                Save();
            };
            row.Children.Add(box);
            row.Children.Add(new TextBlock { Text = HotkeyBinding.ActionLabel(b.Action), VerticalAlignment = VerticalAlignment.Center });
            _hotkeys.Children.Add(row);
        }
    }
}
