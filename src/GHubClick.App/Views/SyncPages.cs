using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using GHubClick.App.Controls;
using GHubClick.App.Services;
using GHubClick.Core.Composition;
using GHubClick.Core.Effects;
using GHubClick.Core.Engine;
using GHubClick.Platform;

namespace GHubClick.App.Views;

/// <summary>Base commune aux pages de synchronisation (musique, écran) : aperçu, intensité, application.</summary>
public abstract class SyncPageBase : PageBase
{
    protected readonly KeyboardView Keyboard = new() { MaxHeight = 260 };
    protected readonly SetupFrameSource Preview = new(new LightingSetup());
    protected readonly Slider Intensity = new() { Minimum = 0, Maximum = 100, Value = 100, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
    protected CheckBox OnDevice = null!;
    protected string EffectId = "";
    protected Dictionary<string, string> Values = new();

    protected StackPanel ActionPanel()
    {
        var p = new StackPanel();
        p.Children.Add(Ui.Caption("Intensité globale de l'effet"));
        p.Children.Add(Intensity);
        Intensity.ValueChanged += (_, _) => UpdatePreview();
        OnDevice = Ui.Switch("Aperçu en direct sur le clavier physique", true, _ => UpdatePreview());
        OnDevice.Margin = new Thickness(0, 10, 0, 10);
        p.Children.Add(OnDevice);
        p.Children.Add(Row(
            Ui.MakeButton("Appliquer au profil actif", (_, _) => Apply(false), "AccentButton"),
            Ui.MakeButton("Ajouter comme calque", (_, _) => Apply(true))));
        return p;
    }

    protected Layer CurrentLayer()
    {
        var d = EffectLibrary.Find(EffectId)!;
        return new Layer
        {
            Name = d.Name,
            EffectId = EffectId,
            Parameters = new Dictionary<string, string>(Values),
            Opacity = Intensity.Value / 100,
        };
    }

    protected void UpdatePreview()
    {
        if (EffectLibrary.Find(EffectId) is null) return;
        var setup = new LightingSetup { Layers = { CurrentLayer() }, Brightness = S.ActiveProfile?.Lighting.Brightness ?? 1 };
        Preview.Update(setup);
        if (IsVisible) S.SetPreview(Preview, OnDevice?.IsChecked == true);
    }

    private void Apply(bool add)
    {
        var layer = CurrentLayer();
        LightingSetup setup;
        if (add)
        {
            setup = S.ActiveProfile?.Lighting.Clone() ?? new LightingSetup();
            layer.Blend = setup.Layers.Count == 0 ? BlendMode.Normal : BlendMode.Ecran;
            setup.Layers.Add(layer);
        }
        else
        {
            setup = new LightingSetup
            {
                Layers = { layer },
                Brightness = S.ActiveProfile?.Lighting.Brightness ?? 1,
                ZoneEnabled = (bool[])(S.ActiveProfile?.Lighting.ZoneEnabled ?? new[] { true, true, true, true, true }).Clone(),
            };
        }
        S.ApplyLightingToActive(setup);
        S.Log.Info("Synchronisation", $"« {layer.Name} » {(add ? "ajouté au" : "appliqué au")} profil « {S.ActiveProfile?.Name} ».");
    }

    public override void OnShown() => UpdatePreview();
    public override void OnHidden() => S.SetPreview(null, false);

    public override void OnFrame()
    {
        if (S.LatestPreview is { } p) Keyboard.SetColors(p);
    }
}

/// <summary>Synchronisation musicale (WASAPI loopback).</summary>
public sealed class MusicPage : SyncPageBase
{
    private readonly SpectrumView _spectrum = new();
    private readonly ParameterEditor _editor = new();
    private readonly TextBlock _device = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _modeDescription = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };

    public MusicPage()
    {
        var root = new StackPanel { Margin = new Thickness(28, 24, 14, 24) };
        root.Children.Add(Header("Synchronisation musicale",
            "Le son réellement diffusé par Windows est analysé en temps réel (WASAPI loopback). Seuls des niveaux de fréquence sont calculés : aucun son n'est enregistré ni transmis."));

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 300 });

        var left = new StackPanel();
        var modes = new WrapPanel();
        var musicEffects = EffectLibrary.All.Where(e => e.Category == EffectCategories.Music).ToList();
        foreach (var d in musicEffects)
        {
            var rb = new RadioButton { Content = d.Name, GroupName = "music", Tag = d.Id };
            rb.SetResourceReference(StyleProperty, "ChipRadio");
            var desc = d;
            rb.Checked += (_, _) => SelectMode(desc);
            modes.Children.Add(rb);
        }
        var modeCard = new StackPanel();
        modeCard.Children.Add(modes);
        _modeDescription.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        modeCard.Children.Add(_modeDescription);
        left.Children.Add(Card(modeCard, "Mode"));
        var live = new StackPanel();
        live.Children.Add(_spectrum);
        _device.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        _device.Margin = new Thickness(0, 8, 0, 0);
        live.Children.Add(_device);
        left.Children.Add(Card(live, "Analyse en direct"));
        left.Children.Add(Card(Keyboard));
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        var right = new StackPanel();
        var settings = new StackPanel();
        settings.Children.Add(Ui.Caption("Sensibilité, filtrage des fréquences (min./max.), lissage et couleurs selon le mode.", "Dim"));
        settings.Children.Add(_editor);
        right.Children.Add(Card(settings, "Réglages"));
        right.Children.Add(Card(ActionPanel(), "Application"));
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        root.Children.Add(grid);
        Content = Scroll(root);

        _editor.ValueChanged += (_, _) => { Values = new Dictionary<string, string>(_editor.Values); UpdatePreview(); };
        if (modes.Children.Count > 0) ((RadioButton)modes.Children[0]).IsChecked = true;
    }

    private void SelectMode(EffectDescriptor d)
    {
        EffectId = d.Id;
        _modeDescription.Text = d.Description;
        _editor.Load(d, d.DefaultValues());
        Values = new Dictionary<string, string>(_editor.Values);
        UpdatePreview();
    }

    public override void OnFrame()
    {
        base.OnFrame();
        var capture = S.Inputs.Audio;
        _spectrum.Update(capture.IsRunning ? S.Inputs.AudioAnalyzer.Snapshot : Core.Audio.AudioSnapshot.Silent);
        _device.Text = capture.LastError != null
            ? "Capture audio indisponible : " + capture.LastError
            : capture.IsRunning ? "Sortie audio par défaut de Windows — " + (capture.DeviceDescription ?? "initialisation…") : "Capture audio arrêtée.";
    }
}

