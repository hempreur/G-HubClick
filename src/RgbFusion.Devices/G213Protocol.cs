using System;
using RgbFusion.Core.Color;

namespace RgbFusion.Devices;

/// <summary>
/// Protocole d'éclairage du Logitech G213 Prodigy (VID 046D, PID C336).
/// Commandes de 20 octets envoyées sous forme de rapport HID « long » (identifiant 0x11) sur l'interface 1,
/// telles que documentées par les projets libres G213Colors et g810-led. Aucune commande ne touche au firmware.
/// </summary>
public static class G213Protocol
{
    public const ushort VendorId = 0x046D;
    public const ushort ProductId = 0xC336;
    public const int ReportLength = 20;
    public const byte LongReportId = 0x11;
    public const int ZoneCount = 5;
    public const int MinEffectPeriodMs = 32;
    public const int MaxEffectPeriodMs = 65535;

    private static byte[] Header(byte zone, byte mode)
    {
        var b = new byte[ReportLength];
        b[0] = LongReportId;
        b[1] = 0xFF;
        b[2] = 0x0C;
        b[3] = 0x3A;
        b[4] = zone;
        b[5] = mode;
        return b;
    }

    /// <summary>Couleur fixe d'une zone. <paramref name="zone"/> : 1..5, ou 0 pour tout le clavier.</summary>
    public static byte[] StaticColor(int zone, RgbColor color)
    {
        if (zone < 0 || zone > ZoneCount) throw new ArgumentOutOfRangeException(nameof(zone), "Le G213 possède 5 zones (1 à 5), 0 = toutes.");
        var b = Header((byte)zone, 0x01);
        b[6] = color.R;
        b[7] = color.G;
        b[8] = color.B;
        b[9] = 0x02;
        return b;
    }

    /// <summary>Effet matériel « respiration » sur tout le clavier.</summary>
    public static byte[] Breathing(RgbColor color, int periodMs, byte brightness = 100)
    {
        periodMs = Math.Clamp(periodMs, MinEffectPeriodMs, MaxEffectPeriodMs);
        var b = Header(0x00, 0x02);
        b[6] = color.R;
        b[7] = color.G;
        b[8] = color.B;
        b[9] = (byte)(periodMs >> 8);
        b[10] = (byte)periodMs;
        b[11] = 0x00;
        b[12] = Math.Min(brightness, (byte)100);
        return b;
    }

    /// <summary>Effet matériel « cycle de couleurs » sur tout le clavier.</summary>
    public static byte[] ColorCycle(int periodMs, byte brightness = 100)
    {
        periodMs = Math.Clamp(periodMs, MinEffectPeriodMs, MaxEffectPeriodMs);
        var b = Header(0x00, 0x03);
        b[6] = 0xFF;
        b[7] = 0xFF;
        b[8] = 0xFF;
        b[9] = 0x00;
        b[10] = 0x00;
        b[11] = (byte)(periodMs >> 8);
        b[12] = (byte)periodMs;
        b[13] = Math.Min(brightness, (byte)100);
        return b;
    }

    /// <summary>Indique si une interface HID est celle qui accepte les commandes d'éclairage du G213.</summary>
    public static bool IsLightingInterface(HidDeviceInfo d)
        => d.VendorId == VendorId && d.ProductId == ProductId && d.OutputReportLength == ReportLength;
}
