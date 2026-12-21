using System;
using System.Collections.Generic;
using System.Linq;

namespace GHubClick.Core.Layout;

/// <summary>
/// Touche physique du Logitech G213 Prodigy (disposition AZERTY française, norme ISO).
/// Les coordonnées sont exprimées en unités de touche (1 = largeur d'une touche standard).
/// </summary>
/// <param name="Label">Libellé imprimé sur la touche.</param>
/// <param name="Id">Identifiant physique : code de balayage (scan code set 1), +0xE000 si étendu, ou identifiant spécial.</param>
/// <param name="Zone">Zone RGB physique (1 à 5).</param>
public sealed record KeyDefinition(string Label, double X, double Y, double Width, double Height, int Id, int Zone);

/// <summary>
/// Disposition du G213. Le G213 possède exactement cinq zones d'éclairage :
/// zones 1 à 3 = bloc alphanumérique (gauche, centre, droite), zone 4 = bloc de navigation et flèches,
/// zone 5 = pavé numérique. L'éclairage individuel des touches n'existe pas sur ce modèle.
/// </summary>
public static class G213Layout
{
    public const int ZoneCount = 5;
    public const double TotalWidth = 22.5;
    public const double TotalHeight = 6.25;

    /// <summary>Identifiant spécial de la touche Pause (code de balayage ambigu).</summary>
    public const int PauseId = 0x10013;
    /// <summary>Identifiant spécial de la touche Verr. num.</summary>
    public const int NumLockId = 0x10090;

    public static readonly string[] ZoneNames =
    {
        "Zone 1 — Bloc gauche",
        "Zone 2 — Bloc central",
        "Zone 3 — Bloc droit",
        "Zone 4 — Navigation et flèches",
        "Zone 5 — Pavé numérique",
    };

    public static IReadOnlyList<KeyDefinition> Keys { get; } = Build();

    private static readonly Dictionary<int, int> ZoneById = Keys.ToDictionary(k => k.Id, k => k.Zone);

    /// <summary>Position horizontale normalisée (0..1) du centre de chaque zone, utilisée par les effets.</summary>
    public static IReadOnlyList<double> ZoneCenters { get; } = ComputeCenters();

    private static double[] ComputeCenters()
    {
        var result = new double[ZoneCount];
        for (int z = 1; z <= ZoneCount; z++)
        {
            var keys = Keys.Where(k => k.Zone == z).ToList();
            double weighted = keys.Sum(k => (k.X + k.Width / 2) * k.Width);
            double total = keys.Sum(k => k.Width);
            result[z - 1] = weighted / total / TotalWidth;
        }
        return result;
    }

    /// <summary>Calcule l'identifiant physique à partir des informations d'un crochet clavier bas niveau.</summary>
    public static int KeyIdFromHook(int scanCode, bool extended, int virtualKey)
    {
        if (virtualKey == 0x13) return PauseId;
        if (virtualKey == 0x90) return NumLockId;
        return (scanCode & 0xFF) | (extended ? 0xE000 : 0);
    }

    /// <summary>Retourne la zone (1..5) correspondant à une touche, ou 0 si inconnue.</summary>
    public static int ZoneForKeyId(int id)
    {
        if (ZoneById.TryGetValue(id, out var zone)) return zone;
        // Certains pilotes signalent Maj droite comme étendue.
        if ((id & 0xE000) == 0xE000 && ZoneById.TryGetValue(id & 0xFF, out zone)) return zone;
        return 0;
    }

