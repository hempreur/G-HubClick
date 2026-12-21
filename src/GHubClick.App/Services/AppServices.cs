using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Threading;
using GHubClick.Core.Animation;
using GHubClick.Core.Color;
using GHubClick.Core.Composition;
using GHubClick.Core.Diagnostics;
using GHubClick.Core.Effects;
using GHubClick.Core.Engine;
using GHubClick.Core.Profiles;
using GHubClick.Devices;
using GHubClick.Platform;

namespace GHubClick.App.Services;

/// <summary>Bibliothèque d'animations partagée avec le moteur (copies immuables).</summary>
public sealed class AnimationLibrary : IAnimationLookup
{
    private readonly ConcurrentDictionary<string, CustomAnimation> _items = new();

    public CustomAnimation? Find(string id) => _items.TryGetValue(id, out var a) ? a : null;

    public IReadOnlyList<CustomAnimation> All => _items.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    public void Set(CustomAnimation a) => _items[a.Id] = a.Clone();

    public void Remove(string id) => _items.TryRemove(id, out _);
}

/// <summary>Contrôleur central : état, persistance, moteur, périphérique, entrées, profils automatiques.</summary>
public sealed class AppServices : IDisposable
{
    private static AppServices? _instance;
    public static AppServices Instance => _instance ?? throw new InvalidOperationException("Services non initialisés.");

    private readonly DispatcherTimer _maintenance;
    private readonly Dispatcher _ui;
    private string? _lastForeground;
    private string? _manualOverrideFor;
    private DateTime _lastConflictCheck = DateTime.MinValue;
    private bool _locked;
    private bool _suspended;
    private bool _powerSaving;

