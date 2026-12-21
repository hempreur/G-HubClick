using System;
using System.Collections.Generic;
using System.Globalization;
using GHubClick.Core.Color;

namespace GHubClick.Core.Effects;

public enum ParameterKind
{
    Color,
    Gradient,
    Number,
    Choice,
    Toggle,
    Animation,
}

public sealed record ParameterChoice(string Value, string Label);

/// <summary>Définition d'un paramètre réglable d'un effet.</summary>
public sealed class ParameterDefinition
{
    public required string Key { get; init; }
    public required string Label { get; init; }
    public required ParameterKind Kind { get; init; }
    public required string Default { get; init; }
    public double Min { get; init; }
    public double Max { get; init; } = 1;
    public double Step { get; init; } = 0.01;
    public string Unit { get; init; } = "";
    public IReadOnlyList<ParameterChoice> Choices { get; init; } = Array.Empty<ParameterChoice>();

    public static ParameterDefinition Color(string key, string label, string hex)
        => new() { Key = key, Label = label, Kind = ParameterKind.Color, Default = hex };

    public static ParameterDefinition GradientParam(string key, string label, string gradient)
        => new() { Key = key, Label = label, Kind = ParameterKind.Gradient, Default = gradient };

    public static ParameterDefinition Number(string key, string label, double def, double min, double max, double step = 0.01, string unit = "")
        => new()
        {
            Key = key, Label = label, Kind = ParameterKind.Number,
            Default = def.ToString(CultureInfo.InvariantCulture), Min = min, Max = max, Step = step, Unit = unit,
        };

    public static ParameterDefinition Choice(string key, string label, string def, params ParameterChoice[] choices)
        => new() { Key = key, Label = label, Kind = ParameterKind.Choice, Default = def, Choices = choices };

    public static ParameterDefinition Toggle(string key, string label, bool def)
        => new() { Key = key, Label = label, Kind = ParameterKind.Toggle, Default = def ? "true" : "false" };

    public static ParameterDefinition AnimationRef(string key, string label)
        => new() { Key = key, Label = label, Kind = ParameterKind.Animation, Default = "" };

    /// <summary>Normalise une valeur saisie ; retourne la valeur par défaut si elle est invalide.</summary>
    public string Sanitize(string? value)
    {
        if (value is null) return Default;
        switch (Kind)
        {
            case ParameterKind.Color:
                return RgbColor.TryParseHex(value, out var c) ? c.ToHex() : Default;
            case ParameterKind.Gradient:
                return Core.Color.Gradient.TryParse(value, out var g) ? g.Serialize() : Default;
            case ParameterKind.Number:
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) || double.IsNaN(d))
                    return Default;
                return Math.Clamp(d, Min, Max).ToString(CultureInfo.InvariantCulture);
            case ParameterKind.Choice:
                foreach (var ch in Choices)
                    if (ch.Value == value) return value;
                return Default;
            case ParameterKind.Toggle:
                return value.Equals("true", StringComparison.OrdinalIgnoreCase) ? "true" : "false";
            case ParameterKind.Animation:
                return value;
            default:
                return Default;
        }
    }
}

/// <summary>Accès typé aux valeurs des paramètres d'une instance d'effet.</summary>
public sealed class ParameterValues
{
    private readonly Dictionary<string, ParameterDefinition> _defs = new();
    private readonly Dictionary<string, string> _values = new();
    private readonly Dictionary<string, object> _cache = new();

    public ParameterValues(IEnumerable<ParameterDefinition> definitions, IReadOnlyDictionary<string, string>? values)
    {
        foreach (var d in definitions)
        {
            _defs[d.Key] = d;
            string? raw = null;
            values?.TryGetValue(d.Key, out raw);
            _values[d.Key] = d.Sanitize(raw);
        }
    }

    public string Raw(string key) => _values.TryGetValue(key, out var v) ? v : "";

    public double Number(string key)
    {
        if (_cache.TryGetValue(key, out var o) && o is double cached) return cached;
        double v = double.TryParse(Raw(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;
        _cache[key] = v;
        return v;
    }

    public RgbColor Color(string key)
    {
        if (_cache.TryGetValue(key, out var o) && o is RgbColor cached) return cached;
        var c = RgbColor.TryParseHex(Raw(key), out var parsed) ? parsed : RgbColor.White;
        _cache[key] = c;
        return c;
    }

    public Gradient Gradient(string key)
    {
        if (_cache.TryGetValue(key, out var o) && o is Gradient cached) return cached;
        var g = Core.Color.Gradient.TryParse(Raw(key), out var parsed) ? parsed : Core.Color.Gradient.FromColors(RgbColor.Black, RgbColor.White);
        _cache[key] = g;
        return g;
    }

    public bool Toggle(string key) => Raw(key) == "true";

    public string Choice(string key) => Raw(key);
}
