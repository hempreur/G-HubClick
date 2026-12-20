using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using RgbFusion.App.Services;
using RgbFusion.Core.Profiles;
using RgbFusion.Platform;

namespace RgbFusion.App.Views;

public sealed class SettingsPage : PageBase
{
    private readonly StackPanel _hotkeys = new();
    private readonly StackPanel _root = new() { Margin = new Thickness(28, 24, 14, 24) };

    public SettingsPage()
    {
        Content = Scroll(_root);
    }

    public override void OnShown() => Build();

    private void Save() => S.ApplySettings();

    private void Build()
    {
        var st = S.Settings;
        _root.Children.Clear();
        _root.Children.Add(Header("Paramètres", "Tous les réglages sont enregistrés localement et appliqués immédiatement."));

        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };

        // Apparence
        var look = new StackPanel();
        var dark = new RadioButton { Content = "Mode sombre", GroupName = "theme", IsChecked = st.Theme == AppTheme.Sombre };
        var light = new RadioButton { Content = "Mode clair", GroupName = "theme", IsChecked = st.Theme == AppTheme.Clair };
        dark.SetResourceReference(StyleProperty, "ChipRadio");
        light.SetResourceReference(StyleProperty, "ChipRadio");
        dark.Checked += (_, _) => { st.Theme = AppTheme.Sombre; ThemeManager.Apply(st.Theme); Save(); };
        light.Checked += (_, _) => { st.Theme = AppTheme.Clair; ThemeManager.Apply(st.Theme); Save(); };
        look.Children.Add(Row(dark, light));
        grid.Children.Add(Card(look, "Apparence"));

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
        grid.Children.Add(Card(start, "Démarrage et arrière-plan"));

        // Performances
        var perf = new StackPanel();
        perf.Children.Add(Ui.Caption("Images par seconde (moteur et USB)"));
        var fpsValue = Ui.Caption($"{st.TargetFps} images/s");
        var fps = new Slider { Minimum = 10, Maximum = 60, Value = st.TargetFps, TickFrequency = 5, IsSnapToTickEnabled = true, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
        fps.ValueChanged += (_, e) => { st.TargetFps = (int)e.NewValue; fpsValue.Text = $"{st.TargetFps} images/s"; Save(); };
        perf.Children.Add(fps);
        perf.Children.Add(fpsValue);
        perf.Children.Add(Ui.Caption("Le G213 est limité à 30 mises à jour par seconde ; seules les zones modifiées sont envoyées afin d'éviter un trafic USB excessif.", "Dim"));
        grid.Children.Add(Card(perf, "Performances"));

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
        grid.Children.Add(Card(power, "Énergie, veille et session"));

        // Périphérique
        var dev = new StackPanel();
        dev.Children.Add(Ui.Switch("Forcer le mode simulation (ne jamais piloter le clavier)", st.ForceSimulation, on => { st.ForceSimulation = on; Save(); }));
        dev.Children.Add(Ui.Switch("Signaler les autres logiciels RGB en cours d'exécution", st.WarnRgbConflicts, on => { st.WarnRgbConflicts = on; Save(); }));
        dev.Children.Add(Ui.Caption("RGB Fusion Studio communique directement avec le clavier par le pilote HID de Windows. G HUB et OpenRGB ne sont pas nécessaires ; s'ils sont ouverts, ils peuvent écraser les couleurs.", "Dim"));
        grid.Children.Add(Card(dev, "Périphérique"));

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
        grid.Children.Add(Card(data, "Données locales"));
        _root.Children.Add(grid);

        // Raccourcis
        var hk = new StackPanel();
        hk.Children.Add(Ui.Caption("Cliquez dans un champ puis appuyez sur la combinaison souhaitée (au moins un modificateur : Ctrl, Alt, Maj ou Win). Les raccourcis fonctionnent même lorsque la fenêtre est masquée.", "Dim"));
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
