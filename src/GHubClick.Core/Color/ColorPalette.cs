using System.Collections.Generic;

namespace GHubClick.Core.Color;

/// <summary>Palette de couleurs favorite enregistrée par l'utilisateur.</summary>
public sealed class ColorPalette
{
    public string Name { get; set; } = "Palette";
    public List<string> Colors { get; set; } = new();

    public static List<ColorPalette> CreateDefaults() => new()
    {
        new ColorPalette { Name = "Néon", Colors = new() { "#00E5FF", "#7C4DFF", "#2962FF", "#FF00E5", "#00FF9D" } },
        new ColorPalette { Name = "Feu", Colors = new() { "#FF1E00", "#FF6A00", "#FFB300", "#FFE066", "#8B0000" } },
        new ColorPalette { Name = "Océan", Colors = new() { "#001F54", "#034078", "#1282A2", "#00B4D8", "#90E0EF" } },
        new ColorPalette { Name = "Forêt", Colors = new() { "#0B3D0B", "#1E7B1E", "#3FB23F", "#A7E36B", "#E0FFB3" } },
    };
}
