using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using GHubClick.App.Controls;
using GHubClick.App.Services;
using GHubClick.App.Views;
using GHubClick.Core.Profiles;
using GHubClick.Devices;
using WinForms = System.Windows.Forms;

namespace GHubClick.App;

public partial class MainWindow : Window
{
    private const int WM_HOTKEY = 0x0312;

    private readonly AppServices _s = AppServices.Instance;
    private readonly Dictionary<string, PageBase> _pages = new();
    private readonly DispatcherTimer _frameTimer;
    private readonly WinForms.NotifyIcon _tray;
    private readonly List<int> _registeredHotkeys = new();
    private PageBase? _current;
    private HwndSource? _hwnd;
    private bool _exiting;
    private bool _closed;
    private bool _trayHintShown;

    public MainWindow()
    {
        InitializeComponent();

        _frameTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _frameTimer.Tick += (_, _) =>
        {
            if (WindowState != WindowState.Minimized && IsVisible) _current?.OnFrame();
        };

        _tray = CreateTray();

        StateChanged += (_, _) =>
        {
            RootGrid.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
            MaxButton.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        };
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { _frameTimer.Start(); _current?.OnShown(); }
            else { _frameTimer.Stop(); _current?.OnHidden(); }
        };

        _s.DeviceStatusChanged += UpdateStatus;
        _s.ActiveProfileChanged += UpdateStatus;
        _s.SettingsChanged += RegisterHotkeys;
        _s.SettingsChanged += ApplyBackdrop;

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;

        SourceInitialized += (_, _) =>
        {
            _hwnd = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            _hwnd?.AddHook(WndProc);
            RegisterHotkeys();
            ApplyBackdrop();
        };

