using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using GHubClick.Core.Composition;

namespace GHubClick.Core.Profiles;

/// <summary>Profil d'éclairage local.</summary>
public sealed class Profile
{
    public const int FormatVersion = 1;

    public int Version { get; set; } = FormatVersion;
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Nouveau profil";
    public bool IsFavorite { get; set; }
    public LightingSetup Lighting { get; set; } = new();
    /// <summary>Exécutables associés (ex. « valorant.exe ») déclenchant le changement automatique.</summary>
    public List<string> Applications { get; set; } = new();
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;

    public Profile Clone() => new()
    {
        Version = Version,
        Id = Id,
        Name = Name,
        IsFavorite = IsFavorite,
        Lighting = Lighting.Clone(),
        Applications = new List<string>(Applications),
        CreatedUtc = CreatedUtc,
        ModifiedUtc = ModifiedUtc,
    };

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(Id)) Id = Guid.NewGuid().ToString("N");
        if (string.IsNullOrWhiteSpace(Name)) Name = "Profil sans nom";
        Lighting ??= new LightingSetup();
        Lighting.Normalize();
        Applications = (Applications ?? new List<string>())
            .Select(NormalizeExecutable)
            .Where(a => a.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Normalise un nom d'exécutable : sans chemin, en minuscules, avec l'extension .exe.</summary>
    public static string NormalizeExecutable(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var n = name.Trim().Replace('/', '\\');
        int slash = n.LastIndexOf('\\');
        if (slash >= 0) n = n[(slash + 1)..];
        n = n.ToLowerInvariant();
        if (n.Length > 0 && !n.EndsWith(".exe", StringComparison.Ordinal)) n += ".exe";
        return n;
    }
}

/// <summary>Plage horaire déclenchant un profil.</summary>
public sealed class ScheduleEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public bool Enabled { get; set; } = true;
    public string ProfileId { get; set; } = "";
    public List<DayOfWeek> Days { get; set; } = new()
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    };
    /// <summary>Heure de début « HH:mm ».</summary>
    public string Start { get; set; } = "20:00";
    /// <summary>Heure de fin « HH:mm » (peut être inférieure au début : plage nocturne).</summary>
    public string End { get; set; } = "23:00";

    [JsonIgnore]
    public TimeSpan StartTime => ParseTime(Start);
    [JsonIgnore]
    public TimeSpan EndTime => ParseTime(End);

    public static bool TryParseTime(string? text, out TimeSpan time)
    {
        time = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Trim().Split(':');
        if (parts.Length != 2) return false;
        if (!int.TryParse(parts[0], out int h) || !int.TryParse(parts[1], out int m)) return false;
        if (h < 0 || h > 23 || m < 0 || m > 59) return false;
        time = new TimeSpan(h, m, 0);
        return true;
    }

    private static TimeSpan ParseTime(string text) => TryParseTime(text, out var t) ? t : TimeSpan.Zero;

    /// <summary>Indique si la plage est active à l'instant donné (gère les plages qui passent minuit).</summary>
    public bool IsActive(DateTime local)
    {
        if (!Enabled) return false;
        var start = StartTime;
        var end = EndTime;
        var tod = local.TimeOfDay;
        if (start == end) return Days.Contains(local.DayOfWeek);
        if (start < end) return Days.Contains(local.DayOfWeek) && tod >= start && tod < end;
        // Plage nocturne : la partie après minuit appartient au jour de début.
        if (tod >= start) return Days.Contains(local.DayOfWeek);
        if (tod < end) return Days.Contains(local.AddDays(-1).DayOfWeek);
        return false;
    }
}
