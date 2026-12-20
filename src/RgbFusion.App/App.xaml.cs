using System;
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

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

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

        try
        {
            _services = new AppServices(paths, Dispatcher);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Impossible d'initialiser RGB Fusion Studio :\n" + ex.Message, "RGB Fusion Studio", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        ThemeManager.Apply(_services.Settings.Theme);
        _window = new MainWindow();
        MainWindow = _window;
        _services.Start();

        bool fromStartup = e.Args.Any(a => a.Equals("--demarrage", StringComparison.OrdinalIgnoreCase));
        if (fromStartup && _services.Settings.StartMinimized) _window.InitializeHidden();
        else _window.Show();
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _services?.Log.Error("Interface", e.Exception.ToString());
        MessageBox.Show("Une erreur inattendue s'est produite. Elle a été enregistrée dans le journal (section Diagnostics).\n\n" + e.Exception.Message,
            "RGB Fusion Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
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
