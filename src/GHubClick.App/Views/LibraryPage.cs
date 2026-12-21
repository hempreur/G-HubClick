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

namespace GHubClick.App.Views;

/// <summary>Bibliothèque d'effets : parcourir, prévisualiser, régler et appliquer.</summary>
public sealed class LibraryPage : PageBase
{
    private readonly TextBox _search = new() { MinWidth = 220 };
    private readonly WrapPanel _categories = new() { Margin = new Thickness(0, 10, 0, 6) };
    private readonly ListBox _list = new();
    private readonly KeyboardView _keyboard = new() { MaxHeight = 280 };
    private readonly TextBlock _name = new() { FontSize = 20, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _description = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 6) };
    private readonly TextBlock _inputs = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
    private readonly ParameterEditor _editor = new();
    private readonly CheckBox _onDevice;
    private readonly SetupFrameSource _preview = new(new LightingSetup());
    private string _category = "Tous";
    private EffectDescriptor? _current;
    private Dictionary<string, string> _values = new();
    private readonly Dictionary<string, EffectThumbnail> _thumbnails = new();
    private readonly List<EffectThumbnail> _visibleThumbnails = new();
    private readonly SyntheticInputs _synthetic = new();
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private int _frame;

    public LibraryPage()
    {
        var root = new Grid { Margin = new Thickness(28, 24, 14, 24) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(Header("Bibliothèque d'effets",
            $"{EffectLibrary.All.Count} effets originaux, tous adaptés aux cinq zones physiques du G213. Sélectionnez un effet pour le prévisualiser et le régler."));

        var body = new Grid();
        Grid.SetRow(body, 1);
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Liste
        var listPanel = new DockPanel();
        var top = new StackPanel();
        top.Children.Add(Ui.Caption("Rechercher"));
        top.Children.Add(_search);
        top.Children.Add(_categories);
        DockPanel.SetDock(top, Dock.Top);
        listPanel.Children.Add(top);
        listPanel.Children.Add(_list);
        var listCard = Card(listPanel);
        Grid.SetColumn(listCard, 0);
        body.Children.Add(listCard);

        // Détail
        var detail = new StackPanel();
        detail.Children.Add(_keyboard);
        detail.Children.Add(_name);
        _description.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        detail.Children.Add(_description);
        _inputs.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        detail.Children.Add(_inputs);
        _onDevice = Ui.Switch("Aperçu en direct sur le clavier physique", false, _ => UpdatePreview());
        detail.Children.Add(_onDevice);
        detail.Children.Add(Row(
            Ui.MakeButton("Appliquer au profil actif", (_, _) => ApplyReplace(), "AccentButton", "Remplace l'éclairage du profil actif par cet effet"),
            Ui.MakeButton("Ajouter comme calque", (_, _) => ApplyAdd(), tooltip: "Superpose cet effet à l'éclairage actuel"),
            Ui.MakeButton("Réglages par défaut", (_, _) => { if (_current != null) Select(_current, _current.DefaultValues()); })));
        var paramTitle = new TextBlock { Text = "Paramètres", Margin = new Thickness(0, 10, 0, 0) };
        paramTitle.SetResourceReference(StyleProperty, "SectionTitle");
        detail.Children.Add(paramTitle);
        detail.Children.Add(_editor);
        var detailCard = Card(Scroll(detail), null, new Thickness(0, 0, 14, 0));
        Grid.SetColumn(detailCard, 1);
        body.Children.Add(detailCard);
        root.Children.Add(body);
        Content = root;

        var cats = new[] { "Tous" }.Concat(EffectLibrary.Categories).ToList();
        foreach (var c in cats)
        {
            var rb = new RadioButton { Content = c, GroupName = "categories", IsChecked = c == "Tous" };
            rb.SetResourceReference(StyleProperty, "ChipRadio");
            string cat = c;
            rb.Checked += (_, _) => { _category = cat; Fill(); };
            _categories.Children.Add(rb);
        }
        _search.TextChanged += (_, _) => Fill();
        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedItem is ListBoxItem item && EffectLibrary.Find((string)item.Tag) is { } d) Select(d, d.DefaultValues());
        };
        _editor.ValueChanged += (_, _) =>
        {
            _values = new Dictionary<string, string>(_editor.Values);
            UpdatePreview();
        };
        Fill();
    }

    private void Fill()
    {
        string q = _search.Text.Trim();
        _list.Items.Clear();
        _visibleThumbnails.Clear();
        foreach (var d in EffectLibrary.All)
        {
            if (_category != "Tous" && d.Category != _category) continue;
            if (q.Length > 0 && !d.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) && !d.Description.Contains(q, StringComparison.CurrentCultureIgnoreCase)) continue;
            if (!_thumbnails.TryGetValue(d.Id, out var thumb))
            {
                thumb = new EffectThumbnail(d);
                _thumbnails[d.Id] = thumb;
            }
            if (thumb.Parent is Panel oldParent) oldParent.Children.Remove(thumb);
            _visibleThumbnails.Add(thumb);
            var row = new DockPanel();
            DockPanel.SetDock(thumb, Dock.Right);
            thumb.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(thumb);
            var p = new StackPanel();
            p.Children.Add(new TextBlock { Text = d.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            p.Children.Add(Ui.Caption(d.Category, "Dim"));
            row.Children.Add(p);
            _list.Items.Add(new ListBoxItem { Content = row, Tag = d.Id });
        }
        if (_list.Items.Count > 0 && _list.SelectedIndex < 0) _list.SelectedIndex = 0;
    }

    private void Select(EffectDescriptor d, Dictionary<string, string> values)
    {
        _current = d;
        _values = values;
        _name.Text = d.Name;
        _description.Text = d.Description;
        var notes = new List<string>();
        if (d.Inputs.HasFlag(EffectInputs.Audio)) notes.Add("Analyse le son diffusé par Windows (WASAPI loopback, aucun enregistrement).");
        if (d.Inputs.HasFlag(EffectInputs.Screen)) notes.Add("Analyse l'écran localement (aucune capture conservée).");
        if (d.Inputs.HasFlag(EffectInputs.Keyboard)) notes.Add("Réagit à la frappe : seule la zone de chaque appui est utilisée, jamais la touche.");
        if (d.Inputs.HasFlag(EffectInputs.Sensors)) notes.Add("Utilise la température du processeur si Windows l'expose, sinon la charge processeur.");
        _inputs.Text = string.Join("\n", notes);
        _editor.Load(d, values);
        _values = new Dictionary<string, string>(_editor.Values);
        UpdatePreview();
    }

    private LightingSetup CurrentSetup()
    {
        if (_current is null) return new LightingSetup();
        return LightingSetup.Single(_current.Id, new Dictionary<string, string>(_values));
    }

    private void UpdatePreview()
    {
        if (_current is null) return;
        var setup = CurrentSetup();
        setup.Brightness = S.ActiveProfile?.Lighting.Brightness ?? 1;
        _preview.Update(setup);
        if (IsVisible) S.SetPreview(_preview, _onDevice.IsChecked == true);
    }

    private void ApplyReplace()
    {
        if (_current is null) return;
        var setup = CurrentSetup();
        setup.Brightness = S.ActiveProfile?.Lighting.Brightness ?? 1;
        setup.ZoneEnabled = (bool[])(S.ActiveProfile?.Lighting.ZoneEnabled ?? new[] { true, true, true, true, true }).Clone();
        S.ApplyLightingToActive(setup);
        S.Log.Info("Bibliothèque", $"« {_current.Name} » appliqué au profil « {S.ActiveProfile?.Name} ».");
    }

    private void ApplyAdd()
    {
        if (_current is null) return;
        var setup = S.ActiveProfile?.Lighting.Clone() ?? new LightingSetup();
        setup.Layers.Add(new Layer
        {
            Name = _current.Name,
            EffectId = _current.Id,
            Parameters = new Dictionary<string, string>(_values),
            Blend = setup.Layers.Count == 0 ? BlendMode.Normal : BlendMode.Ecran,
        });
        S.ApplyLightingToActive(setup);
        S.Log.Info("Bibliothèque", $"« {_current.Name} » ajouté comme calque au profil « {S.ActiveProfile?.Name} ».");
    }

    public override void OnShown() => UpdatePreview();

    public override void OnHidden() => S.SetPreview(null, false);

    public override void OnFrame()
    {
        if (S.LatestPreview is { } p) _keyboard.SetColors(p);
        // Mini-aperçus à 15 images/s pour limiter la consommation.
        if (++_frame % 2 != 0) return;
        double now = _clock.Elapsed.TotalSeconds;
        _synthetic.Update(now);
        foreach (var t in _visibleThumbnails) t.Step(now, _synthetic);
    }
}
