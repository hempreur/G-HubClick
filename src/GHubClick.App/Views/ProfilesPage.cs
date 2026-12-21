using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using GHubClick.App.Services;
using GHubClick.Core.Effects;
using GHubClick.Core.Profiles;

namespace GHubClick.App.Views;

/// <summary>Gestion des profils : création, duplication, favoris, import/export, applications associées, planification.</summary>
public sealed class ProfilesPage : PageBase
{
    private readonly ListBox _list = new() { MinHeight = 300 };
    private readonly StackPanel _detail = new();
    private readonly StackPanel _schedule = new();
    private readonly CheckBox _autoApps;
    private readonly CheckBox _scheduleEnabled;

    public ProfilesPage()
    {
        var root = new StackPanel { Margin = new Thickness(28, 24, 14, 24) };
        root.Children.Add(Header("Profils",
            "Nombre illimité de profils locaux, enregistrés automatiquement. Associez des jeux ou applications pour un changement automatique, et planifiez des effets selon l'heure."));

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = new StackPanel();
        left.Children.Add(_list);
        left.Children.Add(Row(
            Ui.MakeButton("Activer", (_, _) => { if (Selected is { } p) S.ActivateProfile(p.Id); Fill(); }, "AccentButton"),
            Ui.MakeButton("Nouveau", (_, _) => NewProfile()),
            Ui.MakeButton("Dupliquer", (_, _) => { if (Selected is { } p) Select(S.DuplicateProfile(p).Id); })));
        left.Children.Add(Row(
            Ui.MakeButton("Renommer", (_, _) => Rename()),
            Ui.MakeButton("★ Favori", (_, _) => { if (Selected is { } p) { S.ToggleFavorite(p); Select(p.Id); } }),
            Ui.MakeButton("Supprimer", (_, _) => Delete(), "DangerButton")));
        left.Children.Add(Row(
            Ui.MakeButton("Importer…", (_, _) => Import()),
            Ui.MakeButton("Exporter…", (_, _) => Export())));
        left.Children.Add(Row(Ui.MakeButton("Restaurer les profils par défaut", (_, _) => RestoreDefaults())));
        var leftCard = Card(left, "Mes profils");
        Grid.SetColumn(leftCard, 0);
        grid.Children.Add(leftCard);

        var right = new StackPanel();
        right.Children.Add(Card(_detail, "Profil sélectionné"));
        var sched = new StackPanel();
        _autoApps = Ui.Switch("Changer automatiquement de profil selon l'application au premier plan", S.Settings.AutoSwitchByApplication, on =>
        {
            S.Settings.AutoSwitchByApplication = on;
            S.SaveSettings();
        });
        _scheduleEnabled = Ui.Switch("Activer la planification horaire", S.Settings.ScheduleEnabled, on =>
        {
            S.Settings.ScheduleEnabled = on;
            S.SaveSettings();
        });
        sched.Children.Add(_autoApps);
        sched.Children.Add(_scheduleEnabled);
        sched.Children.Add(Ui.Caption("Priorité : application associée, puis plage horaire, puis profil choisi manuellement.", "Dim"));
        sched.Children.Add(_schedule);
        sched.Children.Add(Row(Ui.MakeButton("Ajouter une plage horaire", (_, _) => AddSchedule())));
        right.Children.Add(Card(sched, "Changement automatique et planification"));
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        root.Children.Add(grid);
        Content = Scroll(root);

        _list.SelectionChanged += (_, _) => BuildDetail();
        S.ProfilesChanged += () => { if (IsVisible) Fill(); };
        S.ActiveProfileChanged += () => { if (IsVisible) Fill(); };
    }

    private Profile? Selected => _list.SelectedItem is ListBoxItem it ? S.Profiles.FirstOrDefault(p => p.Id == (string)it.Tag) : null;

    public override void OnShown()
    {
        Fill();
        BuildSchedule();
    }

    private void Fill()
    {
        string? keep = Selected?.Id ?? S.ActiveProfile?.Id;
        _list.Items.Clear();
        foreach (var p in S.Profiles)
        {
            var panel = new StackPanel();
            var title = new TextBlock { Text = (p.IsFavorite ? "★ " : "") + p.Name, FontWeight = FontWeights.SemiBold };
            panel.Children.Add(title);
            string info = string.Join(" + ", p.Lighting.Layers.Select(l => EffectLibrary.Find(l.EffectId)?.Name ?? l.EffectId));
            if (p.Id == S.ActiveProfile?.Id) info = "● Actif — " + info;
            panel.Children.Add(Ui.Caption(info, "Dim"));
            var item = new ListBoxItem { Content = panel, Tag = p.Id };
            _list.Items.Add(item);
            if (p.Id == keep) _list.SelectedItem = item;
        }
        if (_list.SelectedIndex < 0 && _list.Items.Count > 0) _list.SelectedIndex = 0;
        BuildDetail();
    }

