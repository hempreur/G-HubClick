using System;
using System.Collections.Generic;
using System.Linq;
using RgbFusion.Core.Color;
using RgbFusion.Core.Screen;
using static RgbFusion.Core.Effects.EffectMath;
using P = RgbFusion.Core.Effects.ParameterDefinition;

namespace RgbFusion.Core.Effects;

/// <summary>Effets réactifs : clavier, musique, écran et capteurs système.</summary>
internal static class ReactiveEffects
{
    public static IEnumerable<EffectDescriptor> All()
    {
        yield return KeyReactive();
        yield return KeyRipple();
        yield return TypingSpeed();
        yield return Disco();
        yield return BassVisualizer();
        yield return AudioBass();
        yield return AudioMidHigh();
        yield return AudioSpectrum();
        yield return AudioBeat();
        yield return AudioGradient();
        yield return AudioPeaks();
        yield return ScreenSync();
        yield return CpuTemperature();
    }

    private static ParameterDefinition Sensitivity(double def = 1.5) => P.Number("sensibilite", "Sensibilité", def, 0.2, 5, 0.05, "×");
    private static ParameterDefinition Smoothing(double def = 0.5) => P.Number("lissage", "Lissage", def, 0, 0.95);
    private static ParameterDefinition FreqMin(double def) => P.Number("fmin", "Fréquence minimale", def, 20, 16000, 1, "Hz");
    private static ParameterDefinition FreqMax(double def) => P.Number("fmax", "Fréquence maximale", def, 20, 16000, 1, "Hz");

    // ---------- Couleurs des effets de frappe ----------
    public static readonly ParameterChoice[] ImpactColorModes =
    {
        new("fixe", "Couleur fixe"),
        new("arcenciel", "Arc-en-ciel (évolue pendant le fondu)"),
        new("arcencielfrappe", "Arc-en-ciel (nouvelle teinte à chaque frappe)"),
        new("zone", "Arc-en-ciel selon la zone frappée"),
        new("aleatoire", "Couleur aléatoire à chaque frappe"),
        new("degrade", "Dégradé personnalisé"),
    };

    public static readonly ParameterChoice[] BackgroundModes =
    {
        new("fixe", "Couleur fixe"),
        new("arcenciel", "Arc-en-ciel tamisé animé"),
        new("eteint", "Éteint"),
    };

    private static IEnumerable<ParameterDefinition> ImpactParams(string defaultColor, string defaultMode) => new[]
    {
        P.Choice("modecouleur", "Couleur de l'impact", defaultMode, ImpactColorModes),
        P.Color("couleur", "Couleur fixe de l'impact", defaultColor),
        P.GradientParam("degrade", "Dégradé de l'impact", "0:#FF0040;0.25:#FFB000;0.5:#00FF80;0.75:#00B0FF;1:#B000FF"),
        P.Number("vitesseac", "Vitesse de l'arc-en-ciel", 1, 0.1, 5, 0.05, "×"),
        P.Number("saturation", "Saturation de l'arc-en-ciel", 1, 0.2, 1),
    };

    private static IEnumerable<ParameterDefinition> BackgroundParams(string defaultColor) => new[]
    {
        P.Choice("fondmode", "Fond", "fixe", BackgroundModes),
        P.Color("fond", "Couleur de fond", defaultColor),
        P.Number("fondlum", "Luminosité du fond arc-en-ciel", 0.12, 0.02, 0.6),
    };

    private static double Hash01(double x)
    {
        double v = Math.Sin(x * 12.9898 + 78.233) * 43758.5453;
        return v - Math.Floor(v);
    }

