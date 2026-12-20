using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using RgbFusion.App.Controls;
using RgbFusion.App.Services;
using RgbFusion.Core.Animation;
using RgbFusion.Core.Color;
using RgbFusion.Core.Composition;
using RgbFusion.Core.Effects;
using RgbFusion.Core.Engine;
using RgbFusion.Core.Profiles;

namespace RgbFusion.App.Views;

/// <summary>Créateur d'animations sans programmation : timeline à cinq pistes, images clés, courbes, boucles, superpositions.</summary>
public sealed class AnimatorPage : PageBase
{
    private CustomAnimation _anim = CustomAnimation.CreateEmpty();
    private readonly UndoRedoStack _history = new();
    private readonly TimelineFrameSource _player = new();
    private readonly DispatcherTimer _saveTimer;

    private readonly ListBox _list = new() { MinHeight = 160, MaxHeight = 320 };
    private readonly TimelineControl _timeline = new();
    private readonly KeyboardView _keyboard = new() { MaxHeight = 300 };
    private readonly TextBlock _time = new() { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 16, 8), MinWidth = 130 };
    private readonly Button _playButton;
    private readonly Button _undo;
    private readonly Button _redo;
    private readonly CheckBox _onDevice;

    private readonly TextBox _name = new();
    private readonly TextBox _duration = new() { Width = 80, Margin = new Thickness(0, 0, 10, 8) };
    private readonly CheckBox _scaleKeys = new() { Content = "Étirer les images clés", IsChecked = true };
    private readonly ComboBox _loop = new() { MinWidth = 180 };
    private readonly TextBox _loopCount = new() { Width = 70, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ColorButton _newColor = new(new RgbColor(0, 229, 255));
    private readonly StackPanel _inspector = new();
    private readonly ComboBox _overlayEffect = new() { MinWidth = 200 };
    private bool _loading;

    public AnimatorPage()
    {
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); S.SaveAnimation(_anim); };

        var root = new Grid { Margin = new Thickness(28, 24, 14, 24) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(Header("Créateur d'animations",
            "Double-cliquez sur une piste pour ajouter une image clé, glissez pour déplacer (Alt : sans aimantation), Ctrl+clic pour sélectionner plusieurs images. " +
            "Raccourcis : Ctrl+Z / Ctrl+Y, Suppr, Ctrl+D (dupliquer), Espace (lecture). Enregistrement automatique."));

        var body = new StackPanel();
        var scroll = Scroll(body);
        Grid.SetRow(scroll, 1);

        // ---- Transport et timeline (pleine largeur)
        var top = new StackPanel();
        _playButton = Ui.MakeButton("▶ Lecture", (_, _) => TogglePlay(), "AccentButton");
        _undo = Ui.MakeButton("↶ Annuler", (_, _) => Undo());
        _redo = Ui.MakeButton("↷ Rétablir", (_, _) => Redo());
        _onDevice = Ui.Switch("Aperçu sur le clavier physique", false, _ => UpdatePreviewTarget());
        _onDevice.Margin = new Thickness(8, 0, 0, 8);
        top.Children.Add(Row(
            _playButton,
            Ui.MakeButton("■ Arrêt", (_, _) => { _player.Stop(); RefreshTransport(); }),
            _time, _undo, _redo, _onDevice));
        var timelineHost = new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = _timeline, Margin = new Thickness(0, 0, 0, 10), BorderThickness = new Thickness(1) };
        timelineHost.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        top.Children.Add(timelineHost);
        top.Children.Add(Row(
            Ui.MakeButton("Dupliquer la sélection", (_, _) => DuplicateSelection()),
            Ui.MakeButton("Supprimer la sélection", (_, _) => DeleteSelection()),
            Ui.MakeButton("Utiliser dans le profil actif", (_, _) => UseInProfile(), "AccentButton")));
        body.Children.Add(Card(top, "Timeline"));

        var bottom = new Grid();
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });

        // ---- Liste des animations
        var left = new StackPanel();
        left.Children.Add(_list);
        left.Children.Add(Row(
            Ui.MakeButton("Nouvelle", (_, _) => NewAnimation()),
            Ui.MakeButton("Dupliquer", (_, _) => DuplicateAnimation())));
        left.Children.Add(Row(
            Ui.MakeButton("Importer JSON", (_, _) => Import()),
            Ui.MakeButton("Exporter JSON", (_, _) => Export())));
        left.Children.Add(Row(Ui.MakeButton("Supprimer", (_, _) => DeleteAnimation(), "DangerButton")));
        var leftCard = Card(left, "Mes animations");
        Grid.SetColumn(leftCard, 0);
        bottom.Children.Add(leftCard);

        // ---- Aperçu
        var kbCard = Card(_keyboard, "Aperçu");
        Grid.SetColumn(kbCard, 1);
        bottom.Children.Add(kbCard);

        // ---- Propriétés
        var right = new StackPanel();
        right.Children.Add(Ui.Caption("Nom"));
        right.Children.Add(_name);
        right.Children.Add(Ui.Caption("Durée (secondes)"));
        right.Children.Add(Row(_duration, _scaleKeys));
        right.Children.Add(Ui.Caption("Boucle"));
        _loop.Items.Add(new ComboBoxItem { Content = "Infinie", Tag = LoopMode.Infinie });
        _loop.Items.Add(new ComboBoxItem { Content = "Nombre limité de répétitions", Tag = LoopMode.Limitee });
        _loop.Items.Add(new ComboBoxItem { Content = "Aller-retour infini", Tag = LoopMode.AllerRetour });
        right.Children.Add(_loop);
        right.Children.Add(Ui.Caption("Nombre de répétitions"));
        right.Children.Add(_loopCount);
        right.Children.Add(Ui.Caption("Couleur des nouvelles images clés"));
        right.Children.Add(_newColor);
        var inspTitle = new TextBlock { Text = "Sélection", Margin = new Thickness(0, 18, 0, 0) };
        inspTitle.SetResourceReference(StyleProperty, "SectionTitle");
        right.Children.Add(inspTitle);
        right.Children.Add(_inspector);

        var ovTitle = new TextBlock { Text = "Superposer un effet", Margin = new Thickness(0, 18, 0, 0) };
        ovTitle.SetResourceReference(StyleProperty, "SectionTitle");
        right.Children.Add(ovTitle);
        foreach (var d in EffectLibrary.Standalone.Concat(EffectLibrary.All.Where(e => e.Inputs != EffectInputs.None)))
            _overlayEffect.Items.Add(new ComboBoxItem { Content = d.Name, Tag = d.Id });
        _overlayEffect.SelectedIndex = 0;
        right.Children.Add(_overlayEffect);
        right.Children.Add(Row(Ui.MakeButton("Ajouter la superposition", (_, _) => AddOverlay())));
        var rightCard = Card(right, "Propriétés");
        Grid.SetColumn(rightCard, 2);
        bottom.Children.Add(rightCard);
        body.Children.Add(bottom);
        root.Children.Add(scroll);
        Content = root;

        // ---- Événements
        _list.SelectionChanged += (_, _) =>
        {
            if (_loading || _list.SelectedItem is not ListBoxItem item) return;
            var a = S.Animations.Find((string)item.Tag);
            if (a != null) LoadAnimation(a.Clone());
        };
        _timeline.BeforeChange += Snapshot;
        _timeline.Changed += Touch;
        _timeline.SelectionChanged += BuildInspector;
        _timeline.SeekRequested += t => { _player.Seek(t, S.Engine.Now); RefreshTransport(); };
        _newColor.ColorChanged += c => _timeline.NewKeyColor = c;
        _name.LostFocus += (_, _) =>
        {
            if (_loading || string.IsNullOrWhiteSpace(_name.Text) || _name.Text == _anim.Name) return;
            Snapshot();
            _anim.Name = _name.Text.Trim();
            Touch();
            FillList();
        };
        _duration.LostFocus += (_, _) => ApplyDuration();
        _duration.KeyDown += (_, e) => { if (e.Key == Key.Enter) ApplyDuration(); };
        _loop.SelectionChanged += (_, _) =>
        {
            if (_loading || _loop.SelectedItem is not ComboBoxItem it) return;
            Snapshot();
            _anim.Loop = (LoopMode)it.Tag;
            Touch();
        };
        _loopCount.LostFocus += (_, _) =>
        {
            if (_loading) return;
            if (int.TryParse(_loopCount.Text, out int n) && n >= 1 && n != _anim.LoopCount)
            {
                Snapshot();
                _anim.LoopCount = Math.Min(n, 10000);
                Touch();
            }
            _loopCount.Text = _anim.LoopCount.ToString();
        };
        PreviewKeyDown += OnKey;
        S.AnimationsChanged += () => { if (!_loading) FillList(); };
    }

    public override void OnShown()
    {
        FillList();
        if (_list.SelectedIndex < 0 && _list.Items.Count > 0) _list.SelectedIndex = 0;
        else if (_list.Items.Count == 0) NewAnimation();
        UpdatePreviewTarget();
    }

    public override void OnHidden()
    {
        _player.Pause(S.Engine.Now);
        if (_saveTimer.IsEnabled) { _saveTimer.Stop(); S.SaveAnimation(_anim); }
        S.SetPreview(null, false);
    }

    public override void OnFrame()
    {
        if (S.LatestPreview is { } p) _keyboard.SetColors(p);
        _timeline.SetPlayhead(_player.LocalPosition(S.Engine.Now));
        RefreshTransport();
    }

    // ------------------------------------------------------------ chargement

    private void FillList()
    {
        _loading = true;
        _list.Items.Clear();
        foreach (var a in S.Animations.All)
        {
            var item = new ListBoxItem { Content = a.Name, Tag = a.Id };
            _list.Items.Add(item);
            if (a.Id == _anim.Id) _list.SelectedItem = item;
        }
        _loading = false;
    }

    private void LoadAnimation(CustomAnimation a)
    {
        if (_saveTimer.IsEnabled) { _saveTimer.Stop(); S.SaveAnimation(_anim); }
        _anim = a;
        _anim.EnsureTracks();
        _history.Clear();
        _player.Stop();
        RefreshAll();
    }

    private void RefreshAll()
    {
        _loading = true;
        _name.Text = _anim.Name;
        _duration.Text = _anim.Duration.ToString("0.##", CultureInfo.CurrentCulture);
        _loop.SelectedIndex = (int)_anim.Loop;
        _loopCount.Text = _anim.LoopCount.ToString();
        _loading = false;
        _timeline.SetAnimation(_anim);
        _player.SetAnimation(_anim.Clone());
        BuildInspector();
        RefreshHistoryButtons();
    }

    private void UpdatePreviewTarget()
    {
        if (IsVisible) S.SetPreview(_player, _onDevice.IsChecked == true);
    }

    // ------------------------------------------------------------ historique

    private void Snapshot()
    {
        _history.Push(AnimationStore.ToJson(_anim));
        RefreshHistoryButtons();
    }

    private DateTime _lastThrottled = DateTime.MinValue;

    /// <summary>Instantané limité (une entrée d'historique par geste continu, ex. glisser une couleur).</summary>
    private void SnapshotThrottled()
    {
        if ((DateTime.UtcNow - _lastThrottled).TotalMilliseconds > 700) Snapshot();
        _lastThrottled = DateTime.UtcNow;
    }

    private void Touch() => Touch(true);

    private void Touch(bool rebuildInspector)
    {
        _anim.EnsureTracks();
        _timeline.SetAnimation(_anim);
        _player.SetAnimation(_anim.Clone());
        _saveTimer.Stop();
        _saveTimer.Start();
        if (rebuildInspector) BuildInspector();
        RefreshHistoryButtons();
    }

    private void Undo()
    {
        var s = _history.Undo(AnimationStore.ToJson(_anim));
        if (s is null) return;
        _anim = AnimationStore.FromJson(s);
        RefreshAll();
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void Redo()
    {
        var s = _history.Redo(AnimationStore.ToJson(_anim));
        if (s is null) return;
        _anim = AnimationStore.FromJson(s);
        RefreshAll();
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void RefreshHistoryButtons()
    {
        _undo.IsEnabled = _history.CanUndo;
        _redo.IsEnabled = _history.CanRedo;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox) return;
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (ctrl && e.Key == Key.Z) { Undo(); e.Handled = true; }
        else if (ctrl && e.Key == Key.Y) { Redo(); e.Handled = true; }
        else if (ctrl && e.Key == Key.D) { DuplicateSelection(); e.Handled = true; }
        else if (e.Key == Key.Delete) { DeleteSelection(); e.Handled = true; }
        else if (e.Key == Key.Space) { TogglePlay(); e.Handled = true; }
    }

    // ------------------------------------------------------------ transport

    private void TogglePlay()
    {
        if (_player.IsPlaying) _player.Pause(S.Engine.Now);
        else _player.Play(S.Engine.Now);
        RefreshTransport();
    }

    private void RefreshTransport()
    {
        _playButton.Content = _player.IsPlaying ? "❚❚ Pause" : "▶ Lecture";
        double t = _player.LocalPosition(S.Engine.Now);
        _time.Text = $"{t:0.00} s / {_anim.Duration:0.##} s";
    }

    // ------------------------------------------------------------ propriétés

    private void ApplyDuration()
    {
        if (_loading) return;
        if (double.TryParse(_duration.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var d)
            || double.TryParse(_duration.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
        {
            d = Math.Clamp(d, CustomAnimation.MinDuration, CustomAnimation.MaxDuration);
            if (Math.Abs(d - _anim.Duration) > 1e-6)
            {
                Snapshot();
                AnimationEditing.SetDuration(_anim, d, _scaleKeys.IsChecked == true);
                Touch();
            }
        }
        _duration.Text = _anim.Duration.ToString("0.##", CultureInfo.CurrentCulture);
    }

    private void BuildInspector()
    {
        _inspector.Children.Clear();
        var keys = AnimationEditing.FindKeys(_anim, _timeline.Selection).ToList();
        var overlay = _anim.Overlays.FirstOrDefault(o => o.Id == _timeline.SelectedOverlay);

        if (overlay != null) { BuildOverlayInspector(overlay); return; }

        if (keys.Count == 0)
        {
            _inspector.Children.Add(Ui.Caption("Aucune image clé sélectionnée. Double-cliquez sur une piste pour en créer une.", "Dim"));
            BuildTrackTools();
            return;
        }

        var (track, key) = keys[0];
        if (keys.Count > 1) _inspector.Children.Add(Ui.Caption($"{keys.Count} images clés sélectionnées : les modifications s'appliquent à toutes.", "Dim"));
        else _inspector.Children.Add(Ui.Caption($"Zone {track.Zone} — image clé à {key.Time:0.00} s", "Dim"));

        _inspector.Children.Add(Ui.Caption("Couleur"));
        var color = new ColorButton(key.ParsedColor);
        color.ColorChanged += c =>
        {
            SnapshotThrottled();
            foreach (var (_, k) in keys) k.Color = c.ToHex();
            Touch(false);
        };
        _inspector.Children.Add(color);

        if (keys.Count == 1)
        {
            _inspector.Children.Add(Ui.Caption("Instant (s)"));
            var time = new TextBox { Text = key.Time.ToString("0.###", CultureInfo.CurrentCulture), Width = 90, HorizontalAlignment = HorizontalAlignment.Left };
            void CommitTime()
            {
                if (double.TryParse(time.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var t) && Math.Abs(t - key.Time) > 1e-6)
                {
                    Snapshot();
                    AnimationEditing.MoveKeyframes(_anim, new[] { key.Id }, t - key.Time);
                    Touch();
                }
            }
            time.LostFocus += (_, _) => CommitTime();
            time.KeyDown += (_, e) => { if (e.Key == Key.Enter) CommitTime(); };
            _inspector.Children.Add(time);
        }

        _inspector.Children.Add(Ui.Caption("Courbe de transition vers l'image suivante"));
        var easing = new ComboBox { MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var (kind, label) in Easing.Labels) easing.Items.Add(new ComboBoxItem { Content = label, Tag = kind });
        easing.SelectedIndex = Array.FindIndex(Easing.Labels, l => l.Kind == key.Easing);
        easing.SelectionChanged += (_, _) =>
        {
            if (easing.SelectedItem is not ComboBoxItem it) return;
            Snapshot();
            foreach (var (_, k) in keys) k.Easing = (EasingKind)it.Tag;
            Touch();
        };
        _inspector.Children.Add(easing);

        var hue = new CheckBox { Content = "Transition par la teinte (arc-en-ciel)", IsChecked = key.HueInterpolation, Margin = new Thickness(0, 10, 0, 0) };
        hue.Checked += (_, _) => { Snapshot(); foreach (var (_, k) in keys) k.HueInterpolation = true; Touch(); };
        hue.Unchecked += (_, _) => { Snapshot(); foreach (var (_, k) in keys) k.HueInterpolation = false; Touch(); };
        _inspector.Children.Add(hue);
        BuildTrackTools();
    }

    private void BuildTrackTools()
    {
        _inspector.Children.Add(Ui.Caption("Outils de piste"));
        var from = new ComboBox { Width = 90 };
        var to = new ComboBox { Width = 90 };
        for (int z = 1; z <= 5; z++) { from.Items.Add($"Zone {z}"); to.Items.Add($"Zone {z}"); }
        from.SelectedIndex = 0;
        to.SelectedIndex = 1;
        var copy = Ui.MakeButton("Copier", (_, _) =>
        {
            Snapshot();
            AnimationEditing.CopyTrack(_anim, from.SelectedIndex + 1, to.SelectedIndex + 1);
            Touch();
        }, tooltip: "Remplace la piste de destination par une copie de la piste source");
        var arrow = new TextBlock { Text = "→", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 8) };
        from.Margin = new Thickness(0, 0, 0, 8);
        to.Margin = new Thickness(0, 0, 8, 8);
        _inspector.Children.Add(Row(from, arrow, to, copy));
        var mutes = new WrapPanel();
        foreach (var t in _anim.Tracks)
        {
            var track = t;
            var cb = new CheckBox { Content = $"Z{t.Zone} muette", IsChecked = t.Muted };
            cb.Checked += (_, _) => { Snapshot(); track.Muted = true; Touch(); };
            cb.Unchecked += (_, _) => { Snapshot(); track.Muted = false; Touch(); };
            mutes.Children.Add(cb);
        }
        _inspector.Children.Add(mutes);
    }

    private void BuildOverlayInspector(AnimationOverlay o)
    {
        var d = EffectLibrary.Find(o.EffectId);
        _inspector.Children.Add(Ui.Caption($"Superposition : {d?.Name ?? o.EffectId} de {o.Start:0.00} s à {o.End:0.00} s. Glissez la barre ou ses bords sur la timeline.", "Dim"));
        _inspector.Children.Add(Ui.Caption("Mode de fusion"));
        var blend = new ComboBox { MinWidth = 200, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var (mode, label) in Blending.Labels) blend.Items.Add(new ComboBoxItem { Content = label, Tag = mode });
        blend.SelectedIndex = Array.FindIndex(Blending.Labels, l => l.Mode == o.Blend);
        blend.SelectionChanged += (_, _) =>
        {
            if (blend.SelectedItem is not ComboBoxItem it) return;
            Snapshot();
            o.Blend = (BlendMode)it.Tag;
            Touch();
        };
        _inspector.Children.Add(blend);
        _inspector.Children.Add(Ui.Caption("Opacité"));
        var op = new Slider { Minimum = 0, Maximum = 100, Value = o.Opacity * 100 };
        op.ValueChanged += (_, e) => { SnapshotThrottled(); o.Opacity = e.NewValue / 100; Touch(false); };
        _inspector.Children.Add(op);
        _inspector.Children.Add(Ui.Caption("Zones"));
        var zones = new WrapPanel();
        for (int i = 0; i < 5; i++)
        {
            int z = i;
            var cb = new CheckBox { Content = $"Z{i + 1}", IsChecked = o.Zones[i] };
            cb.Checked += (_, _) => { Snapshot(); o.Zones[z] = true; Touch(); };
            cb.Unchecked += (_, _) => { Snapshot(); o.Zones[z] = false; Touch(); };
            zones.Children.Add(cb);
        }
        _inspector.Children.Add(zones);
        if (d != null)
        {
            var editor = new ParameterEditor();
            editor.Load(d, o.Parameters);
            editor.ValueChanged += (_, _) =>
            {
                SnapshotThrottled();
                o.Parameters = new Dictionary<string, string>(editor.Values);
                Touch(false);
            };
            _inspector.Children.Add(editor);
        }
        _inspector.Children.Add(Row(Ui.MakeButton("Retirer la superposition", (_, _) =>
        {
            Snapshot();
            _anim.Overlays.Remove(o);
            _timeline.SelectOverlay(null);
            Touch();
        }, "DangerButton")));
    }

    // ------------------------------------------------------------ actions

    private void DuplicateSelection()
    {
        if (_timeline.Selection.Count == 0) return;
        Snapshot();
        var ids = AnimationEditing.DuplicateKeyframes(_anim, _timeline.Selection.ToList(), Math.Max(0.1, _anim.Duration * 0.1));
        Touch();
        _timeline.Select(ids);
    }

    private void DeleteSelection()
    {
        if (_timeline.SelectedOverlay is { } ov)
        {
            Snapshot();
            _anim.Overlays.RemoveAll(o => o.Id == ov);
            _timeline.SelectOverlay(null);
            Touch();
            return;
        }
        if (_timeline.Selection.Count == 0) return;
        Snapshot();
        AnimationEditing.DeleteKeyframes(_anim, _timeline.Selection.ToList());
        _timeline.Select(Array.Empty<string>());
        Touch();
    }

    private void AddOverlay()
    {
        if (_overlayEffect.SelectedItem is not ComboBoxItem it) return;
        var d = EffectLibrary.Find((string)it.Tag)!;
        Snapshot();
        double start = Math.Clamp(_player.LocalPosition(S.Engine.Now), 0, _anim.Duration);
        var o = new AnimationOverlay
        {
            EffectId = d.Id,
            Parameters = d.DefaultValues(),
            Start = start,
            End = Math.Min(_anim.Duration, start + Math.Max(0.5, _anim.Duration / 3)),
        };
        _anim.Overlays.Add(o);
        Touch();
        _timeline.InvalidateMeasure();
        _timeline.SelectOverlay(o.Id);
    }

    private void NewAnimation()
    {
        var name = Ui.Prompt(Window.GetWindow(this), "Nouvelle animation", "Nom de l'animation :", "Mon animation");
        if (string.IsNullOrWhiteSpace(name)) return;
        var a = CustomAnimation.CreateEmpty(name);
        S.SaveAnimation(a);
        LoadAnimation(a.Clone());
        FillList();
    }

    private void DuplicateAnimation()
    {
        var copy = AnimationEditing.DuplicateAnimation(_anim);
        S.SaveAnimation(copy);
        LoadAnimation(copy.Clone());
        FillList();
    }

    private void DeleteAnimation()
    {
        if (!Ui.Confirm(Window.GetWindow(this), "Supprimer l'animation", $"Supprimer définitivement « {_anim.Name} » ?")) return;
        _saveTimer.Stop();
        S.DeleteAnimation(_anim.Id);
        var next = S.Animations.All.FirstOrDefault();
        if (next != null) LoadAnimation(next.Clone());
        else { _anim = CustomAnimation.CreateEmpty(); S.SaveAnimation(_anim); RefreshAll(); }
        FillList();
    }

    private void Import()
    {
        var dlg = new OpenFileDialog { Filter = "Animation RGB Fusion (*.json)|*.json", Title = "Importer une animation" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var a = S.AnimationStore.Import(dlg.FileName, S.Animations.All.Select(x => x.Id));
            S.Animations.Set(a);
            LoadAnimation(a.Clone());
            FillList();
            S.Log.Info("Animations", $"Animation importée : « {a.Name} ».");
        }
        catch (Exception ex)
        {
            Ui.Error(Window.GetWindow(this), "Import impossible : " + ex.Message);
        }
    }

    private void Export()
    {
        var dlg = new SaveFileDialog { Filter = "Animation RGB Fusion (*.json)|*.json", FileName = _anim.Name + ".json", Title = "Exporter l'animation" };
        if (dlg.ShowDialog() != true) return;
        try { AnimationStore.Export(_anim, dlg.FileName); }
        catch (Exception ex) { Ui.Error(Window.GetWindow(this), "Export impossible : " + ex.Message); }
    }

    private void UseInProfile()
    {
        S.SaveAnimation(_anim);
        var setup = S.ActiveProfile?.Lighting.Clone() ?? new LightingSetup();
        setup.Layers.RemoveAll(l => l.EffectId == EffectLibrary.AnimationId && l.Parameters.TryGetValue("animation", out var id) && id == _anim.Id);
        setup.Layers.Add(new Layer
        {
            Name = _anim.Name,
            EffectId = EffectLibrary.AnimationId,
            Parameters = new Dictionary<string, string> { ["animation"] = _anim.Id, ["vitesse"] = "1" },
            Blend = BlendMode.Normal,
        });
        S.ApplyLightingToActive(setup);
        S.Log.Info("Animations", $"« {_anim.Name} » ajoutée au profil « {S.ActiveProfile?.Name} ».");
    }
}
