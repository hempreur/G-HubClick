using System;

namespace GHubClick.Core.Color;

/// <summary>
/// Calibrage des LED du clavier : courbe gamma et balance des blancs par canal.
/// N'est appliqué qu'aux couleurs envoyées au clavier physique (l'aperçu à l'écran reste fidèle aux couleurs choisies).
/// </summary>
public sealed class ColorCalibration
{
    public const double MinGamma = 1.0, MaxGamma = 3.0, MinGain = 0.3, MaxGain = 1.0;

    public bool Enabled { get; set; } = true;
    /// <summary>1 = linéaire (aucune correction). Plus la valeur est haute, plus les tons intermédiaires sont assombris.</summary>
    public double Gamma { get; set; } = 1.0;
    public double RedGain { get; set; } = 1.0;
    public double GreenGain { get; set; } = 1.0;
    public double BlueGain { get; set; } = 1.0;

    public static ColorCalibration Neutral() => new();

    /// <summary>Point de départ pour le G213 (LED bleues dominantes, tons moyens trop clairs), à affiner à l'œil.</summary>
    public static ColorCalibration G213Starting() => new() { Gamma = 1.8, RedGain = 1.0, GreenGain = 0.85, BlueGain = 0.7 };

    public ColorCalibration Clone() => (ColorCalibration)MemberwiseClone();

    public void Normalize()
    {
        Gamma = Clean(Gamma, MinGamma, MaxGamma, 1);
        RedGain = Clean(RedGain, MinGain, MaxGain, 1);
        GreenGain = Clean(GreenGain, MinGain, MaxGain, 1);
        BlueGain = Clean(BlueGain, MinGain, MaxGain, 1);
    }

    private static double Clean(double v, double min, double max, double def)
        => double.IsNaN(v) || double.IsInfinity(v) ? def : Math.Clamp(v, min, max);

    public bool IsNeutral => !Enabled || (Math.Abs(Gamma - 1) < 1e-6 && RedGain >= 1 && GreenGain >= 1 && BlueGain >= 1);

    public ColorLut BuildLut()
    {
        var c = Clone();
        c.Normalize();
        if (c.IsNeutral) return ColorLut.Identity;
        return new ColorLut(Table(c.Gamma, c.RedGain), Table(c.Gamma, c.GreenGain), Table(c.Gamma, c.BlueGain));
    }

    private static byte[] Table(double gamma, double gain)
    {
        var t = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            double v = Math.Pow(i / 255.0, gamma) * gain;
            int b = (int)Math.Round(v * 255);
            // Une valeur non nulle ne doit jamais devenir nulle (sinon les couleurs très sombres disparaîtraient).
            if (i > 0 && b == 0) b = 1;
            t[i] = (byte)Math.Clamp(b, 0, 255);
        }
        return t;
    }
}

/// <summary>Table de correspondance précalculée (aucun calcul flottant par image).</summary>
public sealed class ColorLut
{
    private readonly byte[] _r, _g, _b;

    public ColorLut(byte[] r, byte[] g, byte[] b)
    {
        if (r.Length != 256 || g.Length != 256 || b.Length != 256) throw new ArgumentException("Tables de 256 entrées attendues.");
        _r = r;
        _g = g;
        _b = b;
    }

    public static ColorLut Identity { get; } = CreateIdentity();

    private static ColorLut CreateIdentity()
    {
        var t = new byte[256];
        for (int i = 0; i < 256; i++) t[i] = (byte)i;
        return new ColorLut(t, t, t);
    }

    public bool IsIdentity => ReferenceEquals(this, Identity);

    public RgbColor Apply(RgbColor c) => new(_r[c.R], _g[c.G], _b[c.B]);
}