    private void Select(string id)
    {
        Fill();
        foreach (ListBoxItem it in _list.Items)
            if ((string)it.Tag == id) _list.SelectedItem = it;
    }

    private void BuildDetail()
    {
        _detail.Children.Clear();
        var p = Selected;
        if (p is null)
        {
            _detail.Children.Add(Ui.Caption("Aucun profil.", "Dim"));
            return;
        }
        var name = new TextBlock { Text = p.Name, FontSize = 18, FontWeight = FontWeights.SemiBold };
        _detail.Children.Add(name);
        _detail.Children.Add(Ui.Caption($"Créé le {p.CreatedUtc.ToLocalTime():g} — modifié le {p.ModifiedUtc.ToLocalTime():g}", "Dim"));
        _detail.Children.Add(Ui.Caption($"Calques : {string.Join(", ", p.Lighting.Layers.Select(l => l.Name))} — luminosité {p.Lighting.Brightness * 100:0} %"));

        _detail.Children.Add(Ui.Caption("Applications et jeux associés (activation automatique au premier plan)"));
        var apps = new WrapPanel();
        foreach (var exe in p.Applications.ToList())
        {
            string e = exe;
            var chip = Ui.MakeButton(e + "  ✕", (_, _) =>
            {
                p.Applications.Remove(e);
                S.SaveProfile(p);
                BuildDetail();
            }, tooltip: "Retirer cette association");
            apps.Children.Add(chip);
        }
        if (p.Applications.Count == 0) apps.Children.Add(Ui.Caption("Aucune application associée.", "Dim"));
        _detail.Children.Add(apps);

        var input = new TextBox { Width = 200, Margin = new Thickness(0, 0, 8, 8) };
        var running = new ComboBox { Width = 220, Margin = new Thickness(0, 0, 8, 8), HorizontalAlignment = HorizontalAlignment.Left };
        running.DropDownOpened += (_, _) =>
        {
            running.Items.Clear();
            foreach (var name2 in RunningApplications()) running.Items.Add(name2);
        };
        running.SelectionChanged += (_, _) => { if (running.SelectedItem is string s) input.Text = s; };
        _detail.Children.Add(Row(input, Ui.MakeButton("Associer", (_, _) => AddApp(p, input.Text)),
            Ui.MakeButton("Parcourir…", (_, _) =>
            {
                var dlg = new OpenFileDialog { Filter = "Programmes (*.exe)|*.exe", Title = "Choisir un jeu ou une application" };
                if (dlg.ShowDialog() == true) AddApp(p, dlg.FileName);
            })));
        _detail.Children.Add(Ui.Caption("ou choisir parmi les applications ouvertes :", "Dim"));
        _detail.Children.Add(running);
    }

    private static string[] RunningApplications()
    {
        try
        {
            return Process.GetProcesses()
                .Where(pr => { try { return pr.MainWindowHandle != IntPtr.Zero; } catch (InvalidOperationException) { return false; } })
                .Select(pr => { try { return pr.ProcessName.ToLowerInvariant() + ".exe"; } catch (InvalidOperationException) { return ""; } })
                .Where(n => n.Length > 4 && n != "g-hubclick.exe" && n != "ghubclickstudio.exe")
                .Distinct()
                .OrderBy(n => n)
                .ToArray();
        }
        catch (Exception)
        {
            return Array.Empty<string>();
        }
    }

    private void AddApp(Profile p, string text)
    {
        var exe = Profile.NormalizeExecutable(text);
        if (exe.Length == 0) return;
        if (!p.Applications.Contains(exe)) p.Applications.Add(exe);
        S.SaveProfile(p);
        BuildDetail();
    }

    private void NewProfile()
    {
        var name = Ui.Prompt(Window.GetWindow(this), "Nouveau profil", "Nom du profil :", "Nouveau profil");
        if (string.IsNullOrWhiteSpace(name)) return;
        Select(S.CreateProfile(name).Id);
    }

    private void Rename()
    {
        var p = Selected;
        if (p is null) return;
        var name = Ui.Prompt(Window.GetWindow(this), "Renommer le profil", "Nouveau nom :", p.Name);
        if (string.IsNullOrWhiteSpace(name)) return;
        S.RenameProfile(p, name);
        Select(p.Id);
    }

    private void Delete()
    {
        var p = Selected;
        if (p is null) return;
        if (!Ui.Confirm(Window.GetWindow(this), "Supprimer le profil", $"Supprimer définitivement le profil « {p.Name} » ?")) return;
        S.DeleteProfile(p);
        Fill();
        BuildSchedule();
    }

