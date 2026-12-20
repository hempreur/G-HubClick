using System;
using System.Collections.Generic;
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

    // ------------------------------------------------------------------ Expérimental
    // Commandes utilisées uniquement par l'outil de diagnostic « adressage fin ». Elles écrivent des couleurs
    // (jamais le firmware) et servent à vérifier si le clavier accepte un découpage plus fin que 5 zones.

    /// <summary>Taille du rapport HID « très long » (0x12) utilisé par les claviers Logitech à éclairage par touche.</summary>
    public const int PerKeyReportLength = 64;

    /// <summary>Couleur fixe envoyée à un index de zone quelconque (au-delà de 5), pour sonder d'éventuelles zones cachées.</summary>
    public static byte[] ProbeZone(byte zoneIndex, RgbColor color)
    {
        var b = Header(zoneIndex, 0x01);
        b[6] = color.R;
        b[7] = color.G;
        b[8] = color.B;
        b[9] = 0x02;
        return b;
    }

    /// <summary>
    /// Trame « par touche » au format des G410/G810 (rapport 0x12) : jusqu'à 14 touches (code HID + R, G, B).
    /// Le G213 n'est pas documenté comme compatible : la trame sert uniquement à le vérifier.
    /// </summary>
    public static byte[] PerKeyFrame(IReadOnlyList<(byte HidUsage, RgbColor Color)> keys)
    {
        if (keys.Count > 14) throw new ArgumentOutOfRangeException(nameof(keys), "14 touches maximum par trame.");
        var b = new byte[PerKeyReportLength];
        b[0] = 0x12; b[1] = 0xFF; b[2] = 0x0C; b[3] = 0x3A;
        b[4] = 0x00; b[5] = 0x01; b[6] = 0x00; b[7] = 0x0E;
        for (int i = 0; i < keys.Count; i++)
        {
            int o = 8 + i * 4;
            b[o] = keys[i].HidUsage;
            b[o + 1] = keys[i].Color.R;
            b[o + 2] = keys[i].Color.G;
            b[o + 3] = keys[i].Color.B;
        }
        return b;
    }

    /// <summary>Validation (« commit ») des trames par touche, au format G410/G810.</summary>
    public static byte[] PerKeyCommit()
    {
        var b = new byte[ReportLength];
        b[0] = LongReportId; b[1] = 0xFF; b[2] = 0x0C; b[3] = 0x5A;
        return b;
    }

    /// <summary>Indique si une interface HID est celle qui accepte les commandes d'éclairage du G213.</summary>
    public static bool IsLightingInterface(HidDeviceInfo d)
        => d.VendorId == VendorId && d.ProductId == ProductId && d.OutputReportLength == ReportLength;
}