    private static List<KeyDefinition> Build()
    {
        var keys = new List<KeyDefinition>();

        int MainZone(double x, double w)
        {
            double c = x + w / 2;
            if (c < 5.0) return 1;
            if (c < 10.0) return 2;
            return 3;
        }

        void Main(string label, double x, double y, int id, double w = 1, double h = 1)
            => keys.Add(new KeyDefinition(label, x, y, w, h, id, MainZone(x, w)));
        void Nav(string label, double x, double y, int id, double w = 1, double h = 1)
            => keys.Add(new KeyDefinition(label, x, y, w, h, id, 4));
        void Pad(string label, double x, double y, int id, double w = 1, double h = 1)
            => keys.Add(new KeyDefinition(label, x, y, w, h, id, 5));

        // Rangée des fonctions
        Main("Échap", 0, 0, 0x01);
        string[] f = { "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" };
        int[] fIds = { 0x3B, 0x3C, 0x3D, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x43, 0x44, 0x57, 0x58 };
        double[] fX = { 2, 3, 4, 5, 6.5, 7.5, 8.5, 9.5, 11, 12, 13, 14 };
        for (int i = 0; i < 12; i++) Main(f[i], fX[i], 0, fIds[i]);

        // Rangée 1
        const double r1 = 1.25;
        string[] row1 = { "²", "&", "é", "\"", "'", "(", "-", "è", "_", "ç", "à", ")", "=" };
        int[] row1Ids = { 0x29, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D };
        for (int i = 0; i < row1.Length; i++) Main(row1[i], i, r1, row1Ids[i]);
        Main("⟵", 13, r1, 0x0E, 2);

        // Rangée 2
        const double r2 = 2.25;
        Main("Tab", 0, r2, 0x0F, 1.5);
        string[] row2 = { "A", "Z", "E", "R", "T", "Y", "U", "I", "O", "P", "^", "$" };
        for (int i = 0; i < row2.Length; i++) Main(row2[i], 1.5 + i, r2, 0x10 + i);
        Main("Entrée", 13.75, r2, 0x1C, 1.25, 2);

        // Rangée 3
        const double r3 = 3.25;
        Main("Verr. maj", 0, r3, 0x3A, 1.75);
        string[] row3 = { "Q", "S", "D", "F", "G", "H", "J", "K", "L", "M", "ù", "*" };
        int[] row3Ids = { 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2B };
        for (int i = 0; i < row3.Length; i++) Main(row3[i], 1.75 + i, r3, row3Ids[i]);

        // Rangée 4
        const double r4 = 4.25;
        Main("Maj", 0, r4, 0x2A, 1.25);
        Main("<", 1.25, r4, 0x56);
        string[] row4 = { "W", "X", "C", "V", "B", "N", ",", ";", ":", "!" };
        for (int i = 0; i < row4.Length; i++) Main(row4[i], 2.25 + i, r4, 0x2C + i);
        Main("Maj", 12.25, r4, 0x36, 2.75);

        // Rangée 5
        const double r5 = 5.25;
        Main("Ctrl", 0, r5, 0x1D, 1.25);
        Main("Win", 1.25, r5, 0xE05B, 1.25);
        Main("Alt", 2.5, r5, 0x38, 1.25);
        Main("Espace", 3.75, r5, 0x39, 6.25);
        Main("Alt Gr", 10, r5, 0xE038, 1.25);
        Main("Win", 11.25, r5, 0xE05C, 1.25);
        Main("Menu", 12.5, r5, 0xE05D, 1.25);
        Main("Ctrl", 13.75, r5, 0xE01D, 1.25);

        // Bloc navigation (zone 4)
        Nav("Impr", 15.25, 0, 0xE037);
        Nav("Défil", 16.25, 0, 0x46);
        Nav("Pause", 17.25, 0, PauseId);
        Nav("Inser", 15.25, r1, 0xE052);
        Nav("Orig", 16.25, r1, 0xE047);
        Nav("Pg↑", 17.25, r1, 0xE049);
        Nav("Suppr", 15.25, r2, 0xE053);
        Nav("Fin", 16.25, r2, 0xE04F);
        Nav("Pg↓", 17.25, r2, 0xE051);
        Nav("↑", 16.25, r4, 0xE048);
        Nav("←", 15.25, r5, 0xE04B);
        Nav("↓", 16.25, r5, 0xE050);
        Nav("→", 17.25, r5, 0xE04D);

        // Pavé numérique (zone 5)
        Pad("Verr num", 18.5, r1, NumLockId);
        Pad("/", 19.5, r1, 0xE035);
        Pad("*", 20.5, r1, 0x37);
        Pad("-", 21.5, r1, 0x4A);
        Pad("7", 18.5, r2, 0x47);
        Pad("8", 19.5, r2, 0x48);
        Pad("9", 20.5, r2, 0x49);
        Pad("+", 21.5, r2, 0x4E, 1, 2);
        Pad("4", 18.5, r3, 0x4B);
        Pad("5", 19.5, r3, 0x4C);
        Pad("6", 20.5, r3, 0x4D);
        Pad("1", 18.5, r4, 0x4F);
        Pad("2", 19.5, r4, 0x50);
        Pad("3", 20.5, r4, 0x51);
        Pad("Entrée", 21.5, r4, 0xE01C, 1, 2);
        Pad("0", 18.5, r5, 0x52, 2);
        Pad(".", 20.5, r5, 0x53);

        return keys;
    }

    /// <summary>Vérifie qu'un index de zone (0..4) est valide pour le G213.</summary>
    public static bool IsValidZoneIndex(int index) => index >= 0 && index < ZoneCount;

    public static int KeyCount => Keys.Count;

    public static IEnumerable<KeyDefinition> KeysInZone(int zone)
    {
        if (zone < 1 || zone > ZoneCount) throw new ArgumentOutOfRangeException(nameof(zone));
        return Keys.Where(k => k.Zone == zone);
    }
}
