using System;
using System.Collections.Generic;
using RgbFusion.Core.Color;
using static RgbFusion.Core.Effects.EffectMath;
using P = RgbFusion.Core.Effects.ParameterDefinition;

namespace RgbFusion.Core.Effects;

/// <summary>Effets dynamiques à base d'événements.</summary>
internal static class DynamicEffects
{
    private static readonly ParameterChoice[] Origins =
    {
        new("centre", "Centre"),
        new("gauche", "Gauche"),
        new("droite", "Droite"),
        new("aleatoire", "Aléatoire"),
    };

    private static double OriginPosition(string origin, Random rnd) => origin switch
    {
        "gauche" => 0.0,
        "droite" => 1.0,
        "aleatoire" => rnd.NextDouble(),
        _ => 0.5,
    };

    public static IEnumerable<EffectDescriptor> All()
    {
        yield return Storm();
        yield return Lightning();
        yield return Supernova();
        yield return Meteors();
        yield return Heartbeat();
        yield return Shockwave();
        yield return Cyberpunk();
        yield return Glitch();
        yield return Scanner();
        yield return Comet();
        yield return Cascade();
    }

    // ---------- 4. Tempête électrique ----------
    public static EffectDescriptor Storm() => new()
    {
        Id = "storm",
        Name = "Tempête électrique",
        Category = EffectCategories.Dynamic,
        Description = "Ciel orageux traversé de décharges qui se propagent aux zones voisines.",
        Parameters = new[]
        {
            P.Color("fond", "Ciel orageux", "#0A1030"),
            P.Color("decharge", "Décharge", "#C8E6FF"),
            P.Number("frequence", "Fréquence (décharges/s)", 0.8, 0.1, 5, 0.05),
            IntensityParam(),
        },
        Factory = () => new StormRenderer(),
    };

    private sealed class StormRenderer : EffectRenderer
    {
        private readonly double[] _level = new double[5];
        private double _burstRemaining;
        private double _nextFlicker;
        private double _epicenter;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var bg = p.Color("fond");
            var flash = p.Color("decharge");
            double freq = p.Number("frequence"), inten = p.Number("intensite");
            double dt = ctx.DeltaTime;
            for (int i = 0; i < 5; i++) _level[i] *= Math.Exp(-dt * 9);