    /// <summary>Couleur d'un impact selon le mode choisi (zone 0..4, instant de la frappe, âge de l'impact en secondes).</summary>
    public static RgbColor ImpactColor(ParameterValues p, EffectContext ctx, int zone, double pressTime, double age)
    {
        double speed = p.Number("vitesseac"), sat = p.Number("saturation");
        double pos = ctx.ZoneCenters[Math.Clamp(zone, 0, ctx.ZoneCenters.Count - 1)];
        switch (p.Choice("modecouleur"))
        {
            case "arcenciel":
                return RgbColor.FromHsv((pressTime * 40 + age * 240) * speed + pos * 120, sat, 1);
            case "arcencielfrappe":
                return RgbColor.FromHsv(pressTime * 97 * speed + pos * 60, sat, 1);
            case "zone":
                return RgbColor.FromHsv(pos * 300 + ctx.Now * 20 * speed, sat, 1);
            case "aleatoire":
                return RgbColor.FromHsv(Hash01(pressTime * 1000 + zone) * 360, sat, 1);
            case "degrade":
                return p.Gradient("degrade").EvaluateCyclic(pressTime * 0.23 * speed + pos * 0.3);
            default:
                return p.Color("couleur");
        }
    }

    public static RgbColor BackgroundColor(ParameterValues p, EffectContext ctx, int zone)
    {
        switch (p.Choice("fondmode"))
        {
            case "arcenciel":
                return RgbColor.FromHsv(ctx.Now * 25 + ctx.ZoneCenters[zone] * 200, 1, p.Number("fondlum"));
            case "eteint":
                return RgbColor.Black;
            default:
                return p.Color("fond");
        }
    }

