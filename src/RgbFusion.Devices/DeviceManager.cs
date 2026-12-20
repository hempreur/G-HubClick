using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using RgbFusion.Core.Diagnostics;
using RgbFusion.Core.Engine;

namespace RgbFusion.Devices;

public enum DeviceMode
{
    /// <summary>Clavier physique connecté et piloté.</summary>
    Reel,
    /// <summary>Aucun clavier piloté : rendu uniquement sur le clavier virtuel.</summary>
    Simulation,
}

/// <summary>
/// Détection automatique, connexion et reconnexion du clavier. Bascule en mode simulation
/// lorsque le clavier est absent et revient au contrôle réel dès qu'il est rebranché.
/// </summary>
public sealed class DeviceManager : IDisposable
{
    private readonly IHidEnumerator _enumerator;
    private readonly IReadOnlyList<IKeyboardDriver> _drivers;
    private readonly DiagnosticLog _log;
    private readonly SimulatedKeyboard _simulation = new();
    private readonly object _lock = new();
    private Timer? _timer;
    private IRgbDevice? _real;
    private bool _forceSimulation;
    private int _scanning;
    private string? _lastFailure;

    public DeviceManager(IHidEnumerator enumerator, IEnumerable<IKeyboardDriver> drivers, DiagnosticLog log)
    {
        _enumerator = enumerator;
        _drivers = drivers.ToList();
        _log = log;
    }

    /// <summary>Intervalle de recherche lorsque le clavier est absent.</summary>
    public TimeSpan ScanInterval { get; set; } = TimeSpan.FromSeconds(2);

    public event EventHandler? DeviceChanged;

    public SimulatedKeyboard Simulation => _simulation;

    /// <summary>Périphérique courant : le clavier réel s'il est connecté, sinon le clavier simulé.</summary>
    public IRgbDevice Current
    {
        get
        {
            lock (_lock)
                return !_forceSimulation && _real is { IsConnected: true } ? _real : _simulation;
        }
    }

    public DeviceMode Mode => Current.IsSimulated ? DeviceMode.Simulation : DeviceMode.Reel;

    public IRgbDevice? RealDevice
    {
        get { lock (_lock) return _real is { IsConnected: true } ? _real : null; }
    }

    public bool HidSupported => _enumerator.IsSupported;

    public string? LastFailure => _lastFailure;

    public bool ForceSimulation
    {
        get => _forceSimulation;
        set
        {
            if (_forceSimulation == value) return;
            _forceSimulation = value;
            _log.Info("Périphérique", value ? "Mode simulation forcé par l'utilisateur." : "Mode simulation forcé désactivé.");
            DeviceChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Start()
    {
        _timer ??= new Timer(_ => Scan(), null, TimeSpan.Zero, ScanInterval);
    }

    /// <summary>Recherche immédiate (également appelée à la reprise après veille).</summary>
    public void Scan()
    {
        if (Interlocked.Exchange(ref _scanning, 1) == 1) return;
        try
        {
            if (!_enumerator.IsSupported) return;
            lock (_lock)
                if (_real is { IsConnected: true }) return;

            IReadOnlyList<HidDeviceInfo> devices;
            try
            {
                devices = _enumerator.Enumerate();
            }
            catch (Exception ex)
            {
                ReportFailure("Énumération HID impossible : " + ex.Message);
                return;
            }

            foreach (var info in devices)
            {
                var driver = _drivers.FirstOrDefault(d => d.Matches(info));
                if (driver is null) continue;
                try
                {
                    var transport = _enumerator.Open(info);
                    var device = driver.Create(transport, info);
                    if (device.Capabilities.ZoneCount <= 0)
                    {
                        device.Dispose();
                        continue;
                    }
                    device.Disconnected += OnDisconnected;
                    lock (_lock)
                    {
                        _real?.Dispose();
                        _real = device;
                    }
                    _lastFailure = null;
                    _log.Info("Périphérique", $"{driver.ModelName} connecté ({device.Capabilities.ZoneCount} zones, éclairage par touche : non).");
                    DeviceChanged?.Invoke(this, EventArgs.Empty);
                    return;
                }
                catch (Exception ex)
                {
                    ReportFailure($"{driver.ModelName} détecté mais inaccessible : {ex.Message}");
                }
            }
        }
        finally
        {
            Interlocked.Exchange(ref _scanning, 0);
        }
    }

    private void ReportFailure(string message)
    {
        if (message == _lastFailure) return;
        _lastFailure = message;
        _log.Warning("Périphérique", message);
    }

    private void OnDisconnected(object? sender, EventArgs e)
    {
        lock (_lock)
        {
            if (!ReferenceEquals(sender, _real)) return;
            _real?.Dispose();
            _real = null;
        }
        _log.Warning("Périphérique", "Clavier débranché ou injoignable : passage en mode simulation, reconnexion automatique en attente.");
        DeviceChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Ferme la connexion (avant la mise en veille par exemple).</summary>
    public void Disconnect()
    {
        lock (_lock)
        {
            if (_real is null) return;
            _real.Disconnected -= OnDisconnected;
            _real.Dispose();
            _real = null;
        }
        DeviceChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Expérimental : ouvre l'interface HID du clavier dont les rapports de sortie font <paramref name="outputLength"/> octets
    /// (64 pour le protocole par touche). Retourne null si le clavier n'expose pas une telle interface.
    /// </summary>
    public (IHidTransport Transport, HidDeviceInfo Info)? OpenInterfaceWithOutputLength(int outputLength)
    {
        if (!_enumerator.IsSupported) return null;
        var info = _enumerator.Enumerate(G213Protocol.VendorId)
            .FirstOrDefault(d => d.ProductId == G213Protocol.ProductId && d.OutputReportLength == outputLength);
        if (info is null) return null;
        return (_enumerator.Open(info), info);
    }

    /// <summary>Liste toutes les interfaces HID Logitech pour l'outil de diagnostic.</summary>
    public IReadOnlyList<HidDeviceInfo> ListLogitechInterfaces()
    {
        if (!_enumerator.IsSupported) return Array.Empty<HidDeviceInfo>();
        return _enumerator.Enumerate(G213Protocol.VendorId);
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
        lock (_lock)
        {
            _real?.Dispose();
            _real = null;
        }
    }
}
