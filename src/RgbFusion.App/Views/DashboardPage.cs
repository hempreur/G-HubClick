using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using RgbFusion.App.Controls;
using RgbFusion.App.Services;
using RgbFusion.Core.Profiles;
using RgbFusion.Devices;

namespace RgbFusion.App.Views;

public sealed class DashboardPage : PageBase
{
    private readonly KeyboardView _keyboard = new() { MaxHeight = 360 };
    private readonly TextBlock _deviceName = new() { FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _deviceDetail = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly Border _modeChip = new() { CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 4, 10, 4), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
    private readonly TextBlock _modeText = new() { FontWeight = FontWeights.Bold, FontSize = 12 };
    private readonly ComboBox _profiles = new() { MinWidth = 240, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _profileReason = new() { Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
    private readonly Slider _brightness = new() { Minimum = 0, Maximum = 100, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _brightnessValue = new();
    private readonly CheckBox _lights;
    private readonly WrapPanel _favorites = new();
    private readonly TextBlock _stats = new() { TextWrapping = TextWrapping.Wrap, LineHeight = 22 };
    private readonly Border _conflictCard;
    private readonly TextBlock _conflictText = new() { TextWrapping = TextWrapping.Wrap };
    private bool _loading;
    private long _lastPackets;
    private DateTime _lastStats = DateTime.UtcNow;

    public DashboardPage()
    {
        var root = new StackPanel { Margin = new Thickness(28, 24, 14, 24) };
        root.Children.Add(Header("Tableau de bord", "État du clavier, profil actif et réglages rapides."));

        _conflictText.SetResourceReference(TextBlock.ForegroundProperty, "WarningBrush");
        _conflictCard = Card(_conflictText, "Conflit potentiel avec un autre logiciel RGB");
        root.Children.Add(_conflictCard);

        root.Children.Add(Card(_keyboard));

        var cards = new System.Collections.Generic.List<UIElement>();
        // Périphérique
        var dev = new StackPanel();
        _deviceDetail.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        _modeChip.Child = _modeText;
        dev.Children.Add(_deviceName);
        dev.Children.Add(_modeChip);
        dev.Children.Add(_deviceDetail);
        cards.Add(Card(dev, "Périphérique"));

        // Profil actif
        var prof = new StackPanel();
        prof.Children.Add(_profiles);
        _profileReason.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        prof.Children.Add(_profileReason);
        prof.Children.Add(Ui.Caption("Favoris"));
        prof.Children.Add(_favorites);
        cards.Add(Card(prof, "Profil actif"));

        // Éclairage
        var light = new StackPanel();
        _lights = Ui.Switch("Éclairage allumé", S.Settings.LightsOn, on => S.SetLightsOn(on));
        light.Children.Add(_lights);
        light.Children.Add(Ui.Caption("Luminosité du profil"));
        light.Children.Add(Row(_brightness, _brightnessValue));
        _brightnessValue.Margin = new Thickness(10, 2, 0, 0);
        cards.Add(Card(light, "Éclairage"));

        // Performances
        _stats.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");
        cards.Add(Card(_stats, "Performances"));
        root.Children.Add(TwoColumns(cards.ToArray()));

        Content = Scroll(root);

        _profiles.SelectionChanged += (_, _) =>
        {
            if (_loading || _profiles.SelectedItem is not ComboBoxItem item) return;
            S.ActivateProfile((string)item.Tag);
        };
        _brightness.ValueChanged += (_, e) =>
        {
            _brightnessValue.Text = $"{e.NewValue:0} %";
            if (!_loading) S.SetActiveBrightness(e.NewValue / 100);
        };

        S.ActiveProfileChanged += Refresh;
        S.ProfilesChanged += Refresh;
        S.DeviceStatusChanged += RefreshDevice;
        S.ConflictsChanged += RefreshConflicts;
        S.SettingsChanged += () => { _lights.IsChecked = S.Settings.LightsOn; };
    }

    public override void OnShown()
    {
        Refresh();
        RefreshDevice();
        RefreshConflicts();
    }

    private void Refresh()
    {
        _loading = true;
        _profiles.Items.Clear();
        foreach (var p in S.Profiles)
        {
            var item = new ComboBoxItem { Content = (p.IsFavorite ? "★ " : "") + p.Name, Tag = p.Id };
            _profiles.Items.Add(item);
            if (p.Id == S.ActiveProfile?.Id) _profiles.SelectedItem = item;
        }
        var d = S.LastDecision;
        _profileReason.Text = d is null ? "" : d.Reason switch
        {
            ProfileReason.Application => $"Activé automatiquement : application « {d.Detail} » au premier plan.",
            ProfileReason.Planification => $"Activé par la planification horaire ({d.Detail}).",
            _ => "Choisi manuellement.",
        };
        _brightness.Value = (S.ActiveProfile?.Lighting.Brightness ?? 1) * 100;
        _brightnessValue.Text = $"{_brightness.Value:0} %";

        _favorites.Children.Clear();
        foreach (var p in S.Profiles.Where(p => p.IsFavorite))
        {
            string id = p.Id;
            _favorites.Children.Add(Ui.MakeButton("★ " + p.Name, (_, _) => S.ActivateProfile(id)));
        }
        if (_favorites.Children.Count == 0) _favorites.Children.Add(Ui.Caption("Marquez des profils comme favoris dans la section Profils.", "Dim"));
        _loading = false;
    }

    private void RefreshDevice()
    {
        var dev = S.Devices.Current;
        _deviceName.Text = dev.Name;
        bool real = S.Devices.Mode == DeviceMode.Reel;
        _modeText.Text = real ? "● CONTRÔLE RÉEL DU CLAVIER" : "● MODE SIMULATION — aucun clavier piloté";
        _modeChip.SetResourceReference(Border.BackgroundProperty, real ? "AccentSoftBrush" : "Surface2Brush");
        _modeText.SetResourceReference(TextBlock.ForegroundProperty, real ? "SuccessBrush" : "WarningBrush");
        _keyboard.Badge = real ? "" : "SIMULATION";
        if (real)
            _deviceDetail.Text = $"{dev.Capabilities.ZoneCount} zones RGB indépendantes. Éclairage individuel des touches : non disponible sur ce modèle.";
        else if (S.Settings.ForceSimulation)
            _deviceDetail.Text = "Mode simulation forcé dans les Paramètres. Désactivez-le pour piloter le clavier.";
        else
            _deviceDetail.Text = (S.Devices.HidSupported ? "Aucun Logitech G213 détecté. Branchez-le : il sera reconnu automatiquement." : "Accès HID indisponible sur ce système.")
                                 + (S.Devices.LastFailure is { } f ? "\n" + f : "");
    }

    private void RefreshConflicts()
    {
        var c = S.Conflicts;
        _conflictCard.Visibility = c.Count > 0 && S.Settings.WarnRgbConflicts ? Visibility.Visible : Visibility.Collapsed;
        _conflictText.Text = c.Count == 0 ? "" :
            $"En cours d'exécution : {string.Join(", ", c)}. Ces logiciels peuvent envoyer leurs propres couleurs au clavier. " +
            "Fermez-les (ou désactivez leur contrôle du G213) pour éviter les clignotements.";
    }

    public override void OnFrame()
    {
        _keyboard.SetColors(S.LatestActive);
        var now = DateTime.UtcNow;
        double seconds = (now - _lastStats).TotalSeconds;
        if (seconds < 1) return;
        long packets = S.Dispatcher.PacketsSent;
        double rate = (packets - _lastPackets) / seconds;
        _lastPackets = packets;
        _lastStats = now;
        _stats.Text =
            $"Images calculées : {S.Engine.MeasuredFps:0} / s (cible {S.Engine.TargetFps})\n" +
            $"Commandes USB : {rate:0} / s — total {packets}\n" +
            $"Erreurs de communication : {S.Dispatcher.Errors}\n" +
            $"Économie d'énergie : {(S.PowerSavingActive ? "active" : "inactive")}";
    }
}