    // ---------- 23. Lumière réactive à la frappe ----------
    public static EffectDescriptor KeyReactive() => new()
    {
        Id = "keyreactive",
        Name = "Lumière réactive à la frappe",
        Category = EffectCategories.Reactive,
        Inputs = EffectInputs.Keyboard,
        Description = "La zone de la touche pressée s'illumine puis s'éteint progressivement — en couleur fixe, arc-en-ciel, aléatoire ou dégradé.",
        Parameters = ImpactParams("#00E5FF", "fixe")
            .Concat(BackgroundParams("#050510"))
            .Append(P.Number("duree", "Durée du fondu", 0.6, 0.1, 3, 0.05, "s"))
            .ToArray(),
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            double dur = p.Number("duree");
            for (int i = 0; i < z.Length; i++)
            {
                double press = ctx.Keyboard.LastPress[i];
                double age = ctx.Now - press;
                var bg = BackgroundColor(p, ctx, i);
                if (age < 0 || age > dur || double.IsInfinity(press)) { z[i] = bg; continue; }
                double level = Math.Pow(1 - age / dur, 2);
                z[i] = RgbColor.Lerp(bg, ImpactColor(p, ctx, i, press, age), level);
            }
        }),
    };

    // ---------- 24. Onde lumineuse déclenchée par la frappe ----------
    public static EffectDescriptor KeyRipple() => new()
    {
        Id = "keyripple",
        Name = "Onde lumineuse déclenchée par la frappe",
        Category = EffectCategories.Reactive,
        Inputs = EffectInputs.Keyboard,
        Description = "Chaque frappe émet une onde qui se propage vers les zones voisines ; chaque onde peut avoir sa propre couleur arc-en-ciel.",
        Parameters = ImpactParams("#7C4DFF", "arcencielfrappe")
            .Concat(BackgroundParams("#000000"))
            .Concat(new[]
            {
                SpeedParam(1.5),
                P.Number("largeur", "Largeur de l'onde", 0.15, 0.05, 0.5),
                P.Number("duree", "Durée de vie", 1.2, 0.2, 4, 0.05, "s"),
            })
            .ToArray(),
        Factory = () => new DelegateRenderer((ctx, p, z) =>
        {
            double speed = p.Number("vitesse") * 0.8, width = p.Number("largeur"), life = p.Number("duree");
            for (int i = 0; i < z.Length; i++)
            {
                double x = ctx.ZoneCenters[i];
                double r = 0, g = 0, b = 0, total = 0;
                foreach (var press in ctx.Keyboard.Recent)
                {
                    double age = ctx.Now - press.Time;
                    if (age < 0 || age > life) continue;
                    double origin = ctx.ZoneCenters[press.ZoneIndex];
                    double k = Gaussian(Math.Abs(x - origin) - age * speed, width) * (1 - age / life);
                    if (k < 0.002) continue;
                    var c = ImpactColor(p, ctx, press.ZoneIndex, press.Time, age);
                    r += c.R * k; g += c.G * k; b += c.B * k; total += k;
                }
                var bg = BackgroundColor(p, ctx, i);
                if (total <= 0) { z[i] = bg; continue; }
                var wave = RgbColor.FromFloats(r / total / 255, g / total / 255, b / total / 255);
                z[i] = RgbColor.Lerp(bg, wave, Math.Clamp(total, 0, 1));
            }
        }),
    };

    // ---------- 25. Vitesse de frappe ----------
    public static EffectDescriptor TypingSpeed() => new()
    {
        Id = "typingspeed",
        Name = "Éclairage réactif à la vitesse de frappe",
        Category = EffectCategories.Reactive,
        Inputs = EffectInputs.Keyboard,
        Description = "La couleur évolue du calme au rapide selon la vitesse de frappe ; en mode arc-en-ciel, la vitesse de défilement des teintes suit votre frappe.",
        Parameters = new[]
        {
            P.Choice("style", "Style", "degrade",
                new ParameterChoice("degrade", "Dégradé calme → rapide"),
                new ParameterChoice("arcenciel", "Arc-en-ciel accéléré par la frappe")),
            P.GradientParam("degrade", "Calme → rapide", "0:#0040FF;0.5:#00FF80;0.8:#FFD000;1:#FF0000"),
            P.Number("max", "Vitesse maximale", 8, 2, 20, 0.5, "frappes/s"),
            Smoothing(0.6),
            P.Number("fond", "Luminosité au repos", 0.3, 0, 1),
            P.Toggle("eclat", "Éclat sur la zone frappée", true),
        },
        Factory = () => new TypingRenderer(),
    };

    private sealed class TypingRenderer : EffectRenderer
    {
        private double _level;
        private double _hue;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var g = p.Gradient("degrade");
            double max = p.Number("max"), floor = p.Number("fond");
            bool flash = p.Toggle("eclat");
            bool rainbow = p.Choice("style") == "arcenciel";
            _level = Smooth(_level, Math.Clamp(ctx.Keyboard.TypingSpeed / max, 0, 1), p.Number("lissage"), ctx.DeltaTime);
            _hue += ctx.DeltaTime * (15 + 400 * _level);
            double bright = floor + (1 - floor) * Math.Min(1, _level * 2);
            for (int i = 0; i < z.Length; i++)
            {
                var c = rainbow ? RgbColor.FromHsv(_hue + ctx.ZoneCenters[i] * 150, 1, bright) : g.Evaluate(_level).Scale(bright);
                double age = ctx.Now - ctx.Keyboard.LastPress[i];
                double k = flash && age >= 0 && age < 0.25 ? 1 - age / 0.25 : 0;
                z[i] = RgbColor.Lerp(c, RgbColor.White, k * 0.5);
            }
        }
    }

    // ---------- 26. Disco musical ----------
    public static EffectDescriptor Disco() => new()
    {
        Id = "disco",
        Name = "Disco musical",
        Category = EffectCategories.Music,
        Inputs = EffectInputs.Audio,
        Description = "Effet discothèque : nouvelles couleurs vives à chaque temps fort de la musique.",
        Parameters = new[]
        {
            Sensitivity(1.5),
            P.Number("saturation", "Saturation", 1, 0.3, 1),
            P.Toggle("flash", "Flash blanc sur les temps forts", false),
        },
        Factory = () => new DiscoRenderer(),
    };

    private sealed class DiscoRenderer : EffectRenderer
    {
        private long _lastBeat = -1;
        private readonly double[] _hue = { 0, 72, 144, 216, 288 };
        private double _env;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            double sens = p.Number("sensibilite"), sat = p.Number("saturation");
            bool flash = p.Toggle("flash");
            var a = ctx.Audio;
            if (a.BeatCounter != _lastBeat)
            {
                if (_lastBeat >= 0)
                {
                    double start = ctx.Random.NextDouble() * 360;
                    for (int i = 0; i < 5; i++) _hue[i] = start + i * (360.0 / 5) + ctx.Random.NextDouble() * 30;
                    for (int i = 4; i > 0; i--)
                    {
                        int j = ctx.Random.Next(i + 1);
                        (_hue[i], _hue[j]) = (_hue[j], _hue[i]);
                    }
                    _env = 1;
                }
                _lastBeat = a.BeatCounter;
            }
            _env *= Math.Exp(-ctx.DeltaTime * 5);
            double level = Math.Clamp(a.Level * sens, 0, 1);
            double bright = a.IsActive ? 0.15 + 0.85 * Math.Max(_env, level) : 0.08;
            for (int i = 0; i < z.Length; i++)
            {
                var c = RgbColor.FromHsv(_hue[i], sat, bright);
                z[i] = flash ? RgbColor.Lerp(c, RgbColor.White, _env * _env * 0.6) : c;
            }
        }
    }

    // ---------- 27. Visualiseur de basses ----------
    public static EffectDescriptor BassVisualizer() => new()
    {
        Id = "bassviz",
        Name = "Visualiseur de basses",
        Category = EffectCategories.Music,
        Inputs = EffectInputs.Audio,
        Description = "Vumètre des basses : les zones se remplissent de gauche à droite.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Couleurs du vumètre", "0:#00FF66;0.6:#FFD000;1:#FF0033"),
            Sensitivity(1.8),
            Smoothing(0.4),
            FreqMin(20),
            FreqMax(160),
            P.Choice("mode", "Affichage", "vu", new ParameterChoice("vu", "Vumètre"), new ParameterChoice("pulse", "Pulsation globale")),
        },
        Factory = () => new BassRenderer(),
    };

    private sealed class BassRenderer : EffectRenderer
    {
        private double _level;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var g = p.Gradient("degrade");
            double target = AudioLevel(ctx.Audio, p.Number("fmin"), p.Number("fmax"), p.Number("sensibilite"));
            _level = target > _level ? Smooth(_level, target, p.Number("lissage") * 0.3, ctx.DeltaTime) : Smooth(_level, target, p.Number("lissage"), ctx.DeltaTime);
            if (p.Choice("mode") == "pulse")
            {
                var c = g.Evaluate(_level).Scale(0.05 + 0.95 * _level);
                for (int i = 0; i < z.Length; i++) z[i] = c;
                return;
            }
            double filled = _level * z.Length;
            for (int i = 0; i < z.Length; i++)
            {
                double k = Math.Clamp(filled - i, 0, 1);
                z[i] = g.Evaluate(i / (double)(z.Length - 1)).Scale(k);
            }
        }
    }

    // ---------- Musique : réaction aux basses ----------
    public static EffectDescriptor AudioBass() => new()
    {
        Id = "audio_bass",
        Name = "Réaction aux basses",
        Category = EffectCategories.Music,
        Inputs = EffectInputs.Audio,
        Description = "Tout le clavier pulse avec l'énergie des basses.",
        Parameters = new[]
        {
            P.Color("couleur", "Couleur", "#FF0055"),
            P.Toggle("selonintensite", "Couleur selon l'intensité (dégradé)", false),
            P.GradientParam("degrade", "Dégradé d'intensité", "0:#2962FF;0.5:#D500F9;1:#FF1744"),
            Sensitivity(1.6),
            Smoothing(0.35),
            FreqMin(20),
            FreqMax(150),
            P.Number("minimum", "Luminosité minimale", 0.04, 0, 0.5),
        },
        Factory = () => new LevelRenderer((p, level, i) =>
        {
            double min = p.Number("minimum");
            var c = p.Toggle("selonintensite") ? p.Gradient("degrade").Evaluate(level) : p.Color("couleur");
            return c.Scale(min + (1 - min) * level);
        }),
    };

    /// <summary>Rendu générique piloté par un niveau audio lissé dans [fmin, fmax].</summary>
    private sealed class LevelRenderer : EffectRenderer
    {
        private readonly Func<ParameterValues, double, int, RgbColor> _shade;
        private double _level;

        public LevelRenderer(Func<ParameterValues, double, int, RgbColor> shade) => _shade = shade;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            double target = AudioLevel(ctx.Audio, p.Number("fmin"), p.Number("fmax"), p.Number("sensibilite"));
            double smoothing = p.Number("lissage");
            _level = Smooth(_level, target, target > _level ? smoothing * 0.3 : smoothing, ctx.DeltaTime);
            for (int i = 0; i < z.Length; i++) z[i] = _shade(p, _level, i);
        }
    }

    // ---------- Musique : médiums et aigus ----------
    public static EffectDescriptor AudioMidHigh() => new()
    {
        Id = "audio_midhigh",
        Name = "Réaction aux médiums et aigus",
        Category = EffectCategories.Music,
        Inputs = EffectInputs.Audio,
        Description = "Les zones de gauche suivent les médiums, celles de droite les aigus.",
        Parameters = new[]
        {
            P.Color("medium", "Couleur des médiums", "#00E5FF"),
            P.Color("aigu", "Couleur des aigus", "#FF00E5"),
            Sensitivity(2.2),
            Smoothing(0.3),
            P.Number("coupure", "Séparation médiums/aigus", 2000, 500, 8000, 50, "Hz"),
        },
        Factory = () => new MidHighRenderer(),
    };

    private sealed class MidHighRenderer : EffectRenderer
    {
        private double _mid, _high;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            double sens = p.Number("sensibilite"), cut = p.Number("coupure"), sm = p.Number("lissage");
            double mid = AudioLevel(ctx.Audio, 250, cut, sens);
            double high = AudioLevel(ctx.Audio, cut, 16000, sens * 1.3);
            _mid = Smooth(_mid, mid, mid > _mid ? sm * 0.3 : sm, ctx.DeltaTime);
            _high = Smooth(_high, high, high > _high ? sm * 0.3 : sm, ctx.DeltaTime);
            var cm = p.Color("medium");
            var ch = p.Color("aigu");
            for (int i = 0; i < z.Length; i++)
            {
                double x = ctx.ZoneCenters[i];
                var a = cm.Scale(_mid * (1 - x));
                var b = ch.Scale(_high * x);
                z[i] = a.AddSaturating(b);
            }
        }
    }

    // ---------- Musique : spectre réparti sur les cinq zones ----------
    public static EffectDescriptor AudioSpectrum() => new()
    {
        Id = "audio_spectrum",
        Name = "Spectre audio sur cinq zones",
        Category = EffectCategories.Music,
        Inputs = EffectInputs.Audio,
        Description = "Le spectre est découpé en cinq bandes logarithmiques, une par zone (graves à gauche).",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Couleurs des zones", "0:#FF0033;0.25:#FF8800;0.5:#FFEE00;0.75:#00FF88;1:#00AAFF"),
            Sensitivity(2),
            Smoothing(0.35),
            FreqMin(40),
            FreqMax(12000),
            P.Toggle("selonniveau", "Couleur selon le niveau", false),
        },
        Factory = () => new SpectrumRenderer(),
    };

    private sealed class SpectrumRenderer : EffectRenderer
    {
        private readonly double[] _levels = new double[5];

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var g = p.Gradient("degrade");
            double fmin = p.Number("fmin"), fmax = Math.Max(p.Number("fmax"), fmin * 2);
            double sens = p.Number("sensibilite"), sm = p.Number("lissage");
            bool byLevel = p.Toggle("selonniveau");
            double ratio = Math.Pow(fmax / fmin, 1.0 / z.Length);
            for (int i = 0; i < z.Length; i++)
            {
                double lo = fmin * Math.Pow(ratio, i), hi = lo * ratio;
                double target = AudioLevel(ctx.Audio, lo, hi, sens * (1 + i * 0.25));
                _levels[i] = Smooth(_levels[i], target, target > _levels[i] ? sm * 0.3 : sm, ctx.DeltaTime);
                var c = byLevel ? g.Evaluate(_levels[i]) : g.Evaluate(i / (double)(z.Length - 1));
                z[i] = c.Scale(_levels[i]);
            }
        }
    }

    // ---------- Musique : pulsation synchronisée au rythme ----------
    public static EffectDescriptor AudioBeat() => new()
    {
        Id = "audio_beat",
        Name = "Pulsation synchronisée au rythme",
        Category = EffectCategories.Music,
        Inputs = EffectInputs.Audio,
        Description = "Une impulsion lumineuse à chaque battement détecté, couleur suivante du dégradé.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Couleurs successives", "0:#00E5FF;0.33:#7C4DFF;0.66:#FF00E5;1:#FFD000"),
            P.Number("duree", "Durée de l'impulsion", 0.35, 0.05, 1.5, 0.01, "s"),
            P.Toggle("propagation", "Propagation depuis le centre", true),
            P.Number("fond", "Lueur de fond", 0.05, 0, 0.5),
        },
        Factory = () => new BeatRenderer(),
    };

    private sealed class BeatRenderer : EffectRenderer
    {
        private long _lastBeat = -1;
        private double _beatTime = double.NegativeInfinity;
        private int _colorIndex;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var g = p.Gradient("degrade");
            double dur = p.Number("duree"), floor = p.Number("fond");
            bool prop = p.Toggle("propagation");
            if (ctx.Audio.BeatCounter != _lastBeat)
            {
                if (_lastBeat >= 0) { _beatTime = ctx.Time; _colorIndex++; }
                _lastBeat = ctx.Audio.BeatCounter;
            }
            var c = g.EvaluateCyclic(_colorIndex * 0.25);
            for (int i = 0; i < z.Length; i++)
            {
                double delay = prop ? Math.Abs(ctx.ZoneCenters[i] - 0.5) * 0.15 : 0;
                double age = ctx.Time - _beatTime - delay;
                double env = age < 0 ? 0 : Math.Exp(-age / (dur / 3));
                z[i] = c.Scale(floor + (1 - floor) * env);
            }
        }
    }

    // ---------- Musique : dégradés musicaux ----------
    public static EffectDescriptor AudioGradient() => new()
    {
        Id = "audio_gradient",
        Name = "Dégradés musicaux",
        Category = EffectCategories.Music,
        Inputs = EffectInputs.Audio,
        Description = "Un dégradé défile plus ou moins vite et brille selon l'énergie de la musique.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Dégradé", "0:#FF006E;0.33:#8338EC;0.66:#3A86FF;1:#06FFA5"),
            Sensitivity(1.5),
            SpeedParam(),
            DirectionParam(),
        },
        Factory = () => new AudioGradientRenderer(),
    };

    private sealed class AudioGradientRenderer : EffectRenderer
    {
        private double _offset, _energy;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var g = p.Gradient("degrade");
            double target = Math.Clamp(ctx.Audio.Level * p.Number("sensibilite"), 0, 1);
            _energy = Smooth(_energy, target, target > _energy ? 0.1 : 0.45, ctx.DeltaTime);
            _offset += p.Number("vitesse") * (0.05 + _energy * 1.2) * ctx.DeltaTime;
            string dir = p.Choice("direction");
            for (int i = 0; i < z.Length; i++)
                z[i] = g.EvaluateCyclic(Position(ctx, i, dir) * 0.6 - _offset).Scale(0.2 + 0.8 * _energy);
        }
    }

    // ---------- Musique : détection des pics sonores ----------
    public static EffectDescriptor AudioPeaks() => new()
    {
        Id = "audio_peaks",
        Name = "Détection des pics sonores",
        Category = EffectCategories.Music,
        Inputs = EffectInputs.Audio,
        Description = "Flash sur chaque pic sonore ; la zone dépend de la fréquence dominante du pic.",
        Parameters = new[]
        {
            P.Color("fond", "Couleur de fond", "#05001A"),
            P.Color("couleur", "Couleur du flash", "#FFFFFF"),
            P.Number("seuil", "Seuil de déclenchement", 0.55, 0.05, 1),
            Sensitivity(1.5),
            P.Number("duree", "Durée du flash", 0.3, 0.05, 1.5, 0.01, "s"),
            P.Toggle("localise", "Localiser selon la fréquence", true),
        },
        Factory = () => new PeakRenderer(),
    };

    private sealed class PeakRenderer : EffectRenderer
    {
        private readonly double[] _flash = new double[5];
        private bool _armed = true;
        private long _lastPeak = -1;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var bg = p.Color("fond");
            var col = p.Color("couleur");
            double thr = p.Number("seuil"), sens = p.Number("sensibilite"), dur = p.Number("duree");
            bool localized = p.Toggle("localise");
            for (int i = 0; i < 5; i++) _flash[i] = Math.Max(0, _flash[i] - ctx.DeltaTime / dur);

            var a = ctx.Audio;
            double level = Math.Clamp(a.Level * sens, 0, 1);
            bool analyzerPeak = a.PeakCounter != _lastPeak && _lastPeak >= 0;
            _lastPeak = a.PeakCounter;
            bool trigger = (_armed && level >= thr) || (analyzerPeak && level >= thr * 0.7);
            if (level < thr * 0.7) _armed = true;
            if (trigger && a.IsActive)
            {
                _armed = false;
                if (!localized) { for (int i = 0; i < 5; i++) _flash[i] = 1; }
                else
                {
                    double total = a.Bass + a.Mid + a.Treble + 1e-9;
                    double center = (a.Mid * 0.5 + a.Treble * 1.0) / total; // graves à gauche, aigus à droite
                    for (int i = 0; i < 5; i++)
                        _flash[i] = Math.Max(_flash[i], Gaussian(ctx.ZoneCenters[i] - center, 0.25));
                }
            }
            for (int i = 0; i < z.Length; i++) z[i] = RgbColor.Lerp(bg, col, _flash[i]);
        }
    }

    // ---------- 28. Synchronisation avec les couleurs de l'écran ----------
    public static readonly ParameterChoice[] ScreenModes =
    {
        new("dominante", "Couleur dominante"),
        new("regions", "Cinq régions de l'écran"),
        new("cinema", "Mode cinéma"),
        new("gaming", "Mode gaming"),
    };

    public static EffectDescriptor ScreenSync() => new()
    {
        Id = "screensync",
        Name = "Synchronisation avec les couleurs de l'écran",
        Category = EffectCategories.System,
        Inputs = EffectInputs.Screen,
        Description = "Reproduit les couleurs affichées à l'écran. Analyse 100 % locale, aucune capture enregistrée.",
        Parameters = new[]
        {
            P.Choice("mode", "Mode", "regions", ScreenModes),
            P.Number("moniteur", "Moniteur (n°)", 1, 1, 8, 1),
            P.Number("frequence", "Fréquence d'analyse", 20, 2, 60, 1, "Hz"),
            P.Number("saturation", "Correction de saturation", 1.2, 0, 2.5, 0.05, "×"),
            Smoothing(0.4),
            P.Number("luminosite", "Luminosité", 1, 0.1, 1),
        },
        Factory = () => new ScreenRenderer(),
    };

    private sealed class ScreenRenderer : EffectRenderer
    {
        private readonly RgbColor[] _current = new RgbColor[5];
        private readonly RgbColor[] _target = new RgbColor[5];
        private long _lastSequence = -1;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            string mode = p.Choice("mode");
            double sat = p.Number("saturation"), bright = p.Number("luminosite");
            double smoothing = p.Number("lissage");
            if (mode == "cinema") { smoothing = Math.Max(smoothing, 0.7); }
            if (mode == "gaming") { smoothing = Math.Min(smoothing, 0.25); sat *= 1.25; }

            var s = ctx.Screen;
            if (s.IsActive && s.Sequence != _lastSequence)
            {
                _lastSequence = s.Sequence;
                if (mode == "dominante")
                {
                    var d = ScreenAnalyzer.Dominant(s, false);
                    for (int i = 0; i < 5; i++) _target[i] = d;
                }
                else
                {
                    var regions = ScreenAnalyzer.Regions(s, 5, mode == "cinema");
                    for (int i = 0; i < 5; i++) _target[i] = regions[i];
                }
                for (int i = 0; i < 5; i++) _target[i] = ScreenAnalyzer.AdjustSaturation(_target[i], sat).Scale(bright);
            }
            for (int i = 0; i < z.Length; i++)
            {
                _current[i] = SmoothColor(_current[i], _target[i], smoothing, ctx.DeltaTime);
                z[i] = _current[i];
            }
        }
    }

    // ---------- 29. Indicateur de température du processeur ----------
    public static EffectDescriptor CpuTemperature() => new()
    {
        Id = "cputemp",
        Name = "Indicateur de température du processeur",
        Category = EffectCategories.System,
        Inputs = EffectInputs.Sensors,
        Description = "Couleur selon la température (si Windows l'expose) ou, à défaut, selon la charge du processeur.",
        Parameters = new[]
        {
            P.GradientParam("degrade", "Froid → chaud", "0:#00A2FF;0.5:#00FF6A;0.75:#FFC400;1:#FF1E00"),
            P.Number("min", "Température basse", 35, 0, 80, 1, "°C"),
            P.Number("max", "Température haute", 90, 40, 110, 1, "°C"),
            P.Choice("source", "Source", "auto",
                new ParameterChoice("auto", "Température si disponible, sinon charge"),
                new ParameterChoice("temperature", "Température uniquement"),
                new ParameterChoice("charge", "Charge du processeur")),
            P.Toggle("alerte", "Clignoter au-delà de 90 %", true),
        },
        Factory = () => new CpuRenderer(),
    };

    private sealed class CpuRenderer : EffectRenderer
    {
        private double _value;

        public override void Render(EffectContext ctx, ParameterValues p, Span<RgbColor> z)
        {
            var g = p.Gradient("degrade");
            string source = p.Choice("source");
            var s = ctx.Sensors;
            double target;
            if ((source == "temperature" || source == "auto") && s.HasTemperature)
            {
                double min = p.Number("min"), max = Math.Max(p.Number("max"), min + 1);
                target = (s.CpuTemperatureCelsius!.Value - min) / (max - min);
            }
            else if (source == "temperature")
            {
                // Température demandée mais indisponible : affichage neutre explicite (gris faible).
                for (int i = 0; i < z.Length; i++) z[i] = new RgbColor(40, 40, 40);
                return;
            }
            else target = s.CpuLoad;
            _value = Smooth(_value, Math.Clamp(target, 0, 1), 0.6, ctx.DeltaTime);
            var c = g.Evaluate(_value);
            if (p.Toggle("alerte") && _value > 0.9) c = c.Scale(0.4 + 0.6 * (0.5 + 0.5 * Math.Sin(ctx.Time * 10)));
            for (int i = 0; i < z.Length; i++) z[i] = c;
        }
    }
}