            if (_burstRemaining <= 0 && ctx.Random.NextDouble() < freq * dt)
            {
                _burstRemaining = 0.25 + ctx.Random.NextDouble() * 0.4;
                _epicenter = ctx.Random.NextDouble();
                _nextFlicker = 0;
            }
            if (_burstRemaining > 0)
            {
                _burstRemaining -= dt;
                _nextFlicker -= dt;
                if (_nextFlicker <= 0)
                {
                    double strength = 0.6 + ctx.Random.NextDouble() * 0.4;
                    for (int i = 0; i < 5; i++)
                    {
                        double d = Math.Abs(ctx.ZoneCenters[i] - _epicenter);
                        _level[i] = Math.Max(_level[i], strength * Gaussian(d, 0.22));
                    }
                    _nextFlicker = 0.04 + ctx.Random.NextDouble() * 0.12;
                }
            }
            for (int i = 0; i < z.Length; i++)
            {
                double rumble = 0.6 + 0.4 * Noise(ctx.Time * 0.7 + i * 2.1, 61);
                z[i] = RgbColor.Lerp(bg.Scale(rumble), flash, Math.Clamp(_level[i] * inten, 0, 1));
            }
        }
    }

    // ---------- 5. Éclairs aléatoires ----------
    public static EffectDescriptor Lightning() => new()
    {
        Id = "lightning",
        Name = "Éclairs aléatoires",
        Category = EffectCategories.Dynamic,
        Description = "Des éclairs frappent des zones au hasard, avec parfois une seconde décharge.",
        Parameters = new[]
        {
            P.Color("fond", "Fond", "#000000"),
            P.Color("eclair", "Éclair", "#FFFFFF"),
            P.Number("frequence", "Fréquence (éclairs/s)", 0.6, 0.05, 5, 0.05),
            P.Number("duree", "Durée de l'éclair", 0.25, 0.05, 1.5, 0.01, "s"),
            P.Toggle("multiples", "Plusieurs zones à la fois", false),
        },
        Factory = () => new LightningRenderer(),
    };

    private sealed class LightningRenderer : EffectRenderer
    {
        private readonly double[] _level = new double[5];
        private double _restrikeIn = -1;
        private int _restrikeZone;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var bg = p.Color("fond");
            var bolt = p.Color("eclair");
            double freq = p.Number("frequence"), dur = p.Number("duree");
            bool multi = p.Toggle("multiples");
            for (int i = 0; i < 5; i++) _level[i] = Math.Max(0, _level[i] - ctx.DeltaTime / dur);

            if (ctx.Random.NextDouble() < freq * ctx.DeltaTime)
            {
                int zone = ctx.Random.Next(5);
                _level[zone] = 1;
                if (multi)
                {
                    int count = 1 + ctx.Random.Next(3);
                    for (int k = 0; k < count; k++) _level[ctx.Random.Next(5)] = 0.6 + ctx.Random.NextDouble() * 0.4;
                }
                if (ctx.Random.NextDouble() < 0.5)
                {
                    _restrikeIn = 0.06 + ctx.Random.NextDouble() * 0.08;
                    _restrikeZone = zone;
                }
            }
            if (_restrikeIn > 0)
            {
                _restrikeIn -= ctx.DeltaTime;
                if (_restrikeIn <= 0) _level[_restrikeZone] = 1;
            }
            for (int i = 0; i < z.Length; i++)
            {
                double l = _level[i];
                z[i] = RgbColor.Lerp(bg, bolt, l * l);
            }
        }
    }

    // ---------- 12. Supernova ----------
    public static EffectDescriptor Supernova() => new()
    {
        Id = "supernova",
        Name = "Supernova",
        Category = EffectCategories.Cosmic,
        Description = "Une étoile se contracte, explose dans un flash et laisse un rémanent coloré.",
        Parameters = new[]
        {
            P.Color("coeur", "Cœur de l'étoile", "#FFF4D6"),
            P.Color("explosion", "Explosion", "#FF6D00"),
            P.Color("remanent", "Rémanent", "#7B2FFF"),
            P.Number("periode", "Période", 4, 1, 12, 0.1, "s"),
            P.Choice("origine", "Origine", "centre", Origins),
        },
        Factory = () => new SupernovaRenderer(),
    };

    private sealed class SupernovaRenderer : EffectRenderer
    {
        private long _cycle = -1;
        private double _origin = 0.5;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var core = p.Color("coeur");
            var boom = p.Color("explosion");
            var remnant = p.Color("remanent");
            double period = p.Number("periode");
            double phase = ctx.Time / period;
            long cycle = (long)Math.Floor(phase);
            if (cycle != _cycle)
            {
                _cycle = cycle;
                _origin = OriginPosition(p.Choice("origine"), ctx.Random);
            }
            double f = Frac(phase);
            for (int i = 0; i < z.Length; i++)
            {
                double d = Math.Abs(ctx.ZoneCenters[i] - _origin);
                RgbColor c;
                if (f < 0.35)
                {
                    // Contraction : le cœur s'illumine, le reste s'assombrit.
                    double grow = f / 0.35;
                    double glow = Gaussian(d, 0.08 + 0.05 * (1 - grow)) * grow;
                    c = RgbColor.Lerp(remnant.Scale(0.15 * (1 - grow)), core, glow);
                }
                else if (f < 0.45)
                {
                    double k = (f - 0.35) / 0.1;
                    double front = Gaussian(d - k * 0.6, 0.12);
                    c = RgbColor.Lerp(boom, RgbColor.White, Math.Max(front, 1 - k));
                }
                else
                {
                    double k = (f - 0.45) / 0.55;
                    double ring = Gaussian(d - (0.3 + k * 0.9), 0.12);
                    var fade = RgbColor.Lerp(boom, remnant, Math.Min(1, k * 1.6)).Scale(Math.Pow(1 - k, 1.3));
                    c = RgbColor.Lerp(fade, boom, ring * (1 - k));
                }
                z[i] = c;
            }
        }
    }

    // ---------- 13. Pluie de météores ----------
    public static EffectDescriptor Meteors() => new()
    {
        Id = "meteors",
        Name = "Pluie de météores",
        Category = EffectCategories.Cosmic,
        Description = "Des météores traversent le clavier en laissant une traînée lumineuse.",
        Parameters = new[]
        {
            P.Color("fond", "Ciel", "#02010A"),
            P.Color("tete", "Tête du météore", "#FFFFFF"),
            P.Color("trainee", "Traînée", "#00B4FF"),
            P.Number("frequence", "Fréquence (météores/s)", 1, 0.1, 6, 0.05),
            SpeedParam(),
            P.Number("longueur", "Longueur de traînée", 0.35, 0.05, 1, 0.01),
            P.Choice("direction", "Direction", "ltr", new ParameterChoice("ltr", "Gauche → droite"), new ParameterChoice("rtl", "Droite → gauche"), new ParameterChoice("mix", "Aléatoire")),
        },
        Factory = () => new MeteorRenderer(),
    };

    private sealed class MeteorRenderer : EffectRenderer
    {
        private sealed class Meteor { public double X; public double Velocity; public double Brightness; }
        private readonly List<Meteor> _meteors = new();

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var bg = p.Color("fond");
            var head = p.Color("tete");
            var trail = p.Color("trainee");
            double freq = p.Number("frequence"), speed = p.Number("vitesse"), len = p.Number("longueur");
            string dir = p.Choice("direction");

            if (ctx.Random.NextDouble() < freq * ctx.DeltaTime && _meteors.Count < 12)
            {
                bool rtl = dir == "rtl" || (dir == "mix" && ctx.Random.NextDouble() < 0.5);
                double v = (0.5 + ctx.Random.NextDouble() * 0.6) * speed;
                _meteors.Add(new Meteor { X = rtl ? 1.1 : -0.1, Velocity = rtl ? -v : v, Brightness = 0.6 + ctx.Random.NextDouble() * 0.4 });
            }
            foreach (var m in _meteors) m.X += m.Velocity * ctx.DeltaTime;
            _meteors.RemoveAll(m => m.X < -0.2 - len || m.X > 1.2 + len);

            for (int i = 0; i < z.Length; i++)
            {
                double x = ctx.ZoneCenters[i];
                var c = bg;
                foreach (var m in _meteors)
                {
                    double behind = (m.X - x) * Math.Sign(m.Velocity);
                    if (behind < -0.08) continue;
                    if (behind < 0.06)
                    {
                        double k = Gaussian(behind, 0.05) * m.Brightness;
                        c = c.AddSaturating(head.Scale(k));
                    }
                    else if (behind < len)
                    {
                        double k = Math.Pow(1 - behind / len, 2) * m.Brightness;
                        c = c.AddSaturating(trail.Scale(k));
                    }
                }
                z[i] = c;
            }
        }
    }

    // ---------- 14. Pulsation cardiaque ----------
    public static EffectDescriptor Heartbeat() => new()
    {
        Id = "heartbeat",
        Name = "Pulsation cardiaque",
        Category = EffectCategories.Dynamic,
        Description = "Double battement « lub-dub » au rythme choisi.",
        Parameters = new[]
        {
            P.Color("couleur", "Couleur", "#FF0033"),
            P.Number("bpm", "Rythme", 72, 30, 180, 1, "BPM"),
            P.Number("fond", "Lueur de fond", 0.06, 0, 0.5),
            P.Toggle("propagation", "Propagation depuis le centre", true),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            var color = p.Color("couleur");
            double bpm = p.Number("bpm"), floor = p.Number("fond");
            bool prop = p.Toggle("propagation");
            double period = 60.0 / bpm;
            for (int i = 0; i < z.Length; i++)
            {
                double delay = prop ? Math.Abs(ctx.ZoneCenters[i] - 0.5) * 0.18 : 0;
                double t = (ctx.Time - delay) % period;
                if (t < 0) t += period;
                double dub = Math.Min(0.28, period * 0.35);
                double env = Gaussian(t, 0.045) + 0.65 * Gaussian(t - dub, 0.05) + Gaussian(t - period, 0.045);
                z[i] = color.Scale(floor + (1 - floor) * Math.Clamp(env, 0, 1));
            }
        }),
    };

    // ---------- 15. Onde de choc ----------
    public static EffectDescriptor Shockwave() => new()
    {
        Id = "shockwave",
        Name = "Onde de choc",
        Category = EffectCategories.Dynamic,
        Description = "Un anneau lumineux se propage périodiquement depuis un point d'origine.",
        Parameters = new[]
        {
            P.Color("couleur", "Onde", "#00E5FF"),
            P.Color("fond", "Fond", "#000000"),
            P.Number("periode", "Période", 2, 0.4, 8, 0.1, "s"),
            P.Number("largeur", "Largeur de l'onde", 0.15, 0.03, 0.5),
            P.Choice("origine", "Origine", "centre", Origins),
        },
        Factory = () => new ShockwaveRenderer(),
    };

    private sealed class ShockwaveRenderer : EffectRenderer
    {
        private long _cycle = -1;
        private double _origin = 0.5;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var color = p.Color("couleur");
            var bg = p.Color("fond");
            double period = p.Number("periode"), width = p.Number("largeur");
            double phase = ctx.Time / period;
            long cycle = (long)Math.Floor(phase);
            if (cycle != _cycle)
            {
                _cycle = cycle;
                _origin = OriginPosition(p.Choice("origine"), ctx.Random);
            }
            double f = Frac(phase);
            double radius = f * 1.2;
            for (int i = 0; i < z.Length; i++)
            {
                double d = Math.Abs(ctx.ZoneCenters[i] - _origin);
                double k = Gaussian(d - radius, width) * Math.Sqrt(1 - f);
                z[i] = RgbColor.Lerp(bg, color, k);
            }
        }
    }

    // ---------- 16. Mode cyberpunk ----------
    public static EffectDescriptor Cyberpunk() => new()
    {
        Id = "cyberpunk",
        Name = "Mode cyberpunk",
        Category = EffectCategories.Dynamic,
        Description = "Magenta et cyan qui glissent, traversés de parasites jaunes.",
        Parameters = new[]
        {
            P.Color("magenta", "Magenta", "#FF00A0"),
            P.Color("cyan", "Cyan", "#00F0FF"),
            P.Color("jaune", "Accent", "#FCEE0A"),
            SpeedParam(),
            P.Number("parasites", "Parasites", 0.3, 0, 1),
        },
        Factory = () => new CyberpunkRenderer(),
    };

    private sealed class CyberpunkRenderer : EffectRenderer
    {
        private readonly double[] _glitch = new double[5];

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var mag = p.Color("magenta");
            var cyan = p.Color("cyan");
            var accent = p.Color("jaune");
            double speed = p.Number("vitesse"), glitch = p.Number("parasites");
            double shift = ctx.Time * speed * 0.4;
            for (int i = 0; i < z.Length; i++)
            {
                double s = 0.5 + 0.5 * Math.Sin(2 * Math.PI * (ctx.ZoneCenters[i] * 1.5 - shift));
                var c = RgbColor.Lerp(mag, cyan, SmoothStep(0.3, 0.7, s));
                _glitch[i] = Math.Max(0, _glitch[i] - ctx.DeltaTime);
                if (ctx.Random.NextDouble() < glitch * ctx.DeltaTime * 3) _glitch[i] = 0.06 + ctx.Random.NextDouble() * 0.1;
                z[i] = _glitch[i] > 0 ? (ctx.Random.NextDouble() < 0.7 ? accent : RgbColor.White) : c;
            }
        }
    }

    // ---------- 18. Glitch numérique ----------
    public static EffectDescriptor Glitch() => new()
    {
        Id = "glitch",
        Name = "Glitch numérique",
        Category = EffectCategories.Dynamic,
        Description = "Corruption numérique : couleurs aléatoires, inversions et coupures brèves.",
        Parameters = new[]
        {
            P.Color("base", "Couleur de base", "#7C4DFF"),
            P.Number("frequence", "Fréquence des glitchs", 0.5, 0, 1),
            P.Toggle("aleatoire", "Couleurs aléatoires", true),
        },
        Factory = () => new GlitchRenderer(),
    };

    private sealed class GlitchRenderer : EffectRenderer
    {
        private readonly double[] _timer = new double[5];
        private readonly RgbColor[] _color = new RgbColor[5];

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var baseColor = p.Color("base");
            double freq = p.Number("frequence");
            bool random = p.Toggle("aleatoire");
            bool burst = ctx.Random.NextDouble() < freq * ctx.DeltaTime * 0.8;
            for (int i = 0; i < z.Length; i++)
            {
                _timer[i] -= ctx.DeltaTime;
                if ((burst && ctx.Random.NextDouble() < 0.6) || ctx.Random.NextDouble() < freq * ctx.DeltaTime * 1.5)
                {
                    _timer[i] = 0.03 + ctx.Random.NextDouble() * 0.15;
                    int kind = ctx.Random.Next(3);
                    _color[i] = kind switch
                    {
                        0 => random ? RgbColor.FromHsv(ctx.Random.NextDouble() * 360, 1, 1) : RgbColor.White,
                        1 => new RgbColor((byte)(255 - baseColor.R), (byte)(255 - baseColor.G), (byte)(255 - baseColor.B)),
                        _ => RgbColor.Black,
                    };
                }
                z[i] = _timer[i] > 0 ? _color[i] : baseColor;
            }
        }
    }

    // ---------- 19. Scanner lumineux ----------
    public static EffectDescriptor Scanner() => new()
    {
        Id = "scanner",
        Name = "Scanner lumineux",
        Category = EffectCategories.Dynamic,
        Description = "Un faisceau fait des allers-retours en laissant une rémanence.",
        Parameters = new[]
        {
            P.Color("couleur", "Faisceau", "#FF0000"),
            P.Color("fond", "Fond", "#100000"),
            SpeedParam(),
            P.Number("remanence", "Rémanence", 0.35, 0.05, 1.5, 0.01, "s"),
        },
        Factory = () => new ScannerRenderer(),
    };

    private sealed class ScannerRenderer : EffectRenderer
    {
        private readonly double[] _level = new double[5];

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var beam = p.Color("couleur");
            var bg = p.Color("fond");
            double speed = p.Number("vitesse"), trail = p.Number("remanence");
            double tri = Frac(ctx.Time * speed * 0.35);
            double x = -0.1 + 1.2 * (tri < 0.5 ? tri * 2 : 2 - tri * 2);
            for (int i = 0; i < z.Length; i++)
            {
                double head = Gaussian(ctx.ZoneCenters[i] - x, 0.08);
                _level[i] = Math.Max(_level[i] * Math.Exp(-ctx.DeltaTime / trail), head);
                z[i] = RgbColor.Lerp(bg, beam, _level[i]);
            }
        }
    }

    // ---------- 20. Comète lumineuse ----------
    public static EffectDescriptor Comet() => new()
    {
        Id = "comet",
        Name = "Comète lumineuse",
        Category = EffectCategories.Cosmic,
        Description = "Une comète brillante suivie d'une longue queue en dégradé.",
        Parameters = new[]
        {
            P.Color("tete", "Noyau", "#FFFFFF"),
            P.GradientParam("queue", "Queue", "0:#00E5FF;1:#7C4DFF"),
            P.Color("fond", "Fond", "#000000"),
            SpeedParam(),
            P.Number("longueur", "Longueur de la queue", 0.5, 0.1, 1.2, 0.01),
            DirectionParam(),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            var head = p.Color("tete");
            var tail = p.Gradient("queue");
            var bg = p.Color("fond");
            double speed = p.Number("vitesse"), len = p.Number("longueur");
            string dir = p.Choice("direction");
            double x = Frac(ctx.Time * speed * 0.35) * (1.2 + len) - 0.1;
            for (int i = 0; i < z.Length; i++)
            {
                double pos = Position(ctx, i, dir);
                double d = x - pos;
                RgbColor c = bg;
                if (d < 0) c = RgbColor.Lerp(bg, head, Gaussian(d, 0.04));
                else if (d < len)
                {
                    double k = d / len;
                    c = RgbColor.Lerp(bg, tail.Evaluate(k), Math.Pow(1 - k, 1.5));
                    c = RgbColor.Lerp(c, head, Gaussian(d, 0.05));
                }
                z[i] = c;
            }
        }),
    };

    // ---------- 22. Cascade lumineuse ----------
    public static EffectDescriptor Cascade() => new()
    {
        Id = "cascade",
        Name = "Cascade lumineuse",
        Category = EffectCategories.Dynamic,
        Description = "Chaque nouvelle couleur remplit le clavier zone après zone, en cascade.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Couleurs successives", "0:#00E5FF;0.33:#2962FF;0.66:#7C4DFF;1:#FF00E5"),
            SpeedParam(),
            DirectionParam(),
        },
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            var g = p.Gradient("degrade");
            double speed = p.Number("vitesse");
            string dir = p.Choice("direction");
            double unit = 0.35 / speed;
            double cycleLen = unit * 6;
            long k = (long)Math.Floor(ctx.Time / cycleLen);
            double local = ctx.Time - k * cycleLen;
            var prev = g.EvaluateCyclic((k - 1) * 0.25);
            var next = g.EvaluateCyclic(k * 0.25);
            for (int i = 0; i < z.Length; i++)
            {
                double order = Position(ctx, i, dir) * 4; // 0..4
                double fade = Math.Clamp((local - order * unit) / (unit * 0.8), 0, 1);
                z[i] = RgbColor.Lerp(prev, next, fade);
            }
        }),
    };
}
