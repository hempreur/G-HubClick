using System;
using System.Globalization;
using System.Windows.Markup;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using RgbFusion.App.Services;
using RgbFusion.Core.Profiles;

namespace RgbFusion.App;

public partial class App : Application
{
    private const string MutexName = "Local\\RGBFusionStudio.Instance";
    private const string ShowEventName = "Local\\RGBFusionStudio.Show";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private AppServices? _services;
    private MainWindow? _window;
    private AutoTest? _autoTest;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Interface entièrement en français (dates, nombres), quelle que soit la langue de Windows.
        var fr = new CultureInfo("fr-FR");
        CultureInfo.DefaultThreadCurrentCulture = fr;
        CultureInfo.DefaultThreadCurrentUICulture = fr;
        Thread.CurrentThread.CurrentCulture = fr;
        Thread.CurrentThread.CurrentUICulture = fr;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(fr.IetfLanguageTag)));

        // Instance unique : une seconde exécution ramène simplement la fenêtre existante.
        _mutex = new Mutex(true, MutexName, out bool created);
        if (!created)
        {
            try { EventWaitHandle.OpenExisting(ShowEventName).Set(); }
            catch (WaitHandleCannotBeOpenedException) { }
            Shutdown();
            return;
        }
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var listener = new Thread(() =>
        {
            while (_showEvent.WaitOne())
                Dispatcher.BeginInvoke(() => _window?.ShowFromTray());
        }) { IsBackground = true, Name = "RGB Fusion — instance unique" };
        listener.Start();

        DispatcherUnhandledException += OnUnhandled;

        string exeDir = AppContext.BaseDirectory;
        bool portable = File.Exists(Path.Combine(exeDir, "portable.txt"));
        var paths = DataPaths.Default(portable, exeDir);
        int autoIndex = Array.FindIndex(e.Args, a => a.Equals("--autotest", StringComparison.OrdinalIgnoreCase));
        string? autoDir = autoIndex >= 0 && autoIndex + 1 < e.Args.Length ? e.Args[autoIndex + 1] : null;
        if (autoDir != null)
        {
            paths = new DataPaths(Path.Combine(autoDir, "donnees"));
            Directory.CreateDirectory(autoDir);
            AppDomain.CurrentDomain.UnhandledException += (_, ev) =>
                File.AppendAllText(Path.Combine(autoDir, "rapport.txt"), "Plantage : " + ev.ExceptionObject + Environment.NewLine);
        }

        try
        {
            _services = new AppServices(paths, Dispatcher);
        }
        catch (Exception ex)
        {
            if (autoDir != null)
            {
                File.AppendAllText(Path.Combine(autoDir, "rapport.txt"), "Initialisation impossible : " + ex + Environment.NewLine);
                Shutdown(3);
                return;
            }
            MessageBox.Show("Impossible d'initialiser G-HubClick :\n" + ex.Message, "G-HubClick", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        if (autoDir != null)
        {
            _services.Settings.ForceSimulation = true;
            _services.Settings.CloseToTray = false;
            _services.Settings.Transparence = "aucune"; // captures d'écran nettes et reproductibles
            _services.ApplySettings();
        }
        try
        {
            ThemeManager.Apply(_services.Settings.Theme);
            _window = new MainWindow();
        }
        catch (Exception ex) when (autoDir != null)
        {
            File.AppendAllText(Path.Combine(autoDir, "rapport.txt"), "Création de la fenêtre impossible : " + ex + Environment.NewLine);
            Shutdown(4);
            return;
        }
        MainWindow = _window;
        _services.Start();

        if (autoDir != null)
        {
            _autoTest = new AutoTest(_window, autoDir);
            _window.WindowStartupLocation = WindowStartupLocation.Manual;
            _window.Left = 0;
            _window.Top = 0;
            _window.Width = 1440;
            _window.Height = 900;
            _window.Show();
            _autoTest.Run();
            return;
        }

        bool fromStartup = e.Args.Any(a => a.Equals("--demarrage", StringComparison.OrdinalIgnoreCase));
        if (fromStartup && _services.Settings.StartMinimized) _window.InitializeHidden();
        else _window.Show();
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _services?.Log.Error("Interface", e.Exception.ToString());
        if (_autoTest != null)
        {
            _autoTest.RecordError(e.Exception.ToString());
            e.Handled = true;
            return;
        }
        MessageBox.Show("Une erreur inattendue s'est produite. Elle a été enregistrée dans le journal (section Diagnostics).\n\n" + e.Exception.Message,
            "G-HubClick", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Shutdown();
        _showEvent?.Dispose();
        if (_mutex != null)
        {
            try { _mutex.ReleaseMutex(); } catch (ApplicationException) { }
            _mutex.Dispose();
        }
        base.OnExit(e);
    }
}
