using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GHubClick.Core.Animation;
using GHubClick.Core.Color;
using GHubClick.Core.Composition;
using P = GHubClick.Core.Effects.ParameterDefinition;

namespace GHubClick.Core.Effects;

/// <summary>Bibliothèque de tous les effets disponibles.</summary>
public static class EffectLibrary
{
    public const string SmartRandomId = "smartrandom";
    public const string AnimationId = "animation";

    private static readonly List<EffectDescriptor> _all = Build();
    private static readonly Dictionary<string, EffectDescriptor> _byId = _all.ToDictionary(d => d.Id);

    public static IReadOnlyList<EffectDescriptor> All => _all;

    public static EffectDescriptor? Find(string? id) => id != null && _byId.TryGetValue(id, out var d) ? d : null;

    public static IEnumerable<string> Categories => _all.Select(d => d.Category).Distinct();

    private static List<EffectDescriptor> Build()
    {
        var list = new List<EffectDescriptor>();
        list.AddRange(AmbientEffects.All());
        list.AddRange(DynamicEffects.All());
        list.AddRange(ReactiveEffects.All());
        list.Add(SmartRandom());
        list.Add(AnimationEffect());
        return list;
    }

    /// <summary>Effets autonomes (sans capteur) utilisables par l'animation aléatoire intelligente et en superposition.</summary>
    public static IEnumerable<EffectDescriptor> Standalone =>
        _all.Where(d => d.Inputs == EffectInputs.None && d.Id != SmartRandomId && d.Id != AnimationId);

    // ---------- 30. Animation aléatoire intelligente ----------
    private static EffectDescriptor SmartRandom() => new()
    {
        Id = SmartRandomId,
        Name = "Animation aléatoire intelligente",
        Category = EffectCategories.Custom,
        Description = "Enchaîne automatiquement des effets avec des palettes harmonieuses générées et des fondus enchaînés.",
        Parameters = new[]
        {
            P.Number("intervalle", "Durée de chaque effet", 20, 5, 300, 1, "s"),
            P.Number("transition", "Durée du fondu", 2, 0.2, 10, 0.1, "s"),
            P.Choice("style", "Style", "tous",
                new ParameterChoice("tous", "Tous les effets"),
                new ParameterChoice("calmes", "Effets calmes"),
                new ParameterChoice("dynamiques", "Effets dynamiques")),
        },
        Factory = () => new SmartRandomRenderer(),
    };

    private sealed class SmartRandomRenderer : EffectRenderer
    {
        private sealed class Running
        {
            public required EffectDescriptor Descriptor;
            public required EffectRenderer Renderer;
            public required ParameterValues Values;
            public double Start;
        }

        private Running? _current;
        private Running? _previous;
        private double _switchTime;
        private readonly RgbColor[] _a = new RgbColor[5];
        private readonly RgbColor[] _b = new RgbColor[5];

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            double interval = p.Number("intervalle"), fade = Math.Min(p.Number("transition"), interval * 0.9);
            if (_current is null || ctx.Time - _switchTime >= interval)
            {
                _previous = _current;
                _current = Pick(ctx, p.Choice("style"), _current?.Descriptor.Id);
                _current.Start = ctx.Time;
                _switchTime = ctx.Time;
            }

            double savedTime = ctx.Time;
            ctx.Time = savedTime - _current.Start;
            _current.Renderer.Render(ctx, _current.Values, _a);
            double k = fade <= 0 ? 1 : Math.Clamp((savedTime - _switchTime) / fade, 0, 1);
            if (_previous != null && k < 1)
            {
                ctx.Time = savedTime - _previous.Start;
                _previous.Renderer.Render(ctx, _previous.Values, _b);
                for (int i = 0; i < z.Length; i++) z[i] = RgbColor.Lerp(_b[i], _a[i], k);
            }
            else
            {
                _previous = null;
                for (int i = 0; i < z.Length; i++) z[i] = _a[i];
            }
            ctx.Time = savedTime;
        }

        private static readonly HashSet<string> Calm = new() { "breathing", "aurora", "nebula", "ocean", "lava", "galaxy", "gradient", "wave", "neon", "rainbow" };

