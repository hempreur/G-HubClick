using System;
using System.Collections.Generic;

namespace RgbFusion.Devices;

/// <summary>Description d'une interface HID présente sur le système.</summary>
public sealed record HidDeviceInfo(
    string Path,
    ushort VendorId,
    ushort ProductId,
    ushort UsagePage,
    ushort Usage,
    int InputReportLength,
    int OutputReportLength,
    int FeatureReportLength,
    string Product)
{
    public override string ToString()
        => $"{Product} — VID {VendorId:X4} PID {ProductId:X4} — page {UsagePage:X4}/{Usage:X4} — rapports E/S/F {InputReportLength}/{OutputReportLength}/{FeatureReportLength}";
}

/// <summary>Canal d'écriture de rapports HID vers une interface.</summary>
public interface IHidTransport : IDisposable
{
    /// <summary>Écrit un rapport complet (le premier octet est l'identifiant de rapport).</summary>
    void Write(byte[] report);
    bool IsOpen { get; }
}

/// <summary>Énumération des interfaces HID et ouverture d'un canal.</summary>
public interface IHidEnumerator
{
    bool IsSupported { get; }
    IReadOnlyList<HidDeviceInfo> Enumerate(ushort? vendorId = null);
    IHidTransport Open(HidDeviceInfo device);
}

/// <summary>Énumérateur vide utilisé hors de Windows.</summary>
public sealed class UnsupportedHidEnumerator : IHidEnumerator
{
    public bool IsSupported => false;
    public IReadOnlyList<HidDeviceInfo> Enumerate(ushort? vendorId = null) => Array.Empty<HidDeviceInfo>();
    public IHidTransport Open(HidDeviceInfo device) => throw new PlatformNotSupportedException("HID disponible uniquement sous Windows.");
}
