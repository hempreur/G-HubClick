using System;
using RgbFusion.Core.Color;
using RgbFusion.Core.Engine;
using RgbFusion.Core.Layout;

namespace RgbFusion.Devices;

/// <summary>Pilote d'un modèle de clavier (permet d'ajouter d'autres claviers ultérieurement).</summary>
public interface IKeyboardDriver
{
    string ModelName { get; }
    ushort VendorId { get; }
    /// <summary>Vrai si cette interface HID est celle qui pilote l'éclairage de ce modèle.</summary>
    bool Matches(HidDeviceInfo device);
    IRgbDevice Create(IHidTransport transport, HidDeviceInfo device);
}

public sealed class G213Driver : IKeyboardDriver
{
    public string ModelName => "Logitech G213 Prodigy";
    public ushort VendorId => G213Protocol.VendorId;
    public bool Matches(HidDeviceInfo device) => G213Protocol.IsLightingInterface(device);
    public IRgbDevice Create(IHidTransport transport, HidDeviceInfo device) => new G213Keyboard(transport, device);
}

/// <summary>Clavier G213 physique. Cinq zones, pas d'éclairage par touche.</summary>
public sealed class G213Keyboard : IRgbDevice
{
    private readonly IHidTransport _transport;
    private readonly object _lock = new();
    private bool _connected = true;

    public G213Keyboard(IHidTransport transport, HidDeviceInfo info)
    {
        _transport = transport;
        Info = info;
    }

    public HidDeviceInfo Info { get; }
    public string Name => "Logitech G213 Prodigy";
    public string Identifier => Info.Path;
    public bool IsSimulated => false;
    public bool IsConnected => _connected && _transport.IsOpen;

    public DeviceCapabilities Capabilities { get; } = new(
        ZoneCount: G213Protocol.ZoneCount,
        PerKeyLighting: false,
        HardwareEffects: true,
        MaxUpdatesPerSecond: 30);

    public event EventHandler? Disconnected;

    public long PacketsWritten { get; private set; }

    private void Send(byte[] report)
    {
        lock (_lock)
        {
            if (!IsConnected) throw new DeviceCommunicationException("Clavier déconnecté.");
            try
            {
                _transport.Write(report);
                PacketsWritten++;
            }
            catch (DeviceCommunicationException)
            {
                MarkDisconnected();
                throw;
            }
            catch (Exception ex)
            {
                MarkDisconnected();
                throw new DeviceCommunicationException("Erreur de communication : " + ex.Message, ex);
            }
        }
    }

    private void MarkDisconnected()
    {
        if (!_connected) return;
        _connected = false;
        Disconnected?.Invoke(this, EventArgs.Empty);
    }

    public void SetZoneColor(int zoneIndex, RgbColor color)
    {
        if (zoneIndex < 0 || zoneIndex >= Capabilities.ZoneCount)
            throw new ArgumentOutOfRangeException(nameof(zoneIndex), $"Le {Name} ne possède que {Capabilities.ZoneCount} zones.");
        Send(G213Protocol.StaticColor(zoneIndex + 1, color));
    }

    public void SetAllZones(RgbColor color) => Send(G213Protocol.StaticColor(0, color));

    /// <summary>Lance l'effet matériel « respiration » intégré au clavier (fonctionne sans le logiciel).</summary>
    public void StartHardwareBreathing(RgbColor color, int periodMs) => Send(G213Protocol.Breathing(color, periodMs));

    /// <summary>Lance l'effet matériel « cycle de couleurs » intégré au clavier.</summary>
    public void StartHardwareCycle(int periodMs) => Send(G213Protocol.ColorCycle(periodMs));

    /// <summary>
    /// Expérimental : envoie une trame brute de 20 octets sur l'interface d'éclairage (sondage de zones).
    /// Ne contourne aucune sécurité : seules des commandes de couleur sont construites par G213Protocol.
    /// </summary>
    public void SendExperimental(byte[] report)
    {
        if (report.Length != G213Protocol.ReportLength || report[0] != G213Protocol.LongReportId || report[1] != 0xFF || report[2] != 0x0C)
            throw new ArgumentException("Seules les commandes d'éclairage (11 FF 0C …) sont autorisées.", nameof(report));
        Send(report);
    }

    public void Dispose()
    {
        _connected = false;
        _transport.Dispose();
    }
}

/// <summary>
/// Clavier virtuel utilisé lorsque aucun G213 n'est détecté. Rien n'est envoyé à un matériel :
/// l'interface signale clairement le « Mode simulation ».
/// </summary>
public sealed class SimulatedKeyboard : IRgbDevice
{
    private readonly RgbColor[] _colors = new RgbColor[G213Layout.ZoneCount];

    public string Name => "G213 virtuel (simulation)";
    public string Identifier => "simulation";
    public bool IsSimulated => true;
    public bool IsConnected => true;
    public DeviceCapabilities Capabilities { get; } = new(G213Layout.ZoneCount, false, false, 60);

#pragma warning disable CS0067 // Jamais déconnecté.
    public event EventHandler? Disconnected;
#pragma warning restore CS0067

    public long Commands { get; private set; }

    public RgbColor[] Colors => (RgbColor[])_colors.Clone();

    public void SetZoneColor(int zoneIndex, RgbColor color)
    {
        if (zoneIndex < 0 || zoneIndex >= _colors.Length) throw new ArgumentOutOfRangeException(nameof(zoneIndex));
        _colors[zoneIndex] = color;
        Commands++;
    }

    public void SetAllZones(RgbColor color)
    {
        Array.Fill(_colors, color);
        Commands++;
    }

    public void Dispose() { }
}
