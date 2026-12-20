using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using RgbFusion.App.Controls;
using RgbFusion.App.Services;
using RgbFusion.Core.Color;
using RgbFusion.Core.Composition;
using RgbFusion.Core.Effects;
using RgbFusion.Core.Engine;
using RgbFusion.Core.Layout;

namespace RgbFusion.App.Views;

/// <summary>Personnalisation RGB avancée : couleurs par zone, dégradés, luminosité, calques combinés, aperçu avant application.</summary>
public sealed class CustomizePage : PageBase
{
    private LightingSetup _draft = new();
    private readonly SetupFrameSource _preview = new(new LightingSetup());
    private readonly bool[] _selected = { true, false, false, false, false };
    private readonly KeyboardView _keyboard = new() { SelectionEnabled = true, MaxHeight = 330 };
    private readonly ColorPicker _picker = new();
    private readonly GradientEditor _gradient = new("0:#00E5FF;0.5:#2962FF;1:#D500F9");
    private readonly Slider _brightness = new() { Minimum = 0, Maximum = 100 };
    private readonly TextBlock _brightnessValue = new();
    private readonly CheckBox[] _zoneEnabled = new CheckBox[5];
    private readonly ListBox _layers = new() { MinHeight = 120, MaxHeight = 220 };
    private readonly ComboBox _addEffect = new() { MinWidth = 220 };
    private readonly StackPanel _layerEditor = new();
    private readonly CheckBox _onDevice;
    private readonly TextBlock _status = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 8) };
    private readonly TextBlock _selectionText = new() { TextWrapping = TextWrapping.Wrap };
    private bool _dirty;
    private bool _loading;

    public CustomizePage()
    {
        var root = new StackPanel { Margin = new Thickness(28, 24, 14, 24) };
        root.Children.Add(Header("Personnalisation RGB",
            "Cliquez sur le clavier pour sélectionner une ou plusieurs zones (Ctrl+clic pour en ajouter). Les modifications sont visibles en aperçu sur le clavier virtuel et ne sont envoyées au clavier qu'après « Appliquer »."));

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 300 });

        // ---- Colonne gauche
        var left = new StackPanel();
        var kb = new StackPanel();
        kb.Children.Add(_keyboard);
        _selectionText.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        _selectionText.Margin = new Thickness(0, 10, 0, 6);
        kb.Children.Add(_selectionText);
        var zoneButtons = new WrapPanel();
        zoneButtons.Children.Add(Ui.MakeButton("Tout sélectionner", (_, _) => { for (int i = 0; i < 5; i++) _selected[i] = true; RefreshSelection(); }));
        zoneButtons.Children.Add(Ui.MakeButton("Aucune", (_, _) => { for (int i = 0; i < 5; i++) _selected[i] = false; RefreshSelection(); }));
        kb.Children.Add(zoneButtons);
        left.Children.Add(Card(kb));

        var zonesPanel = new WrapPanel();
        for (int i = 0; i < 5; i++)
        {
            int index = i;
            _zoneEnabled[i] = new CheckBox { Content = G213Layout.ZoneNames[i], IsChecked = true, Margin = new Thickness(0, 3, 16, 3) };
            _zoneEnabled[i].Checked += (_, _) => SetZoneEnabled(index, true);
            _zoneEnabled[i].Unchecked += (_, _) => SetZoneEnabled(index, false);
            zonesPanel.Children.Add(_zoneEnabled[i]);
        }
        var bright = new StackPanel();
        bright.Children.Add(zonesPanel);
        bright.Children.Add(Ui.Caption("Luminosité globale"));
        _brightnessValue.Margin = new Thickness(10, 2, 0, 0);
        _brightness.Width = 280;
        bright.Children.Add(Row(_brightness, _brightnessValue));
        left.Children.Add(Card(bright, "Zones actives et luminosité"));

        // Calques
        var layersPanel = new StackPanel();
        layersPanel.Children.Add(Ui.Caption("Les calques sont combinés de haut en bas selon leur mode de fusion. Les effets compatibles se superposent (ex. vague + frappes réactives).", "Dim"));
        layersPanel.Children.Add(_layers);
        foreach (var d in EffectLibrary.All) _addEffect.Items.Add(new ComboBoxItem { Content = $"{d.Name}  ·  {d.Category}", Tag = d.Id });
        _addEffect.SelectedIndex = 0;
        var addRow = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        _addEffect.Margin = new Thickness(0, 0, 8, 8);
        addRow.Children.Add(_addEffect);
        addRow.Children.Add(Ui.MakeButton("Ajouter le calque", (_, _) => AddLayer()));
        layersPanel.Children.Add(addRow);
        layersPanel.Children.Add(Row(
            Ui.MakeButton("Monter", (_, _) => MoveLayer(-1)),
            Ui.MakeButton("Descendre", (_, _) => MoveLayer(1)),
            Ui.MakeButton("Dupliquer", (_, _) => DuplicateLayer()),
            Ui.MakeButton("Supprimer", (_, _) => RemoveLayer(), "DangerButton")));
        left.Children.Add(Card(layersPanel, "Calques d'effets"));
        left.Children.Add(Card(_layerEditor, "Réglages du calque sélectionné"));
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        // ---- Colonne droite
        var right = new StackPanel();
        right.Children.Add(Card(_picker, "Couleur des zones sélectionnées"));
        var grad = new StackPanel();
        grad.Children.Add(Ui.Caption("Répartit le dégradé sur les zones actives, de gauche à droite.", "Dim"));
        grad.Children.Add(_gradient);
        grad.Children.Add(Row(Ui.MakeButton("Appliquer le dégradé aux zones", (_, _) => ApplyGradientToZones())));
        right.Children.Add(Card(grad, "Dégradé personnalisé"));
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        root.Children.Add(grid);

        // ---- Barre d'actions
        _onDevice = Ui.Switch("Aperçu en direct sur le clavier physique", false, _ => UpdatePreview());
        _onDevice.Margin = new Thickness(0, 0, 20, 8);
        _status.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
        var actions = new WrapPanel();
        actions.Children.Add(_onDevice);
        actions.Children.Add(_status);
        actions.Children.Add(Ui.MakeButton("Appliquer au clavier", (_, _) => Apply(), "AccentButton"));
        actions.Children.Add(Ui.MakeButton("Annuler les modifications", (_, _) => LoadFromProfile()));
        root.Children.Add(Card(actions));

        Content = Scroll(root);

        _keyboard.ZoneClicked += (zone, ctrl) =>
        {
            if (!ctrl) for (int i = 0; i < 5; i++) _selected[i] = false;
            _selected[zone] = ctrl ? !_selected[zone] : true;
            RefreshSelection();
        };
        _picker.ColorChanged += SetSelectedZonesColor;
        _brightness.ValueChanged += (_, e) =>
        {
            _brightnessValue.Text = $"{e.NewValue:0} %";
            if (_loading) return;
            _draft.Brightness = e.NewValue / 100;
            MarkDirty();
        };
        _layers.SelectionChanged += (_, _) => BuildLayerEditor();
        S.ActiveProfileChanged += () => { if (!_dirty && IsVisible) LoadFromProfile(); };
    }

    public override void OnShown()
    {
        if (!_dirty) LoadFromProfile();
        UpdatePreview();
    }

    public override void OnHidden() => S.SetPreview(null, false);

    public override void OnFrame()
    {
        if (S.LatestPreview is { } p) _keyboard.SetColors(p);
    }

    private void LoadFromProfile()
    {
        _loading = true;
        _draft = S.ActiveProfile?.Lighting.Clone() ?? new LightingSetup();
        _draft.Normalize();
        _brightness.Value = _draft.Brightness * 100;
        _brightnessValue.Text = $"{_brightness.Value:0} %";
        for (int i = 0; i < 5; i++) _zoneEnabled[i].IsChecked = _draft.IsZoneEnabled(i);
        _loading = false;
        _dirty = false;
        RefreshLayers(0);
        RefreshSelection();
        UpdateStatus();
        UpdatePreview();
    }

    private void MarkDirty()
    {
        _dirty = true;
        UpdateStatus();
        UpdatePreview();
    }

    private void UpdateStatus() => _status.Text = _dirty ? "Modifications non appliquées" : "";

    private void UpdatePreview()
    {
        _preview.Update(_draft.Clone());
        _keyboard.SetDisabledZones(_draft.ZoneEnabled);
        if (IsVisible) S.SetPreview(_preview, _onDevice.IsChecked == true);
    }

    private void Apply()
    {
        S.ApplyLightingToActive(_draft);
        _dirty = false;
        UpdateStatus();
        S.Log.Info("Personnalisation", $"Modifications appliquées au profil « {S.ActiveProfile?.Name} ».");
    }

    // ------------------------------------------------------------ zones

    private void RefreshSelection()
    {
        _keyboard.SetSelection(_selected);
        var names = Enumerable.Range(0, 5).Where(i => _selected[i]).Select(i => (i + 1).ToString()).ToList();
        _selectionText.Text = names.Count == 0 ? "Aucune zone sélectionnée." : "Zone(s) sélectionnée(s) : " + string.Join(", ", names);
        var layer = BaseZonesLayer(false);
        int first = Array.IndexOf(_selected, true);
        if (layer != null && first >= 0 && layer.Parameters.TryGetValue("zone" + (first + 1), out var hex) && RgbColor.TryParseHex(hex, out var c))
            _picker.Color = c;
    }

    private void SetZoneEnabled(int index, bool enabled)
    {
        if (_loading) return;
        _draft.ZoneEnabled[index] = enabled;
        MarkDirty();
    }

    /// <summary>Calque « Couleurs par zone » de base, créé au besoin sous les autres calques.</summary>
    private Layer? BaseZonesLayer(bool create)
    {
        var layer = _draft.Layers.FirstOrDefault(l => l.EffectId == "zones");
        if (layer != null || !create) return layer;
        var d = EffectLibrary.Find("zones")!;
        layer = new Layer { Name = d.Name, EffectId = "zones", Parameters = d.DefaultValues() };
        _draft.Layers.Insert(0, layer);
        RefreshLayers(0);
        return layer;
    }

    private void SetSelectedZonesColor(RgbColor c)
    {
        if (!_selected.Any(s => s)) return;
        var layer = BaseZonesLayer(true)!;
        var parameters = new Dictionary<string, string>(layer.Parameters);
        for (int i = 0; i < 5; i++) if (_selected[i]) parameters["zone" + (i + 1)] = c.ToHex();
        layer.Parameters = parameters;
        MarkDirty();
        if (_layers.SelectedIndex == _draft.Layers.IndexOf(layer)) BuildLayerEditor();
    }

    private void ApplyGradientToZones()
    {
        var g = Gradient.Parse(_gradient.Value);
        var layer = BaseZonesLayer(true)!;
        var parameters = new Dictionary<string, string>(layer.Parameters);
        for (int i = 0; i < 5; i++) parameters["zone" + (i + 1)] = g.Evaluate(G213Layout.ZoneCenters[i]).ToHex();
        layer.Parameters = parameters;
        MarkDirty();
        BuildLayerEditor();
    }

    // ------------------------------------------------------------ calques

    private void RefreshLayers(int select)
    {
        _layers.Items.Clear();
        foreach (var l in _draft.Layers.ToList())
        {
            var layer = l;
            var d = EffectLibrary.Find(l.EffectId);
            var panel = new DockPanel();
            var cb = new CheckBox { IsChecked = l.Enabled, ToolTip = "Activer / désactiver le calque", VerticalAlignment = VerticalAlignment.Center };
            cb.Checked += (_, _) => { layer.Enabled = true; MarkDirty(); };
            cb.Unchecked += (_, _) => { layer.Enabled = false; MarkDirty(); };
            panel.Children.Add(cb);
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = l.Name, FontWeight = FontWeights.SemiBold });
            text.Children.Add(Ui.Caption($"{d?.Name ?? l.EffectId} · {Blending.Label(l.Blend)} · {l.Opacity * 100:0} %", "Dim"));
            panel.Children.Add(text);
            _layers.Items.Add(new ListBoxItem { Content = panel });
        }
        if (_layers.Items.Count > 0) _layers.SelectedIndex = Math.Clamp(select, 0, _layers.Items.Count - 1);
        else BuildLayerEditor();
    }

    private Layer? SelectedLayer => _layers.SelectedIndex >= 0 && _layers.SelectedIndex < _draft.Layers.Count ? _draft.Layers[_layers.SelectedIndex] : null;

    private void AddLayer()
    {
        if (_addEffect.SelectedItem is not ComboBoxItem item) return;
        var d = EffectLibrary.Find((string)item.Tag)!;
        var layer = new Layer
        {
            Name = d.Name,
            EffectId = d.Id,
            Parameters = d.DefaultValues(),
            Blend = _draft.Layers.Count == 0 ? BlendMode.Normal : BlendMode.Ecran,
        };
        _draft.Layers.Add(layer);
        MarkDirty();
        RefreshLayers(_draft.Layers.Count - 1);
    }

    private void MoveLayer(int delta)
    {
        int i = _layers.SelectedIndex;
        int j = i + delta;
        if (i < 0 || j < 0 || j >= _draft.Layers.Count) return;
        (_draft.Layers[i], _draft.Layers[j]) = (_draft.Layers[j], _draft.Layers[i]);
        MarkDirty();
        RefreshLayers(j);
    }

    private void DuplicateLayer()
    {
        var l = SelectedLayer;
        if (l is null) return;
        var copy = l.Clone();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name = l.Name + " (copie)";
        _draft.Layers.Insert(_layers.SelectedIndex + 1, copy);
        MarkDirty();
        RefreshLayers(_layers.SelectedIndex + 1);
    }

    private void RemoveLayer()
    {
        int i = _layers.SelectedIndex;
        if (i < 0) return;
        _draft.Layers.RemoveAt(i);
        MarkDirty();
        RefreshLayers(i - 1);
    }

    private void BuildLayerEditor()
    {
        _layerEditor.Children.Clear();
        var layer = SelectedLayer;
        if (layer is null)
        {
            _layerEditor.Children.Add(Ui.Caption("Aucun calque. Ajoutez un effet ou choisissez une couleur pour créer le calque de base.", "Dim"));
            return;
        }
        var d = EffectLibrary.Find(layer.EffectId);
        int index = _layers.SelectedIndex;

        _layerEditor.Children.Add(Ui.Caption("Nom du calque"));
        var name = new TextBox { Text = layer.Name, MaxWidth = 320, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 220 };
        name.LostFocus += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text) || name.Text == layer.Name) return;
            layer.Name = name.Text.Trim();
            MarkDirty();
            RefreshLayers(index);
        };
        _layerEditor.Children.Add(name);

        _layerEditor.Children.Add(Ui.Caption("Mode de fusion"));
        var blend = new ComboBox { MinWidth = 200, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var (mode, label) in Blending.Labels) blend.Items.Add(new ComboBoxItem { Content = label, Tag = mode });
        blend.SelectedIndex = Array.FindIndex(Blending.Labels, l => l.Mode == layer.Blend);
        blend.SelectionChanged += (_, _) =>
        {
            if (blend.SelectedItem is ComboBoxItem it) { layer.Blend = (BlendMode)it.Tag; MarkDirty(); }
        };
        _layerEditor.Children.Add(blend);

        _layerEditor.Children.Add(Ui.Caption("Opacité"));
        var opacity = new Slider { Minimum = 0, Maximum = 100, Value = layer.Opacity * 100, Width = 280, HorizontalAlignment = HorizontalAlignment.Left };
        opacity.ValueChanged += (_, e) => { layer.Opacity = e.NewValue / 100; MarkDirty(); };
        _layerEditor.Children.Add(opacity);

        _layerEditor.Children.Add(Ui.Caption("Zones concernées par ce calque"));
        var zones = new WrapPanel();
        for (int i = 0; i < 5; i++)
        {
            int z = i;
            var cb = new CheckBox { Content = $"Zone {i + 1}", IsChecked = layer.Zones[i] };
            cb.Checked += (_, _) => { layer.Zones[z] = true; MarkDirty(); };
            cb.Unchecked += (_, _) => { layer.Zones[z] = false; MarkDirty(); };
            zones.Children.Add(cb);
        }
        _layerEditor.Children.Add(zones);

        if (d != null)
        {
            var title = new TextBlock { Text = d.Name, Margin = new Thickness(0, 14, 0, 0) };
            title.SetResourceReference(StyleProperty, "SectionTitle");
            _layerEditor.Children.Add(title);
            _layerEditor.Children.Add(Ui.Caption(d.Description, "Dim"));
            var editor = new ParameterEditor();
            editor.Load(d, layer.Parameters);
            editor.ValueChanged += (_, _) =>
            {
                layer.Parameters = new Dictionary<string, string>(editor.Values);
                MarkDirty();
            };
            _layerEditor.Children.Add(editor);
        }
    }
}