    public AppServices(DataPaths paths, Dispatcher ui)
    {
        _instance = this;
        _ui = ui;
        Paths = paths;
        Directory.CreateDirectory(paths.Root);
        Log = new DiagnosticLog();
        Log.EnableFile(Path.Combine(paths.Logs, "ghubclick.log"));
        if (DataPaths.LastMigration is { } migration) Log.Info("Données", migration);
        Log.Info("Application", $"Démarrage de G-HubClick {typeof(AppServices).Assembly.GetName().Version} — données : {paths.Root}");

        SettingsStore = new SettingsStore(paths.SettingsFile);
        Settings = SettingsStore.Load(out var settingsError);
        if (settingsError != null) Log.Warning("Paramètres", "Fichier de paramètres illisible, valeurs par défaut restaurées : " + settingsError);

        ProfileStore = new ProfileStore(paths.Profiles);
        var errors = new List<string>();
        Profiles = ProfileStore.LoadAll(errors);
        foreach (var e in errors) Log.Warning("Profils", "Profil ignoré : " + e);
        if (Profiles.Count == 0)
        {
            Profiles = ProfileStore.RestoreDefaults();
            Log.Info("Profils", $"{Profiles.Count} profils prédéfinis installés.");
            SortProfiles();
        }

        AnimationStore = new AnimationStore(paths.Animations);
        errors.Clear();
        foreach (var a in AnimationStore.LoadAll(errors)) Animations.Set(a);
        foreach (var e in errors) Log.Warning("Animations", "Animation ignorée : " + e);
        if (Animations.All.Count == 0)
        {
            var demo = DemoAnimation();
            AnimationStore.Save(demo);
            Animations.Set(demo);
        }

        Dispatcher = new FrameDispatcher(() => Devices!.Current);
        Devices = new DeviceManager(
            OperatingSystem.IsWindows() ? new WindowsHidEnumerator() : new UnsupportedHidEnumerator(),
            new IKeyboardDriver[] { new G213Driver() },
            Log)
        { ForceSimulation = Settings.ForceSimulation };
        Devices.DeviceChanged += (_, _) =>
        {
            Dispatcher.ForceRefresh();
            _ui.BeginInvoke(() => DeviceStatusChanged?.Invoke());
        };

        Dispatcher.SendFailed += (_, msg) => Log.Error("USB", msg);
        Inputs = new InputHub(Log);
        Engine = new LightingEngine(Dispatcher, Inputs)
        {
            Animations = Animations,
            TargetFps = Settings.TargetFps,
            LightsOn = Settings.LightsOn,
            Calibration = Settings.Calibration.BuildLut(),
        };
        Hook = new KeyboardHook(Inputs.KeyboardActivity, () => Engine.Now);
        ActiveSource = new SetupFrameSource(new LightingSetup());
        Engine.SetActiveSource(ActiveSource);
        Engine.FrameRendered += (active, preview) =>
        {
            LatestActive = active;
            LatestPreview = preview;
        };

        _maintenance = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Maintenance(), ui);
    }

    public DataPaths Paths { get; }
    public DiagnosticLog Log { get; }
    public SettingsStore SettingsStore { get; }
    public AppSettings Settings { get; }
    public ProfileStore ProfileStore { get; }
    public List<Profile> Profiles { get; private set; }
    public AnimationStore AnimationStore { get; }
    public AnimationLibrary Animations { get; } = new();
    public DeviceManager Devices { get; }
    public FrameDispatcher Dispatcher { get; }
    public InputHub Inputs { get; }
    public LightingEngine Engine { get; }
    public KeyboardHook Hook { get; }
    public SetupFrameSource ActiveSource { get; }
    public Profile? ActiveProfile { get; private set; }
    public ProfileDecision? LastDecision { get; private set; }
    public IReadOnlyList<string> Conflicts { get; private set; } = Array.Empty<string>();
    public bool PowerSavingActive => _powerSaving;

    public volatile RgbColor[] LatestActive = new RgbColor[5];
    public volatile RgbColor[]? LatestPreview;

    public event Action? ActiveProfileChanged;
    public event Action? ProfilesChanged;
    public event Action? AnimationsChanged;
    public event Action? DeviceStatusChanged;
    public event Action? SettingsChanged;
    public event Action? ConflictsChanged;

    public void Start()
    {
        // Après une mise à jour (exécutable renommé ou déplacé), le démarrage automatique pointe vers l'exécutable actuel.
        if (OperatingSystem.IsWindows() && Environment.ProcessPath is { } exe)
        {
            try { if (StartupManager.IsEnabled()) StartupManager.SetEnabled(true, exe); }
            catch (Exception ex) { Log.Warning("Démarrage", ex.Message); }
        }
        var initial = Profiles.FirstOrDefault(p => p.Id == Settings.ActiveProfileId) ?? Profiles.FirstOrDefault();
        if (initial != null) ApplyProfile(initial, ProfileReason.Manuel, "Restauration du dernier profil");
        Devices.Start();
        Engine.Start();
        _maintenance.Start();
        Maintenance();
    }

    // ------------------------------------------------------------------ Profils

    private void SortProfiles()
        => Profiles = Profiles.OrderByDescending(p => p.IsFavorite).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    private void ApplyProfile(Profile profile, ProfileReason reason, string detail)
    {
        ActiveProfile = profile;
        LastDecision = new ProfileDecision(profile.Id, reason, detail);
        ActiveSource.Update(profile.Lighting.Clone());
        Dispatcher.ForceRefresh();
        Log.Info("Profils", $"Profil actif : « {profile.Name} » ({reason}{(string.IsNullOrEmpty(detail) ? "" : " — " + detail)}).");
        ActiveProfileChanged?.Invoke();
    }

    /// <summary>Activation manuelle d'un profil par l'utilisateur.</summary>
    public void ActivateProfile(string id)
    {
        var p = Profiles.FirstOrDefault(x => x.Id == id);
        if (p is null) return;
        Settings.ActiveProfileId = id;
        SaveSettings();
        _manualOverrideFor = _lastForeground ?? "";
        ApplyProfile(p, ProfileReason.Manuel, "");
    }

    public void ActivateRelative(int delta)
    {
        if (Profiles.Count == 0) return;
        int index = ActiveProfile is null ? 0 : Profiles.FindIndex(p => p.Id == ActiveProfile.Id);
        index = ((index + delta) % Profiles.Count + Profiles.Count) % Profiles.Count;
        ActivateProfile(Profiles[index].Id);
    }

    /// <summary>Enregistre l'éclairage dans le profil actif et l'applique au clavier (enregistrement automatique).</summary>
    public void ApplyLightingToActive(LightingSetup setup)
    {
        if (ActiveProfile is null)
        {
            var p = new Profile { Name = "Mon profil", Lighting = setup.Clone() };
            Profiles.Add(p);
            ProfileStore.Save(p);
            SortProfiles();
            ProfilesChanged?.Invoke();
            ActivateProfile(p.Id);
            return;
        }
        ActiveProfile.Lighting = setup.Clone();
        SaveProfile(ActiveProfile);
        ActiveSource.Update(ActiveProfile.Lighting.Clone());
        Dispatcher.ForceRefresh();
        ActiveProfileChanged?.Invoke();
    }

    public void SetActiveBrightness(double brightness)
    {
        if (ActiveProfile is null) return;
        ActiveProfile.Lighting.Brightness = Math.Clamp(brightness, 0, 1);
        ActiveSource.Update(ActiveProfile.Lighting.Clone());
        SaveProfile(ActiveProfile);
    }

    public void SaveProfile(Profile p)
    {
        try { ProfileStore.Save(p); }
        catch (Exception ex) { Log.Error("Profils", $"Enregistrement de « {p.Name} » impossible : {ex.Message}"); }
    }

    public Profile CreateProfile(string name)
    {
        var d = EffectLibrary.Find("zones")!;
        var p = new Profile { Name = name, Lighting = LightingSetup.Single("zones", d.DefaultValues()) };
        Profiles.Add(p);
        SaveProfile(p);
        SortProfiles();
        ProfilesChanged?.Invoke();
        return p;
    }

    public Profile DuplicateProfile(Profile p)
    {
        var copy = ProfileStore.Duplicate(p);
        Profiles.Add(copy);
        SortProfiles();
        ProfilesChanged?.Invoke();
        return copy;
    }

    public void RenameProfile(Profile p, string name)
    {
        ProfileStore.Rename(p, name);
        SortProfiles();
        ProfilesChanged?.Invoke();
        if (ActiveProfile?.Id == p.Id) ActiveProfileChanged?.Invoke();
    }

    public void ToggleFavorite(Profile p)
    {
        p.IsFavorite = !p.IsFavorite;
        SaveProfile(p);
        SortProfiles();
        ProfilesChanged?.Invoke();
    }

    public void DeleteProfile(Profile p)
    {
        ProfileStore.Delete(p.Id);
        Profiles.RemoveAll(x => x.Id == p.Id);
        Settings.Schedule.RemoveAll(s => s.ProfileId == p.Id);
        SaveSettings();
        ProfilesChanged?.Invoke();
        if (ActiveProfile?.Id == p.Id)
        {
            var next = Profiles.FirstOrDefault();
            if (next != null) ActivateProfile(next.Id);
            else
            {
                ActiveProfile = null;
                ActiveSource.Update(new LightingSetup());
                ActiveProfileChanged?.Invoke();
            }
        }
    }

    public Profile ImportProfile(string path)
    {
        var p = ProfileStore.Import(path, Profiles.Select(x => x.Id));
        Profiles.Add(p);
        SortProfiles();
        ProfilesChanged?.Invoke();
        Log.Info("Profils", $"Profil importé : « {p.Name} ».");
        return p;
    }

    public void RestoreDefaultProfiles()
    {
        var presets = ProfileStore.RestoreDefaults();
        foreach (var p in presets)
        {
            Profiles.RemoveAll(x => x.Id == p.Id);
            Profiles.Add(p);
        }
        SortProfiles();
        ProfilesChanged?.Invoke();
        if (ActiveProfile != null)
        {
            var refreshed = Profiles.FirstOrDefault(x => x.Id == ActiveProfile.Id);
            if (refreshed != null) ApplyProfile(refreshed, ProfileReason.Manuel, "Profils par défaut restaurés");
        }
        Log.Info("Profils", "Profils prédéfinis restaurés.");
    }

    public void NotifyProfilesChanged()
    {
        SortProfiles();
        ProfilesChanged?.Invoke();
    }

    // ------------------------------------------------------------------ Animations

    public void SaveAnimation(CustomAnimation a)
    {
        try
        {
            AnimationStore.Save(a);
            Animations.Set(a);
            AnimationsChanged?.Invoke();
        }
        catch (Exception ex)
        {
            Log.Error("Animations", $"Enregistrement de « {a.Name} » impossible : {ex.Message}");
        }
    }

    public void DeleteAnimation(string id)
    {
        AnimationStore.Delete(id);
        Animations.Remove(id);
        AnimationsChanged?.Invoke();
    }

    private static CustomAnimation DemoAnimation()
    {
        var a = CustomAnimation.CreateEmpty("Vague néon (exemple)");
        a.Duration = 3;
        var colors = new[] { "#00E5FF", "#7C4DFF", "#FF00A0" };
        for (int z = 1; z <= 5; z++)
        {
            double offset = (z - 1) * 0.25;
            AnimationEditing.AddKeyframe(a, z, 0, RgbColor.ParseHex(colors[0]), EasingKind.EntreeSortieDouces);
            AnimationEditing.AddKeyframe(a, z, 0.75 + offset, RgbColor.ParseHex(colors[1]), EasingKind.EntreeSortieDouces);
            AnimationEditing.AddKeyframe(a, z, 1.75 + offset * 0.5, RgbColor.ParseHex(colors[2]), EasingKind.EntreeSortieDouces);
            AnimationEditing.AddKeyframe(a, z, 3, RgbColor.ParseHex(colors[0]), EasingKind.Lineaire);
        }
        return a;
    }

    // ------------------------------------------------------------------ Aperçu

    /// <summary>Définit l'aperçu (clavier virtuel) ; sur le clavier physique uniquement si demandé.</summary>
    public void SetPreview(IFrameSource? source, bool onDevice)
    {
        Engine.SetPreview(source, onDevice);
        UpdateInputs();
    }

    // ------------------------------------------------------------------ Paramètres

    public void SaveSettings()
    {
        try { SettingsStore.Save(Settings); }
        catch (Exception ex) { Log.Error("Paramètres", "Enregistrement impossible : " + ex.Message); }
    }

    public void ApplySettings()
    {
        Devices.ForceSimulation = Settings.ForceSimulation;
        Engine.Calibration = Settings.Calibration.BuildLut();
        Dispatcher.ForceRefresh();
        Engine.LightsOn = Settings.LightsOn && !(_locked && Settings.TurnOffWhenLocked) && !_suspended;
        ApplyPowerPolicy();
        SaveSettings();
        SettingsChanged?.Invoke();
    }

    /// <summary>Rétablit les paramètres par défaut (profils et animations inchangés).</summary>
    public void ResetSettings()
    {
        var defaults = new AppSettings();
        defaults.Normalize();
        foreach (var prop in typeof(AppSettings).GetProperties())
            if (prop.CanWrite && prop.Name != nameof(AppSettings.ActiveProfileId))
                prop.SetValue(Settings, prop.GetValue(defaults));
        if (OperatingSystem.IsWindows())
        {
            try { StartupManager.SetEnabled(false, Environment.ProcessPath ?? ""); }
            catch (Exception ex) { Log.Warning("Paramètres", ex.Message); }
        }
        ApplySettings();
        Log.Info("Paramètres", "Paramètres par défaut rétablis.");
    }

    public void SetLightsOn(bool on)
    {
        Settings.LightsOn = on;
        ApplySettings();
    }

    // ------------------------------------------------------------------ Alimentation et session

    public void OnSuspend()
    {
        _suspended = true;
        if (Settings.TurnOffOnSleep)
        {
            Engine.LightsOn = false;
            Engine.RenderFrame(Engine.Now);
        }
        Devices.Disconnect();
        UpdateInputs();
        Log.Info("Alimentation", "Mise en veille : connexion au clavier fermée.");
    }

    public void OnResume()
    {
        _suspended = false;
        Log.Info("Alimentation", "Reprise après veille : reconnexion du clavier.");
        Devices.Scan();
        Dispatcher.ForceRefresh();
        ApplySettings();
        UpdateInputs();
    }

    public void OnSessionLock(bool locked)
    {
        _locked = locked;
        ApplySettings();
        UpdateInputs();
    }

    private void ApplyPowerPolicy()
    {
        bool saving = false;
        if (OperatingSystem.IsWindows())
        {
            var s = PowerStatus.Read();
            saving = (Settings.PowerSavingOnBattery && s.OnBattery) || (Settings.PowerSavingOnBatterySaver && s.BatterySaver);
        }
        if (saving != _powerSaving)
        {
            _powerSaving = saving;
            Log.Info("Alimentation", saving ? "Mode économie d'énergie activé." : "Mode économie d'énergie désactivé.");
        }
        Engine.TargetFps = saving ? Math.Min(Settings.PowerSavingFps, Settings.TargetFps) : Settings.TargetFps;
        Engine.PowerBrightness = saving ? Settings.PowerSavingBrightness : 1;
        Dispatcher.MaxRate = Engine.TargetFps;
    }

    // ------------------------------------------------------------------ Maintenance périodique

    private void Maintenance()
    {
        try
        {
            ResolveAutomaticProfile();
            ApplyPowerPolicy();
            UpdateInputs();
            if ((DateTime.UtcNow - _lastConflictCheck).TotalSeconds > 30 && OperatingSystem.IsWindows())
            {
                _lastConflictCheck = DateTime.UtcNow;
                var found = RgbConflictDetector.Detect();
                if (!found.SequenceEqual(Conflicts))
                {
                    Conflicts = found;
                    if (found.Count > 0) Log.Warning("Conflits", "Logiciel(s) RGB détecté(s) : " + string.Join(", ", found));
                    ConflictsChanged?.Invoke();
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("Maintenance", ex.Message);
        }
    }

    private void ResolveAutomaticProfile()
    {
        if (!OperatingSystem.IsWindows()) return;
        string? fg = ForegroundApplication.Current();
        if (fg is "g-hubclick.exe" or "ghubclickstudio.exe") fg = _lastForeground; // ignorer notre propre fenêtre
        if (fg != _lastForeground)
        {
            _lastForeground = fg;
            if (_manualOverrideFor != null && _manualOverrideFor != (fg ?? "")) _manualOverrideFor = null;
        }
        var decision = ProfileResolver.Resolve(Profiles, Settings, fg, DateTime.Now, Settings.ActiveProfileId);
        // Un choix manuel reste prioritaire tant que l'application au premier plan ne change pas.
        if (_manualOverrideFor != null && decision.Reason == ProfileReason.Application) return;
        if (decision.ProfileId is null || decision.ProfileId == ActiveProfile?.Id) return;
        var p = Profiles.FirstOrDefault(x => x.Id == decision.ProfileId);
        if (p != null) ApplyProfile(p, decision.Reason, decision.Detail);
    }

    /// <summary>Démarre uniquement les entrées nécessaires aux effets actifs ou en aperçu.</summary>
    public void UpdateInputs()
    {
        bool idle = _suspended || (_locked && Settings.TurnOffWhenLocked) || !Settings.LightsOn;
        var required = Engine.RequiredInputs();
        if (OperatingSystem.IsWindows())
        {
            ConfigureScreenCapture();
            Inputs.Apply(required, idle);
            bool wantHook = required.HasFlag(EffectInputs.Keyboard) && !idle;
            try
            {
                if (wantHook && !Hook.IsInstalled) { Hook.Install(); Log.Info("Entrées", "Effets réactifs à la frappe activés (seule la zone de chaque appui est utilisée)."); }
                else if (!wantHook && Hook.IsInstalled) { Hook.Uninstall(); Log.Info("Entrées", "Crochet clavier retiré."); }
            }
            catch (Exception ex)
            {
                Log.Error("Entrées", ex.Message);
            }
        }
    }

    private void ConfigureScreenCapture()
    {
        var layer = FindScreenLayer(Engine.PreviewSource) ?? FindScreenLayer(Engine.ActiveSource);
        if (layer is null) return;
        var d = EffectLibrary.Find("screensync")!;
        var values = d.CreateValues(layer.Parameters);
        Inputs.ScreenCapture.MonitorNumber = (int)values.Number("moniteur");
        Inputs.ScreenCapture.Frequency = values.Number("frequence");
    }

    private static Layer? FindScreenLayer(IFrameSource? source)
        => source is SetupFrameSource s ? s.Setup.Layers.FirstOrDefault(l => l.Enabled && l.EffectId == "screensync") : null;

    // ------------------------------------------------------------------ Fermeture

    public void Shutdown()
    {
        _maintenance.Stop();
        Engine.Stop();
        try
        {
            if (Settings.OnExit == ExitBehavior.Eteindre)
            {
                Engine.LightsOn = false;
                Engine.SetPreview(null, false);
                Dispatcher.ForceRefresh();
                Engine.RenderFrame(Engine.Now + 1);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Application", ex.Message);
        }
        Hook.Dispose();
        Inputs.Dispose();
        Devices.Dispose();
        SaveSettings();
        Log.Info("Application", "Arrêt de G-HubClick.");
    }

    public void Dispose() => Shutdown();
}