        NavDashboard.IsChecked = true;
        UpdateStatus();
        ContentRendered += (_, _) => { if (!_s.Settings.TutorialCompleted) StartTutorial(); };
    }

    // ------------------------------------------------------------ tutoriel

    private TutorialOverlay? _tutorial;

    public bool TutorialVisible => _tutorial is { Visibility: Visibility.Visible };

    public void TutorialNext() => _tutorial?.Next();

    public void SkipTutorial() => _tutorial?.Skip();

    /// <summary>Lance le tutoriel guidé (premier lancement, ou à la demande depuis les Paramètres).</summary>
    public void StartTutorial()
    {
        if (TutorialVisible) return;
        var steps = new List<TutorialStep>
        {
            new("Bienvenue dans G-HubClick !",
                "Ce court tutoriel (environ deux minutes) vous présente chaque section du logiciel. " +
                "Le Logitech G213 possède cinq zones lumineuses : bloc gauche, bloc central, bloc droit, navigation et pavé numérique. " +
                "Tous les réglages et effets s'appliquent à ces cinq zones.\n\nVous pouvez passer le tutoriel à tout moment (Échap) et le revoir depuis les Paramètres."),
            new("L'état du clavier",
                "Cette pastille indique en permanence le mode : vert = le G213 est connecté et piloté ; orange = mode simulation, " +
                "les effets ne s'affichent que sur le clavier virtuel. Le clavier est détecté automatiquement dès qu'il est branché.",
                nameof(NavDashboard), () => StatusCard),
            new("Tableau de bord",
                "Votre point de départ : le clavier virtuel montre en direct ce qu'affiche le G213. Changez de profil, réglez la luminosité, " +
                "allumez ou éteignez l'éclairage, et surveillez les performances. Une alerte apparaît si G HUB ou un autre logiciel RGB est ouvert.",
                nameof(NavDashboard), () => NavDashboard),
            new("Personnalisation RGB",
                "Cliquez sur une zone du clavier virtuel (Ctrl+clic pour en ajouter), choisissez sa couleur (HEX, RGB, HSV ou palettes) " +
                "et réglez la luminosité. Vous pouvez aussi superposer des effets en calques. Rien n'est envoyé au clavier avant « Appliquer au clavier ».",
                nameof(NavCustomize), () => NavCustomize),
            new("Bibliothèque d'effets",
                "39 effets animés : arc-en-ciel, aurore boréale, supernova, flammes, effets réactifs à la frappe… Chacun a son aperçu animé et ses réglages. " +
                "« Appliquer au profil actif » remplace l'éclairage, « Ajouter comme calque » le superpose.",
                nameof(NavLibrary), () => NavLibrary),
            new("Créateur d'animations",
                "Créez vos propres animations sans programmer : double-cliquez sur une piste pour poser une couleur, glissez pour la déplacer, " +
                "choisissez la transition, puis « Utiliser dans le profil actif ». Raccourcis : Espace, Ctrl+Z, Ctrl+D, Suppr.",
                nameof(NavAnimator), () => NavAnimator),
            new("Synchronisation musicale",
                "L'éclairage réagit au son joué par votre PC : basses, spectre, rythme, disco… Réglez la sensibilité et les fréquences. " +
                "Aucun son n'est enregistré : seuls des niveaux sont calculés.",
                nameof(NavMusic), () => NavMusic),
            new("Synchronisation écran",
                "Le clavier reprend les couleurs de votre écran : couleur dominante, cinq régions, mode cinéma ou gaming. " +
                "L'analyse est faite en mémoire, aucune capture n'est conservée.",
                nameof(NavScreen), () => NavScreen),
            new("Profils",
                "Enregistrez autant d'ambiances que vous voulez, marquez vos favoris, associez un profil à un jeu pour qu'il s'active tout seul, " +
                "ou planifiez des effets selon l'heure.",
                nameof(NavProfiles), () => NavProfiles),
            new("Paramètres",
                "Thème sombre ou clair, transparence de la fenêtre, démarrage avec Windows, économie d'énergie et raccourcis clavier. " +
                "Pensez au calibrage des couleurs : il corrige les dégradés délavés et le blanc bleuté des LED.",
                nameof(NavSettings), () => NavSettings),
            new("Diagnostics",
                "En cas de souci, « Lancer le test des zones » allume chaque zone pour vérifier le clavier, et « Exporter le rapport » " +
                "rassemble les informations utiles. Le journal indique tout ce que fait le logiciel.",
                nameof(NavDiagnostics), () => NavDiagnostics),
            new("C'est parti !",
                "G-HubClick continue de fonctionner en arrière-plan quand vous fermez la fenêtre : retrouvez-le grâce à son icône près de l'horloge. " +
                "Raccourcis utiles : Ctrl+Alt+→ / ← pour changer de profil, Ctrl+Alt+L pour allumer ou éteindre.\n\n" +
                "La notice d'utilisation complète est disponible dans le menu Démarrer. Bonne personnalisation !",
                nameof(NavDashboard)),
        };
        _tutorial = new TutorialOverlay(steps, key => { if (FindName(key) is RadioButton rb) rb.IsChecked = true; });
        _tutorial.Closed += skipped =>
        {
            OverlayHost.Children.Clear();
            _tutorial = null;
            _s.Settings.TutorialCompleted = true;
            _s.SaveSettings();
            _s.Log.Info("Tutoriel", skipped ? "Tutoriel passé." : "Tutoriel terminé.");
            NavDashboard.IsChecked = true;
        };
        OverlayHost.Children.Clear();
        OverlayHost.Children.Add(_tutorial);
        _tutorial.Start();
    }

    /// <summary>Crée la fenêtre sans l'afficher (démarrage réduit dans la zone de notification).</summary>
    public void InitializeHidden()
    {
        // Crée le handle (déclenche SourceInitialized : crochet de messages et raccourcis globaux) sans afficher la fenêtre.
        new WindowInteropHelper(this).EnsureHandle();
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    // ------------------------------------------------------------ apparence Windows 11

    private static bool IsWindows11 => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
    /// <summary>DWMWA_SYSTEMBACKDROP_TYPE est pris en charge à partir de Windows 11 22H2 (build 22621).</summary>
    private static bool SupportsBackdrop => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621);

    /// <summary>Barre de titre sombre/claire, coins arrondis et fond translucide Mica (Windows 11).</summary>
    public void ApplyBackdrop()
    {
        if (_hwnd is null) return;
        IntPtr h = _hwnd.Handle;
        int dark = _s.Settings.Theme == AppTheme.Sombre ? 1 : 0;
        DwmSetWindowAttribute(h, 20, ref dark, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
        if (!IsWindows11) return;

        int round = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(h, 33, ref round, sizeof(int)); // DWMWA_WINDOW_CORNER_PREFERENCE

        string mode = SupportsBackdrop ? _s.Settings.Transparence : "aucune";
        bool transparent = mode != "aucune";
        var margins = transparent ? new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 } : new MARGINS();
        DwmExtendFrameIntoClientArea(h, ref margins);
        int backdrop = mode switch { "mica" => 2, "acrylique" => 3, _ => 1 }; // DWMSBT_MAINWINDOW / TRANSIENTWINDOW / NONE
        DwmSetWindowAttribute(h, 38, ref backdrop, sizeof(int)); // DWMWA_SYSTEMBACKDROP_TYPE

        var chrome = System.Windows.Shell.WindowChrome.GetWindowChrome(this);
        if (chrome != null) chrome.GlassFrameThickness = transparent ? new Thickness(-1) : new Thickness(0);
        if (_hwnd.CompositionTarget != null)
            _hwnd.CompositionTarget.BackgroundColor = transparent ? System.Windows.Media.Colors.Transparent : System.Windows.Media.Colors.Black;

        if (transparent)
        {
            bool acrylic = mode == "acrylique";
            Background = System.Windows.Media.Brushes.Transparent;
            RootGrid.SetResourceReference(Panel.BackgroundProperty, acrylic ? "AcrylicTintBrush" : "MicaTintBrush");
            Sidebar.SetResourceReference(Border.BackgroundProperty, acrylic ? "SidebarAcrylicBrush" : "SidebarMicaBrush");
            // Cartes légèrement translucides : la transparence reste visible sans nuire à la lisibilité.
            Resources["CardBrush"] = FindResource("CardTransparentBrush");
        }
        else
        {
            SetResourceReference(BackgroundProperty, "BgBrush");
            RootGrid.Background = null;
            Sidebar.SetResourceReference(Border.BackgroundProperty, "SidebarBrush");
            Resources.Remove("CardBrush");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS { public int Left, Right, Top, Bottom; }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

    // ------------------------------------------------------------ navigation

    private void OnNav(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton rb) return;
        Navigate(rb.Name);
    }

    private void Navigate(string key)
    {
        if (!_pages.TryGetValue(key, out var page))
        {
            page = key switch
            {
                nameof(NavDashboard) => new DashboardPage(),
                nameof(NavCustomize) => new CustomizePage(),
                nameof(NavLibrary) => new LibraryPage(),
                nameof(NavAnimator) => new AnimatorPage(),
                nameof(NavMusic) => new MusicPage(),
                nameof(NavScreen) => new ScreenPage(),
                nameof(NavProfiles) => new ProfilesPage(),
                nameof(NavSettings) => new SettingsPage(),
                _ => new DiagnosticsPage(),
            };
            _pages[key] = page;
        }
        if (ReferenceEquals(page, _current)) return;
        _current?.OnHidden();
        _current = page;
        PageHost.Content = page;
        // OnShown après l'insertion dans l'arbre visuel, pour que IsVisible soit vrai.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (ReferenceEquals(_current, page) && IsVisible) page.OnShown();
        });
    }

    private void UpdateStatus()
    {
        bool real = _s.Devices.Mode == DeviceMode.Reel;
        StatusMode.Text = real ? "G213 connecté — contrôle réel" : "Mode simulation";
        StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, real ? "SuccessBrush" : "WarningBrush");
        StatusProfile.Text = _s.ActiveProfile is { } p ? "Profil : " + p.Name : "Aucun profil";
        _tray.Text = Truncate($"G-HubClick — {(real ? "G213 connecté" : "simulation")} — {_s.ActiveProfile?.Name ?? "aucun profil"}", 63);
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    // ------------------------------------------------------------ barre de titre

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximize(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_exiting && _s.Settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                _tray.ShowBalloonTip(3000, "G-HubClick", "L'éclairage reste actif en arrière-plan. Clic droit sur l'icône pour quitter.", WinForms.ToolTipIcon.Info);
            }
            return;
        }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        base.OnClosed(e);
        if (!_exiting) ExitApplication();
    }

    public void ExitApplication()
    {
        if (_exiting) return;
        _exiting = true;
        _current?.OnHidden();
        UnregisterHotkeys();
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _tray.Visible = false;
        _tray.Dispose();
        if (!_closed) Close();
        Application.Current.Shutdown();
    }

    // ------------------------------------------------------------ zone de notification

    private WinForms.NotifyIcon CreateTray()
    {
        var tray = new WinForms.NotifyIcon { Text = "G-HubClick", Visible = true };
        using (var stream = typeof(MainWindow).Assembly.GetManifestResourceStream("GHubClick.App.Assets.ghubclick.ico"))
        {
            if (stream != null) tray.Icon = new System.Drawing.Icon(stream);
        }
        var menu = new WinForms.ContextMenuStrip();
        menu.Opening += (_, _) => BuildTrayMenu(menu);
        BuildTrayMenu(menu);
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) ShowFromTray(); };
        return tray;
    }

    private void BuildTrayMenu(WinForms.ContextMenuStrip menu)
    {
        menu.Items.Clear();
        menu.Items.Add("Ouvrir G-HubClick", null, (_, _) => ShowFromTray());
        var profiles = new WinForms.ToolStripMenuItem("Profils");
        foreach (var p in _s.Profiles)
        {
            string id = p.Id;
            var item = new WinForms.ToolStripMenuItem((p.IsFavorite ? "★ " : "") + p.Name, null, (_, _) => _s.ActivateProfile(id))
            {
                Checked = p.Id == _s.ActiveProfile?.Id,
            };
            profiles.DropDownItems.Add(item);
        }
        menu.Items.Add(profiles);
        var lights = new WinForms.ToolStripMenuItem("Éclairage allumé", null, (_, _) => _s.SetLightsOn(!_s.Settings.LightsOn))
        {
            Checked = _s.Settings.LightsOn,
        };
        menu.Items.Add(lights);
        menu.Items.Add("Revoir le tutoriel", null, (_, _) => { ShowFromTray(); StartTutorial(); });
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Quitter", null, (_, _) => ExitApplication());
    }

    // ------------------------------------------------------------ raccourcis globaux

    private void RegisterHotkeys()
    {
        if (_hwnd is null) return;
        UnregisterHotkeys();
        int id = 0x5200;
        foreach (var h in _s.Settings.Hotkeys)
        {
            id++;
            if (!h.Enabled) continue;
            if (!Ui.TryGetHotkey(h.Gesture, out uint mods, out uint vk))
            {
                _s.Log.Warning("Raccourcis", $"Raccourci invalide pour « {HotkeyBinding.ActionLabel(h.Action)} » : {h.Gesture}");
                continue;
            }
            if (RegisterHotKey(_hwnd.Handle, id, mods, vk)) _registeredHotkeys.Add(id);
            else _s.Log.Warning("Raccourcis", $"{h.Gesture} est déjà utilisé par une autre application ({HotkeyBinding.ActionLabel(h.Action)}).");
        }
    }

    private void UnregisterHotkeys()
    {
        if (_hwnd is null) return;
        foreach (var id in _registeredHotkeys) UnregisterHotKey(_hwnd.Handle, id);
        _registeredHotkeys.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            int index = wParam.ToInt32() - 0x5201;
            if (index >= 0 && index < _s.Settings.Hotkeys.Count)
            {
                RunHotkey(_s.Settings.Hotkeys[index].Action);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private void RunHotkey(HotkeyAction action)
    {
        switch (action)
        {
            case HotkeyAction.ProfilSuivant: _s.ActivateRelative(1); break;
            case HotkeyAction.ProfilPrecedent: _s.ActivateRelative(-1); break;
            case HotkeyAction.BasculerEclairage: _s.SetLightsOn(!_s.Settings.LightsOn); break;
            case HotkeyAction.LuminositePlus: _s.SetActiveBrightness((_s.ActiveProfile?.Lighting.Brightness ?? 1) + 0.1); break;
            case HotkeyAction.LuminositeMoins: _s.SetActiveBrightness((_s.ActiveProfile?.Lighting.Brightness ?? 1) - 0.1); break;
            case HotkeyAction.AfficherFenetre: ShowFromTray(); break;
        }
    }

    // ------------------------------------------------------------ veille et session

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (e.Mode == PowerModes.Suspend) _s.OnSuspend();
            else if (e.Mode == PowerModes.Resume) _s.OnResume();
            else if (e.Mode == PowerModes.StatusChange) _s.ApplySettings();
        });
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (e.Reason == SessionSwitchReason.SessionLock) _s.OnSessionLock(true);
            else if (e.Reason == SessionSwitchReason.SessionUnlock) _s.OnSessionLock(false);
        });
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
