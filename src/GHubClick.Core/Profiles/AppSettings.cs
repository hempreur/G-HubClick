using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using GHubClick.Core.Color;

namespace GHubClick.Core.Profiles;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AppTheme
{
    Sombre,
    Clair,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ExitBehavior
{
    ConserverCouleurs,
    Eteindre,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HotkeyAction
{
    ProfilSuivant,
    ProfilPrecedent,
    BasculerEclairage,
    LuminositePlus,
    LuminositeMoins,
    AfficherFenetre,
}

/// <summary>Raccourci clavier global : action + combinaison (« Ctrl+Alt+L »).</summary>
public sealed class HotkeyBinding
{
    public HotkeyAction Action { get; set; }
    public string Gesture { get; set; } = "";
    public bool Enabled { get; set; } = true;

    public static string ActionLabel(HotkeyAction a) => a switch
    {
        HotkeyAction.ProfilSuivant => "Profil suivant",
        HotkeyAction.ProfilPrecedent => "Profil précédent",
        HotkeyAction.BasculerEclairage => "Allumer / éteindre l'éclairage",
        HotkeyAction.LuminositePlus => "Augmenter la luminosité",
        HotkeyAction.LuminositeMoins => "Diminuer la luminosité",
        HotkeyAction.AfficherFenetre => "Afficher G-HubClick",
        _ => a.ToString(),
    };
}

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Ctrl = 2,
    Shift = 4,
    Win = 8,
}

public static class HotkeyParser
{
    /// <summary>Analyse « Ctrl+Alt+L ». La touche finale est renvoyée telle quelle (ex. « L », « F5 », « Haut »).</summary>
    public static bool TryParse(string? gesture, out HotkeyModifiers modifiers, out string key)
    {
        modifiers = HotkeyModifiers.None;
        key = "";
        if (string.IsNullOrWhiteSpace(gesture)) return false;
        var parts = gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2) return false;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl": case "control": modifiers |= HotkeyModifiers.Ctrl; break;
                case "alt": modifiers |= HotkeyModifiers.Alt; break;
                case "shift": case "maj": modifiers |= HotkeyModifiers.Shift; break;
                case "win": modifiers |= HotkeyModifiers.Win; break;
                default: return false;
            }
        }
        key = parts[^1];
        if (key.Length == 0) return false;
        string lower = key.ToLowerInvariant();
        if (lower is "ctrl" or "control" or "alt" or "shift" or "maj" or "win") return false;
        return modifiers != HotkeyModifiers.None;
    }

    public static string Format(HotkeyModifiers modifiers, string key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(HotkeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(key);
        return string.Join("+", parts);
    }
}

/// <summary>Paramètres de l'application, enregistrés localement.</summary>
public sealed class AppSettings
{
    public int Version { get; set; } = 1;
    public AppTheme Theme { get; set; } = AppTheme.Sombre;
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public string? ActiveProfileId { get; set; }
    public bool AutoSwitchByApplication { get; set; } = true;
    public bool ScheduleEnabled { get; set; } = true;
    public List<ScheduleEntry> Schedule { get; set; } = new();
    public List<HotkeyBinding> Hotkeys { get; set; } = DefaultHotkeys();
    public int TargetFps { get; set; } = 30;
    public bool PowerSavingOnBattery { get; set; } = true;
    public bool PowerSavingOnBatterySaver { get; set; } = true;
    public double PowerSavingBrightness { get; set; } = 0.5;
    public int PowerSavingFps { get; set; } = 15;
    public bool TurnOffWhenLocked { get; set; }
    public bool TurnOffOnSleep { get; set; } = true;
    public ExitBehavior OnExit { get; set; } = ExitBehavior.ConserverCouleurs;
    public bool ForceSimulation { get; set; }
    public bool WarnRgbConflicts { get; set; } = true;
    public bool LightsOn { get; set; } = true;
    public List<ColorPalette> Palettes { get; set; } = ColorPalette.CreateDefaults();
    public List<string> RecentColors { get; set; } = new();
    public ColorCalibration Calibration { get; set; } = new();
    /// <summary>Transparence de la fenêtre (Windows 11) : « aucune », « mica » ou « acrylique ».</summary>
    public string Transparence { get; set; } = "acrylique";
    /// <summary>Le tutoriel de premier lancement a été terminé ou passé.</summary>
    public bool TutorialCompleted { get; set; }

    public static List<HotkeyBinding> DefaultHotkeys() => new()
    {
        new() { Action = HotkeyAction.ProfilSuivant, Gesture = "Ctrl+Alt+Right" },
        new() { Action = HotkeyAction.ProfilPrecedent, Gesture = "Ctrl+Alt+Left" },
        new() { Action = HotkeyAction.BasculerEclairage, Gesture = "Ctrl+Alt+L" },
        new() { Action = HotkeyAction.LuminositePlus, Gesture = "Ctrl+Alt+Up" },
        new() { Action = HotkeyAction.LuminositeMoins, Gesture = "Ctrl+Alt+Down" },
        new() { Action = HotkeyAction.AfficherFenetre, Gesture = "Ctrl+Alt+R" },
    };

    public void Normalize()
    {
        TargetFps = Math.Clamp(TargetFps, 10, 60);
        PowerSavingFps = Math.Clamp(PowerSavingFps, 5, 60);
        PowerSavingBrightness = Math.Clamp(PowerSavingBrightness, 0.05, 1);
        Schedule ??= new List<ScheduleEntry>();
        Palettes ??= ColorPalette.CreateDefaults();
        RecentColors ??= new List<string>();
        if (Transparence is not ("aucune" or "mica" or "acrylique")) Transparence = "acrylique";
        Calibration ??= new ColorCalibration();
        Calibration.Normalize();
        Hotkeys ??= DefaultHotkeys();
        foreach (HotkeyAction a in Enum.GetValues<HotkeyAction>())
            if (Hotkeys.All(h => h.Action != a))
                Hotkeys.Add(DefaultHotkeys().First(h => h.Action == a));
    }
}
