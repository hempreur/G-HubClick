using System;
using RgbFusion.Core.Color;

namespace RgbFusion.Core.Screen;

/// <summary>Analyse locale d'une vignette d'écran (couleur dominante, régions, bandes noires).</summary>
public static class ScreenAnalyzer
{
    private const double BlackRowLuminance = 0.06;

    /// <summary>Détecte les bandes noires horizontales (format cinéma). Retourne les lignes utiles [top, bottom).</summary>
    public static (int Top, int Bottom) DetectLetterbox(ScreenSnapshot s)
    {
        if (s.Width == 0 || s.Height == 0) return (0, 0);
        int top = 0, bottom = s.Height;
        while (top < s.Height / 3 && RowLuminance(s, top) < BlackRowLuminance) top++;
        while (bottom > s.Height * 2 / 3 && RowLuminance(s, bottom - 1) < BlackRowLuminance) bottom--;
        if (bottom <= top) return (0, s.Height);
        return (top, bottom);
    }

    private static double RowLuminance(ScreenSnapshot s, int y)
    {
        double sum = 0;
        int o = y * s.Width * 3;
        for (int x = 0; x < s.Width; x++, o += 3)
            sum += 0.2126 * s.Rgb[o] + 0.7152 * s.Rgb[o + 1] + 0.0722 * s.Rgb[o + 2];
        return sum / (s.Width * 255.0);
    }

    /// <summary>Couleur moyenne pondérée de chacune des <paramref name="count"/> bandes verticales (gauche → droite).</summary>
    public static RgbColor[] Regions(ScreenSnapshot s, int count, bool cropLetterbox)
    {
        var result = new RgbColor[count];
        if (s.Width == 0 || s.Height == 0) return result;
        var (top, bottom) = cropLetterbox ? DetectLetterbox(s) : (0, s.Height);
        for (int r = 0; r < count; r++)
        {
            // Un pixel x appartient à la région floor(x * count / largeur).
            int x0 = (r * s.Width + count - 1) / count;
            int x1 = Math.Max(x0 + 1, ((r + 1) * s.Width + count - 1) / count);
            result[r] = WeightedAverage(s, x0, Math.Min(x1, s.Width), top, bottom);
        }
        return result;
    }

    private static RgbColor WeightedAverage(ScreenSnapshot s, int x0, int x1, int y0, int y1)
    {
        double r = 0, g = 0, b = 0, w = 0;
        for (int y = y0; y < y1; y++)
        {
            int o = (y * s.Width + x0) * 3;
            for (int x = x0; x < x1; x++, o += 3)
            {
                byte pr = s.Rgb[o], pg = s.Rgb[o + 1], pb = s.Rgb[o + 2];
                int max = Math.Max(pr, Math.Max(pg, pb));
                int min = Math.Min(pr, Math.Min(pg, pb));
                double sat = max == 0 ? 0 : (max - min) / (double)max;
                double weight = 0.15 + sat * (max / 255.0) * 2;
                r += pr * weight; g += pg * weight; b += pb * weight; w += weight;
            }
        }
        if (w <= 0) return RgbColor.Black;
        return new RgbColor((byte)Math.Round(r / w), (byte)Math.Round(g / w), (byte)Math.Round(b / w));
    }

    /// <summary>Couleur dominante par histogramme des teintes pondéré par la saturation et la luminosité.</summary>
    public static RgbColor Dominant(ScreenSnapshot s, bool cropLetterbox)
    {
        if (s.Width == 0 || s.Height == 0) return RgbColor.Black;
        var (top, bottom) = cropLetterbox ? DetectLetterbox(s) : (0, s.Height);
        const int bins = 24;
        var weight = new double[bins];
        var sumR = new double[bins];
        var sumG = new double[bins];
        var sumB = new double[bins];
        double neutralWeight = 0, nr = 0, ng = 0, nb = 0;

        for (int y = top; y < bottom; y++)
        {
            int o = y * s.Width * 3;
            for (int x = 0; x < s.Width; x++, o += 3)
            {
                var c = new RgbColor(s.Rgb[o], s.Rgb[o + 1], s.Rgb[o + 2]);
                var hsv = c.ToHsv();
                if (hsv.S < 0.18 || hsv.V < 0.12)
                {
                    double nw = 0.25 * hsv.V;
                    neutralWeight += nw; nr += c.R * nw; ng += c.G * nw; nb += c.B * nw;
                    continue;
                }
                int bin = (int)(hsv.H / 360.0 * bins) % bins;
                double wgt = hsv.S * hsv.V;
                weight[bin] += wgt;
                sumR[bin] += c.R * wgt; sumG[bin] += c.G * wgt; sumB[bin] += c.B * wgt;
            }
        }

        int best = -1;
        double bestScore = 0;
        for (int i = 0; i < bins; i++)
        {
            double score = weight[i] + 0.5 * (weight[(i + 1) % bins] + weight[(i + bins - 1) % bins]);
            if (score > bestScore) { bestScore = score; best = i; }
        }

        if (best < 0 || bestScore < neutralWeight * 0.5)
        {
            if (neutralWeight <= 0) return RgbColor.Black;
            return new RgbColor((byte)(nr / neutralWeight), (byte)(ng / neutralWeight), (byte)(nb / neutralWeight));
        }

        double tw = 0, tr = 0, tg = 0, tb = 0;
        for (int k = -1; k <= 1; k++)
        {
            int i = (best + k + bins) % bins;
            tw += weight[i]; tr += sumR[i]; tg += sumG[i]; tb += sumB[i];
        }
        return new RgbColor((byte)Math.Round(tr / tw), (byte)Math.Round(tg / tw), (byte)Math.Round(tb / tw));
    }

    /// <summary>Corrige la saturation (facteur 1 = inchangé).</summary>
    public static RgbColor AdjustSaturation(RgbColor c, double factor)
    {
        var hsv = c.ToHsv();
        return RgbColor.FromHsv(hsv.H, Math.Clamp(hsv.S * factor, 0, 1), hsv.V);
    }
}