    private void Import()
    {
        var dlg = new OpenFileDialog { Filter = "Profil G-HubClick (*.json)|*.json", Title = "Importer un profil" };
        if (dlg.ShowDialog() != true) return;
        try { Select(S.ImportProfile(dlg.FileName).Id); }
        catch (Exception ex) { Ui.Error(Window.GetWindow(this), "Import impossible : " + ex.Message); }
    }

    private void Export()
    {
        var p = Selected;
        if (p is null) return;
        var dlg = new SaveFileDialog { Filter = "Profil G-HubClick (*.json)|*.json", FileName = p.Name + ".json", Title = "Exporter le profil" };
        if (dlg.ShowDialog() != true) return;
        try { ProfileStore.Export(p, dlg.FileName); }
        catch (Exception ex) { Ui.Error(Window.GetWindow(this), "Export impossible : " + ex.Message); }
    }

    private void RestoreDefaults()
    {
        if (!Ui.Confirm(Window.GetWindow(this), "Restaurer les profils par défaut",
            "Les profils prédéfinis seront réinstallés dans leur état d'origine. Vos profils personnels sont conservés. Continuer ?")) return;
        S.RestoreDefaultProfiles();
        Fill();
    }

    // ------------------------------------------------------------ planification

    private static readonly (DayOfWeek Day, string Label)[] Days =
    {
        (DayOfWeek.Monday, "L"), (DayOfWeek.Tuesday, "Ma"), (DayOfWeek.Wednesday, "Me"), (DayOfWeek.Thursday, "J"),
        (DayOfWeek.Friday, "V"), (DayOfWeek.Saturday, "S"), (DayOfWeek.Sunday, "D"),
    };

    private void BuildSchedule()
    {
        _schedule.Children.Clear();
        if (S.Settings.Schedule.Count == 0)
        {
            _schedule.Children.Add(Ui.Caption("Aucune plage horaire.", "Dim"));
            return;
        }
        foreach (var entry in S.Settings.Schedule.ToList())
        {
            var e = entry;
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            var enabled = new CheckBox { IsChecked = e.Enabled, ToolTip = "Plage active", VerticalAlignment = VerticalAlignment.Center };
            enabled.Checked += (_, _) => { e.Enabled = true; S.SaveSettings(); };
            enabled.Unchecked += (_, _) => { e.Enabled = false; S.SaveSettings(); };
            row.Children.Add(enabled);
            var profile = new ComboBox { Width = 190, Margin = new Thickness(0, 0, 8, 8) };
            foreach (var p in S.Profiles)
            {
                var it = new ComboBoxItem { Content = p.Name, Tag = p.Id };
                profile.Items.Add(it);
                if (p.Id == e.ProfileId) profile.SelectedItem = it;
            }
            profile.SelectionChanged += (_, _) => { if (profile.SelectedItem is ComboBoxItem it) { e.ProfileId = (string)it.Tag; S.SaveSettings(); } };
            row.Children.Add(profile);
            var start = new TextBox { Text = e.Start, Width = 64, Margin = new Thickness(0, 0, 4, 8), ToolTip = "Début (HH:mm)" };
            var end = new TextBox { Text = e.End, Width = 64, Margin = new Thickness(4, 0, 8, 8), ToolTip = "Fin (HH:mm)" };
            start.LostFocus += (_, _) => { if (ScheduleEntry.TryParseTime(start.Text, out _)) { e.Start = start.Text.Trim(); S.SaveSettings(); } else start.Text = e.Start; };
            end.LostFocus += (_, _) => { if (ScheduleEntry.TryParseTime(end.Text, out _)) { e.End = end.Text.Trim(); S.SaveSettings(); } else end.Text = e.End; };
            row.Children.Add(start);
            row.Children.Add(new TextBlock { Text = "→", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) });
            row.Children.Add(end);
            foreach (var (day, label) in Days)
            {
                var d = day;
                var cb = new CheckBox { Content = label, IsChecked = e.Days.Contains(day), Margin = new Thickness(0, 0, 6, 8) };
                cb.Checked += (_, _) => { if (!e.Days.Contains(d)) e.Days.Add(d); S.SaveSettings(); };
                cb.Unchecked += (_, _) => { e.Days.Remove(d); S.SaveSettings(); };
                row.Children.Add(cb);
            }
            row.Children.Add(Ui.MakeButton("✕", (_, _) => { S.Settings.Schedule.Remove(e); S.SaveSettings(); BuildSchedule(); }, tooltip: "Supprimer la plage"));
            _schedule.Children.Add(row);
        }
    }

    private void AddSchedule()
    {
        var p = Selected ?? S.ActiveProfile ?? S.Profiles.FirstOrDefault();
        if (p is null) return;
        S.Settings.Schedule.Add(new ScheduleEntry { ProfileId = p.Id });
        S.SaveSettings();
        BuildSchedule();
    }
}