        private static Running Pick(EffectContext ctx, string style, string? avoid)
        {
            var pool = Standalone.Where(d => d.Id != "zones" && d.Id != avoid).ToList();
            if (style == "calmes") pool = pool.Where(d => Calm.Contains(d.Id)).ToList();
            else if (style == "dynamiques") pool = pool.Where(d => !Calm.Contains(d.Id)).ToList();
            var d = pool[ctx.Random.Next(pool.Count)];
            var values = HarmoniousParameters(d, ctx.Random);
            return new Running { Descriptor = d, Renderer = d.Factory(), Values = d.CreateValues(values) };
        }
    }

    /// <summary>Génère des paramètres cohérents : palette harmonieuse (analogue, complémentaire ou triadique).</summary>
    public static Dictionary<string, string> HarmoniousParameters(EffectDescriptor d, Random rnd)
    {
        double baseHue = rnd.NextDouble() * 360;
        double[] offsets = rnd.Next(3) switch
        {
            0 => new[] { 0.0, 30, 60, -30 },
            1 => new[] { 0.0, 180, 30, 210 },
            _ => new[] { 0.0, 120, 240, 60 },
        };
        var palette = offsets.Select(o => RgbColor.FromHsv(baseHue + o, 0.85 + rnd.NextDouble() * 0.15, 1)).ToArray();
        int colorIndex = 0;
        var values = d.DefaultValues();
        foreach (var param in d.Parameters)
        {
            switch (param.Kind)
            {
                case ParameterKind.Color:
                    // Les couleurs sombres (fonds) sont conservées pour préserver le contraste.
                    if (RgbColor.TryParseHex(param.Default, out var def) && def.Luminance > 0.2)
                        values[param.Key] = palette[colorIndex++ % palette.Length].ToHex();
                    break;
                case ParameterKind.Gradient:
                    int n = 3 + rnd.Next(2);
                    values[param.Key] = Gradient.FromColors(Enumerable.Range(0, n).Select(i => palette[(i + colorIndex) % palette.Length]).ToArray()).Serialize();
                    colorIndex++;
                    break;
                case ParameterKind.Number when param.Key == "vitesse":
                    values[param.Key] = (0.6 + rnd.NextDouble()).ToString("0.##", CultureInfo.InvariantCulture);
                    break;
                case ParameterKind.Choice when param.Key is "direction" or "origine":
                    values[param.Key] = param.Choices[rnd.Next(param.Choices.Count)].Value;
                    break;
            }
        }
        return values;
    }

    // ---------- Animation personnalisée (créateur d'animations) ----------
    private static EffectDescriptor AnimationEffect() => new()
    {
        Id = AnimationId,
        Name = "Animation personnalisée",
        Category = EffectCategories.Custom,
        Description = "Joue une animation créée dans le Créateur d'animations.",
        Parameters = new[]
        {
            P.AnimationRef("animation", "Animation"),
            P.Number("vitesse", "Vitesse de lecture", 1, 0.1, 5, 0.05, "×"),
        },
        Factory = () => new AnimationEffectRenderer(),
    };

    private sealed class AnimationEffectRenderer : EffectRenderer
    {
        private readonly AnimationPlayer _player = new();

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var anim = ctx.Animations.Find(p.Raw("animation"));
            if (anim is null)
            {
                for (int i = 0; i < z.Length; i++) z[i] = RgbColor.Black;
                return;
            }
            _player.Render(anim, ctx.Time * p.Number("vitesse"), ctx, z);
        }
    }
}

/// <summary>Lecteur d'animation personnalisée : pistes + effets superposés.</summary>
public sealed class AnimationPlayer
{
    private readonly Dictionary<string, (string EffectId, EffectRenderer Renderer, Dictionary<string, string> Src, ParameterValues Values)> _overlays = new();
    private readonly RgbColor[] _buffer = new RgbColor[5];

    public void Reset() => _overlays.Clear();

    /// <summary>Rend l'animation au temps de lecture <paramref name="playTime"/> (s). Retourne vrai si la lecture limitée est terminée.</summary>
    public bool Render(CustomAnimation anim, double playTime, EffectContext ctx, Span<RgbColor> z)
    {
        var (local, finished) = anim.LocalTime(playTime);
        for (int i = 0; i < z.Length && i < anim.Tracks.Count; i++) z[i] = anim.Tracks[i].Evaluate(local);

        double savedTime = ctx.Time;
        foreach (var o in anim.Overlays)
        {
            if (local < o.Start || local > o.End) continue;
            if (o.EffectId == EffectLibrary.AnimationId || o.EffectId == EffectLibrary.SmartRandomId) continue;
            var d = EffectLibrary.Find(o.EffectId);
            if (d is null) continue;
            if (!_overlays.TryGetValue(o.Id, out var slot) || slot.EffectId != o.EffectId || !ReferenceEquals(slot.Src, o.Parameters))
            {
                var renderer = slot.EffectId == o.EffectId && slot.Renderer != null ? slot.Renderer : d.Factory();
                slot = (o.EffectId, renderer, o.Parameters, d.CreateValues(o.Parameters));
                _overlays[o.Id] = slot;
            }
            ctx.Time = local - o.Start;
            Span<RgbColor> buf = _buffer;
            for (int i = 0; i < buf.Length; i++) buf[i] = RgbColor.Black;
            try { slot.Renderer.Render(ctx, slot.Values, buf); }
            catch (Exception) { continue; }
            for (int i = 0; i < z.Length; i++)
                if (o.Zones.Length <= i || o.Zones[i])
                    z[i] = Blending.Blend(z[i], buf[i], o.Blend, o.Opacity);
        }
        ctx.Time = savedTime;
        return finished;
    }
}
