using System;

namespace GHubClick.Core.Screen;

/// <summary>
/// Vignette très réduite de l'écran (par exemple 64×36) au format RGB 8 bits.
/// Elle n'existe qu'en mémoire le temps de l'analyse ; elle n'est jamais enregistrée ni transmise.
/// </summary>
public sealed class ScreenSnapshot
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Rgb { get; }
    public long Sequence { get; }
    public bool IsActive { get; }

    public ScreenSnapshot(int width, int height, byte[] rgb, long sequence, bool isActive = true)
    {
        if (width < 0 || height < 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (rgb.Length < width * height * 3) throw new ArgumentException("Tampon trop petit.", nameof(rgb));
        Width = width;
        Height = height;
        Rgb = rgb;
        Sequence = sequence;
        IsActive = isActive;
    }

    public static ScreenSnapshot Empty { get; } = new(0, 0, Array.Empty<byte>(), 0, false);
}
