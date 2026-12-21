using System;
using GHubClick.Core.Color;

namespace GHubClick.Core.Engine;

/// <summary>Capacités réelles d'un périphérique, vérifiées avant tout envoi de commande.</summary>
public sealed record DeviceCapabilities(
    int ZoneCount,
    bool PerKeyLighting,
    bool HardwareEffects,
    int MaxUpdatesPerSecond);

/// <summary>Erreur de communication avec un périphérique.</summary>
public sealed class DeviceCommunicationException : Exception
{
    public DeviceCommunicationException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>Périphérique RGB contrôlable par zones.</summary>
public interface IRgbDevice : IDisposable
{
    string Name { get; }
    /// <summary>Identifiant unique (chemin du périphérique ou « simulation »).</summary>
    string Identifier { get; }
    bool IsSimulated { get; }
    bool IsConnected { get; }
    DeviceCapabilities Capabilities { get; }

    /// <summary>Définit la couleur d'une zone (index 0..ZoneCount-1).</summary>
    void SetZoneColor(int zoneIndex, RgbColor color);

    /// <summary>Définit la même couleur sur toutes les zones en une seule commande si le matériel le permet.</summary>
    void SetAllZones(RgbColor color);

    event EventHandler? Disconnected;
}