/// <summary>Synchronisation des couleurs avec l'écran.</summary>
public sealed class ScreenPage : SyncPageBase
{
    private readonly ParameterEditor _editor = new();
    private readonly ComboBox _monitor = new() { MinWidth = 200, MaxWidth = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 8, 8) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly EffectDescriptor _descriptor = EffectLibrary.Find("screensync")!;
    private readonly EffectDescriptor _visibleSettings;

    public ScreenPage()
    {
        EffectId = _descriptor.Id;
        Values = _descriptor.DefaultValues();
        _visibleSettings = new EffectDescriptor
        {
            Id = _descriptor.Id,
            Name = _descriptor.Name,
            Category = _descriptor.Category,
            Description = _descriptor.Description,
            Inputs = _descriptor.Inputs,
            Factory = _descriptor.Factory,
            Parameters = _descriptor.Parameters.Where(p => p.Key != "mode" && p.Key != "moniteur").ToList(),
        };

        var root = new StackPanel { Margin = new Thickness(28, 24, 14, 24) };
        root.Children.Add(Header("Synchronisation avec l'écran",
            "Le clavier reprend les couleurs affichées. L'écran est réduit à une vignette de 64×36 pixels analysée en mémoire, jamais enregistrée ni transmise."));

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 300 });

        var left = new StackPanel();
        var modes = new WrapPanel();
        var descriptions = new Dictionary<string, string>
        {
            ["dominante"] = "Tout le clavier prend la couleur dominante de l'écran.",
            ["regions"] = "L'écran est découpé en cinq bandes verticales, une par zone (gauche → droite).",
            ["cinema"] = "Cinq régions, bandes noires ignorées, transitions lentes et douces.",
            ["gaming"] = "Cinq régions, réaction rapide et couleurs plus saturées.",
        };
        var modeText = Ui.Caption("", "Dim");
        foreach (var choice in _descriptor.Parameters.First(p => p.Key == "mode").Choices)
        {
            var rb = new RadioButton { Content = choice.Label, GroupName = "screen", IsChecked = choice.Value == Values["mode"] };
            rb.SetResourceReference(StyleProperty, "ChipRadio");
            string value = choice.Value;
            rb.Checked += (_, _) =>
            {
                Values["mode"] = value;
                modeText.Text = descriptions[value];
                UpdatePreview();
            };
            modes.Children.Add(rb);
        }
        modeText.Text = descriptions[Values["mode"]];
        var modePanel = new StackPanel();
        modePanel.Children.Add(modes);
        modePanel.Children.Add(modeText);
        left.Children.Add(Card(modePanel, "Mode"));
        var kb = new StackPanel();
        kb.Children.Add(Keyboard);
        _status.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        kb.Children.Add(_status);
        left.Children.Add(Card(kb, "Aperçu"));
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        var right = new StackPanel();
        var settings = new StackPanel();
        settings.Children.Add(Ui.Caption("Moniteur analysé"));
        settings.Children.Add(Row(_monitor, Ui.MakeButton("Actualiser", (_, _) => FillMonitors())));
        settings.Children.Add(_editor);
        right.Children.Add(Card(settings, "Réglages"));
        right.Children.Add(Card(ActionPanel(), "Application"));
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        root.Children.Add(grid);
        Content = Scroll(root);

        _editor.Load(_visibleSettings, Values);
        _editor.ValueChanged += (k, v) => { Values[k] = v; UpdatePreview(); };
        _monitor.SelectionChanged += (_, _) =>
        {
            if (_monitor.SelectedItem is ComboBoxItem it) { Values["moniteur"] = ((int)it.Tag).ToString(); UpdatePreview(); }
        };
    }

    private void FillMonitors()
    {
        _monitor.Items.Clear();
        if (!OperatingSystem.IsWindows()) return;
        foreach (var m in ScreenCapture.ListMonitors())
        {
            var item = new ComboBoxItem { Content = m.ToString(), Tag = m.Number };
            _monitor.Items.Add(item);
            if (Values.TryGetValue("moniteur", out var n) && n == m.Number.ToString()) _monitor.SelectedItem = item;
        }
        if (_monitor.SelectedIndex < 0 && _monitor.Items.Count > 0) _monitor.SelectedIndex = 0;
    }

    public override void OnShown()
    {
        FillMonitors();
        base.OnShown();
    }

    public override void OnFrame()
    {
        base.OnFrame();
        var cap = S.Inputs.ScreenCapture;
        _status.Text = cap.LastError ?? (cap.IsRunning ? $"Analyse en cours : moniteur {cap.MonitorNumber}, {cap.Frequency:0} analyses par seconde." : "Analyse arrêtée.");
    }
}
