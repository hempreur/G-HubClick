using System;
using System.Collections.Generic;
using GHubClick.Core.Color;
using static GHubClick.Core.Effects.EffectMath;
using P = GHubClick.Core.Effects.ParameterDefinition;

namespace GHubClick.Core.Effects;

/// <summary>Effets de base, d'ambiance et cosmiques.</summary>
internal static class AmbientEffects
{
    public static IEnumerable<EffectDescriptor> All()
    {
        yield return Zones();
        yield return CustomGradient();
        yield return Rainbow();
        yield return Wave();
        yield return Breathing();
        yield return Flames();
        yield return Lava();
        yield return Ocean();
        yield return Aurora();
        yield return Galaxy();
        yield return Nebula();
        yield return Neon();
        yield return FireAndIce();
    }

    public static EffectDescriptor Zones() => new()
    {
        Id = "zones",
        Name = "Couleurs par zone",
        Category = EffectCategories.Base,
        Description = "Une couleur fixe différente pour chacune des cinq zones physiques.",
        Parameters = new[]
        {
            P.Color("zone1", "Zone 1 — Bloc gauche", "#00E5FF"),
            P.Color("zone2", "Zone 2 — Bloc central", "#2979FF"),
            P.Color("zone3", "Zone 3 — Bloc droit", "#7C4DFF"),
            P.Color("zone4", "Zone 4 — Navigation", "#D500F9"),
            P.Color("zone5", "Zone 5 — Pavé numérique", "#FF00A0"),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            for (int i = 0; i < z.Length; i++) z[i] = p.Color("zone" + (i + 1));
        }),
    };

    public static EffectDescriptor CustomGradient() => new()
    {
        Id = "gradient",
        Name = "Dégradé personnalisé",
        Category = EffectCategories.Base,
        Description = "Répartit un dégradé personnalisé sur les cinq zones, fixe ou défilant.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Dégradé", "0:#00E5FF;0.5:#2962FF;1:#D500F9"),
            P.Number("vitesse", "Vitesse de défilement (0 = fixe)", 0, 0, 5, 0.05, "×"),
            DirectionParam(),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            var g = p.Gradient("degrade");
            double speed = p.Number("vitesse");
            string dir = p.Choice("direction");
            for (int i = 0; i < z.Length; i++)
            {
                double pos = Position(ctx, i, dir);
                z[i] = speed <= 0 ? g.Evaluate(pos) : g.EvaluateCyclic(pos - ctx.Time * speed * 0.2);
            }
        }),
    };

    public static EffectDescriptor Rainbow() => new()
    {
        Id = "rainbow",
        Name = "Arc-en-ciel dynamique",
        Category = EffectCategories.Dynamic,
        Description = "Toutes les teintes défilent à travers les zones.",
        Parameters = new[]
        {
            SpeedParam(),
            DirectionParam(),
            P.Number("etalement", "Étalement des teintes", 0.6, 0, 1),
            P.Number("saturation", "Saturation", 1, 0, 1),
            IntensityParam(),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            double speed = p.Number("vitesse"), spread = p.Number("etalement"), sat = p.Number("saturation"), inten = p.Number("intensite");
            string dir = p.Choice("direction");
            for (int i = 0; i < z.Length; i++)
            {
                double pos = Position(ctx, i, dir);
                double hue = 360 * (spread * pos - ctx.Time * speed * 0.25);
                z[i] = RgbColor.FromHsv(hue, sat, inten);
            }
        }),
    };

    public static EffectDescriptor Wave() => new()
    {
        Id = "wave",
        Name = "Vague multicolore",
        Category = EffectCategories.Dynamic,
        Description = "Une vague de couleurs issue d'un dégradé traverse le clavier.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Couleurs de la vague", "0:#00E5FF;0.5:#7C4DFF;1:#FF00E5"),
            SpeedParam(),
            DirectionParam(),
            P.Number("longueur", "Longueur d'onde", 1, 0.2, 3, 0.05),
            IntensityParam(),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            var g = p.Gradient("degrade");
            double speed = p.Number("vitesse"), len = p.Number("longueur"), inten = p.Number("intensite");
            string dir = p.Choice("direction");
            for (int i = 0; i < z.Length; i++)
            {
                double pos = Position(ctx, i, dir);
                z[i] = g.EvaluateCyclic(pos / len - ctx.Time * speed * 0.3).Scale(inten);
            }
        }),
    };

    public static EffectDescriptor Breathing() => new()
    {
        Id = "breathing",
        Name = "Respiration lumineuse",
        Category = EffectCategories.Ambient,
        Description = "La lumière s'intensifie et s'estompe doucement, avec alternance de couleurs facultative.",
        Parameters = new[]
        {
            P.Color("couleur1", "Couleur principale", "#00E5FF"),
            P.Color("couleur2", "Couleur secondaire", "#7C4DFF"),
            P.Toggle("alterner", "Alterner les deux couleurs", true),
            SpeedParam(),
            P.Number("minimum", "Luminosité minimale", 0.05, 0, 0.9),
            P.Toggle("decale", "Décaler les zones (vague respirante)", false),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            var a = p.Color("couleur1");
            var b = p.Color("couleur2");
            bool alt = p.Toggle("alterner"), shifted = p.Toggle("decale");
            double speed = p.Number("vitesse"), min = p.Number("minimum");
            for (int i = 0; i < z.Length; i++)
            {
                double phase = ctx.Time * speed / 4.0 - (shifted ? ctx.ZoneCenters[i] * 0.6 : 0);
                double f = Frac(phase);
                double curve = 0.5 - 0.5 * Math.Cos(2 * Math.PI * f);
                curve = curve * curve * (3 - 2 * curve);
                long cycle = (long)Math.Floor(phase);
                var color = alt && (cycle & 1) == 1 ? b : a;
                z[i] = color.Scale(min + (1 - min) * curve);
            }
        }),
    };

    public static EffectDescriptor Flames() => new()
    {
        Id = "flames",
        Name = "Flammes infernales",
        Category = EffectCategories.Ambient,
        Description = "Des flammes vacillantes et turbulentes parcourent le clavier.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Couleurs du feu", "0:#200000;0.35:#B00000;0.65:#FF5A00;0.85:#FFB000;1:#FFF2B0"),
            SpeedParam(),
            P.Number("turbulence", "Turbulence", 0.5, 0, 1),
            IntensityParam(),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            var g = p.Gradient("degrade");
            double speed = p.Number("vitesse"), turb = p.Number("turbulence"), inten = p.Number("intensite");
            for (int i = 0; i < z.Length; i++)
            {
                double x = ctx.ZoneCenters[i] * 4;
                double t = ctx.Time * speed;
                double heat = Fbm(x, t * 2.2, 11, 3);
                double flicker = Noise2(x * 3, t * 12, 29) - 0.5;
                heat = 0.25 + 0.85 * heat + flicker * 0.45 * turb;
                z[i] = g.Evaluate(Math.Clamp(heat, 0, 1)).Scale(inten);
            }
        }),
    };

    public static EffectDescriptor Lava() => new()
    {
        Id = "lava",
        Name = "Lave volcanique",
        Category = EffectCategories.Ambient,
        Description = "Une lave épaisse et lente, ponctuée de bulles incandescentes.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Couleurs de la lave", "0:#1A0000;0.4:#7A0A00;0.7:#E63900;0.9:#FF8C00;1:#FFD000"),
            SpeedParam(0.6),
            P.Number("bulles", "Fréquence des bulles", 0.4, 0, 1),
            IntensityParam(),
        },
        Factory = () => new LavaRenderer(),
    };

    private sealed class LavaRenderer : EffectRenderer
    {
        private readonly double[] _bubble = new double[5];

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var g = p.Gradient("degrade");
            double speed = p.Number("vitesse"), freq = p.Number("bulles"), inten = p.Number("intensite");
            for (int i = 0; i < z.Length; i++)
            {
                _bubble[i] *= Math.Exp(-ctx.DeltaTime * 1.5);
                if (ctx.Random.NextDouble() < freq * 0.25 * ctx.DeltaTime) _bubble[i] = 1;
                double heat = Math.Pow(Fbm(ctx.ZoneCenters[i] * 2.5, ctx.Time * speed * 0.25, 7, 3), 1.3) * 1.2;
                heat = Math.Clamp(heat + _bubble[i] * 0.45, 0, 1);
                z[i] = g.Evaluate(heat).Scale(inten);
            }
        }
    }

    public static EffectDescriptor Ocean() => new()
    {
        Id = "ocean",
        Name = "Océan profond",
        Category = EffectCategories.Ambient,
        Description = "Houle bleue profonde avec reflets et écume.",
        Parameters = new[]
        {
            P.Color("profond", "Bleu profond", "#001233"),
            P.Color("moyen", "Bleu océan", "#0353A4"),
            P.Color("crete", "Crête des vagues", "#48CAE4"),
            SpeedParam(),
            DirectionParam(),
            P.Number("ecume", "Écume", 0.3, 0, 1),
        },
        Factory = () => new OceanRenderer(),
    };

    private sealed class OceanRenderer : EffectRenderer
    {
        private readonly double[] _foam = new double[5];

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var deep = p.Color("profond");
            var mid = p.Color("moyen");
            var crest = p.Color("crete");
            double speed = p.Number("vitesse"), foam = p.Number("ecume");
            string dir = p.Choice("direction");
            for (int i = 0; i < z.Length; i++)
            {
                double pos = Position(ctx, i, dir);
                double w1 = 0.5 + 0.5 * Math.Sin(2 * Math.PI * (pos * 1.2 - ctx.Time * speed * 0.15));
                double w2 = 0.5 + 0.5 * Math.Sin(2 * Math.PI * (pos * 2.7 + ctx.Time * speed * 0.09) + 1.3);
                double v = Math.Clamp(w1 * 0.7 + w2 * 0.3, 0, 1);
                var c = v < 0.6 ? RgbColor.Lerp(deep, mid, v / 0.6) : RgbColor.Lerp(mid, crest, (v - 0.6) / 0.4);
                _foam[i] *= Math.Exp(-ctx.DeltaTime * 3);
                if (v > 0.85 && ctx.Random.NextDouble() < foam * ctx.DeltaTime * 2) _foam[i] = 1;
                z[i] = RgbColor.Lerp(c, RgbColor.White, _foam[i] * 0.5 * foam);
            }
        }
    }

    public static EffectDescriptor Aurora() => new()
    {
        Id = "aurora",
        Name = "Aurore boréale",
        Category = EffectCategories.Cosmic,
        Description = "Des voiles de lumière verte, cyan et violette ondulent lentement.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Couleurs de l'aurore", "0:#00FF9C;0.4:#00D4FF;0.75:#7B2FFF;1:#FF3CAC"),
            P.Color("fond", "Ciel nocturne", "#000814"),
            SpeedParam(),
            IntensityParam(),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            var g = p.Gradient("degrade");
            var bg = p.Color("fond");
            double speed = p.Number("vitesse"), inten = p.Number("intensite");
            for (int i = 0; i < z.Length; i++)
            {
                double x = ctx.ZoneCenters[i];
                double curtain = Math.Pow(Fbm(x * 1.5 + ctx.Time * speed * 0.05, ctx.Time * speed * 0.2, 3, 3), 1.4) * 1.6;
                double hue = Fbm(x * 0.8 - ctx.Time * speed * 0.03, ctx.Time * speed * 0.07, 17, 2);
                z[i] = RgbColor.Lerp(bg, g.Evaluate(hue), Math.Clamp(curtain, 0, 1) * inten);
            }
        }),
    };

    public static EffectDescriptor Galaxy() => new()
    {
        Id = "galaxy",
        Name = "Galaxie",
        Category = EffectCategories.Cosmic,
        Description = "Bras galactiques en rotation lente parsemés d'étoiles scintillantes.",
        Parameters = new[]
        {
            P.Color("coeur", "Cœur galactique", "#2B0A4A"),
            P.Color("bras", "Bras spiraux", "#5A189A"),
            P.Color("etoiles", "Étoiles", "#FFFFFF"),
            SpeedParam(),
            P.Number("densite", "Densité d'étoiles", 0.4, 0, 1),
        },
        Factory = () => new GalaxyRenderer(),
    };

    private sealed class GalaxyRenderer : EffectRenderer
    {
        private readonly double[] _star = new double[5];

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var core = p.Color("coeur");
            var arms = p.Color("bras");
            var star = p.Color("etoiles");
            double speed = p.Number("vitesse"), density = p.Number("densite");
            for (int i = 0; i < z.Length; i++)
            {
                double x = ctx.ZoneCenters[i];
                double arm = 0.5 + 0.5 * Math.Sin(2 * Math.PI * (x * 2 - ctx.Time * speed * 0.1));
                double hueDrift = Math.Sin(ctx.Time * speed * 0.05 + i) * 0.15;
                var baseColor = RgbColor.Lerp(core, arms, Math.Clamp(arm + hueDrift, 0, 1));
                _star[i] *= Math.Exp(-ctx.DeltaTime * 4);
                if (ctx.Random.NextDouble() < density * ctx.DeltaTime * 1.5) _star[i] = 0.6 + ctx.Random.NextDouble() * 0.4;
                z[i] = RgbColor.Lerp(baseColor, star, _star[i]);
            }
        }
    }

    public static EffectDescriptor Nebula() => new()
    {
        Id = "nebula",
        Name = "Nébuleuse cosmique",
        Category = EffectCategories.Cosmic,
        Description = "Nuages de gaz colorés qui se mêlent et dérivent.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Couleurs de la nébuleuse", "0:#05002E;0.35:#3A0CA3;0.6:#7209B7;0.8:#F72585;1:#4CC9F0"),
            SpeedParam(),
            IntensityParam(),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            var g = p.Gradient("degrade");
            double speed = p.Number("vitesse"), inten = p.Number("intensite");
            for (int i = 0; i < z.Length; i++)
            {
                double x = ctx.ZoneCenters[i] * 2;
                double t = ctx.Time * speed * 0.1;
                double color = Fbm(x + t, t * 0.7, 41, 4);
                double light = 0.35 + 0.65 * Fbm(x - t * 0.5, t + 3, 53, 2);
                z[i] = g.Evaluate(Math.Clamp((color - 0.2) * 1.6, 0, 1)).Scale(light * inten);
            }
        }),
    };

    public static EffectDescriptor Neon() => new()
    {
        Id = "neon",
        Name = "Néon futuriste",
        Category = EffectCategories.Ambient,
        Description = "Tubes néon aux couleurs vives, avec bourdonnement et changements lents.",
        Parameters = new[]
        {
            P.Color("neon1", "Néon 1", "#00E5FF"),
            P.Color("neon2", "Néon 2", "#FF00E5"),
            P.Color("neon3", "Néon 3", "#7CFF00"),
            SpeedParam(0.5),
            P.Number("bourdonnement", "Bourdonnement", 0.2, 0, 1),
        },
        Factory = () => new NeonRenderer(),
    };

    private sealed class NeonRenderer : EffectRenderer
    {
        private readonly double[] _dip = new double[5];

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var colors = new[] { p.Color("neon1"), p.Color("neon2"), p.Color("neon3") };
            double speed = p.Number("vitesse"), buzz = p.Number("bourdonnement");
            double phase = ctx.Time * speed / 6.0;
            long step = (long)Math.Floor(phase);
            double blend = SmoothStep(0.8, 1.0, Frac(phase));
            for (int i = 0; i < z.Length; i++)
            {
                var from = colors[(int)((i + step) % 3)];
                var to = colors[(int)((i + step + 1) % 3)];
                var c = RgbColor.Lerp(from, to, blend);
                _dip[i] = Math.Max(0, _dip[i] - ctx.DeltaTime * 12);
                if (ctx.Random.NextDouble() < buzz * ctx.DeltaTime * 2) _dip[i] = 1;
                double hum = 0.92 + 0.08 * Math.Sin(ctx.Time * 31 + i * 2);
                z[i] = c.Scale(hum * (1 - 0.75 * _dip[i]));
            }
        }
    }

    public static EffectDescriptor FireAndIce() => new()
    {
        Id = "fireice",
        Name = "Feu et glace",
        Category = EffectCategories.Dynamic,
        Description = "Le feu et la glace s'affrontent ; la frontière oscille.",
        Parameters = new[]
        {
            P.Color("feu", "Feu", "#FF4500"),
            P.Color("glace", "Glace", "#00BFFF"),
            SpeedParam(),
            P.Number("amplitude", "Amplitude de l'affrontement", 0.25, 0, 0.5),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            var fire = p.Color("feu");
            var ice = p.Color("glace");
            double speed = p.Number("vitesse"), amp = p.Number("amplitude");
            double t = ctx.Time * speed;
            double boundary = 0.5 + amp * Math.Sin(t * 0.6) + (Noise(t * 0.8, 5) - 0.5) * amp * 0.6;
            for (int i = 0; i < z.Length; i++)
            {
                double x = ctx.ZoneCenters[i];
                double m = SmoothStep(boundary - 0.08, boundary + 0.08, x);
                double fireFlicker = 0.7 + 0.3 * Noise(t * 9 + i * 7, 13);
                double iceShimmer = 0.75 + 0.25 * Noise(t * 1.5 + i * 3, 19);
                var f = fire.Scale(fireFlicker);
                var c = ice.Scale(iceShimmer);
                var mix = RgbColor.Lerp(f, c, m);
                double clash = 1 - Math.Abs(m - 0.5) * 2;
                z[i] = RgbColor.Lerp(mix, RgbColor.White, clash * 0.35 * Noise(t * 15 + i, 3));
            }
        }),
    };
}
