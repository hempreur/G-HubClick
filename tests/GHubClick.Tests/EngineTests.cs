using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHubClick.Core.Animation;
using GHubClick.Core.Audio;
using GHubClick.Core.Color;
using GHubClick.Core.Composition;
using GHubClick.Core.Effects;
using GHubClick.Core.Engine;
using GHubClick.Core.Input;
using GHubClick.Core.Layout;
using GHubClick.Core.Profiles;
using GHubClick.Core.Screen;
using GHubClick.Core.Serialization;
using GHubClick.Devices;

namespace GHubClick.Tests;

public static class ColorTests
{
    [Test]
    public static void HexRoundTrip()
    {
        Assert.Equal("#12ABEF", RgbColor.ParseHex("12abef").ToHex());
        Assert.Equal("#FF00FF", RgbColor.ParseHex("#f0f").ToHex());
        Assert.False(RgbColor.TryParseHex("#12345", out _));
        Assert.False(RgbColor.TryParseHex("zzzzzz", out _));
    }

    [Test]
    public static void HsvRoundTripAllHues()
    {
        for (int h = 0; h < 360; h += 7)
        {
            var c = RgbColor.FromHsv(h, 0.8, 0.9);
            var back = c.ToHsv().ToRgb();
            Assert.True(c.MaxChannelDifference(back) <= 1, $"HSV aller-retour {h}° : {c} → {back}");
        }
        Assert.Equal(new RgbColor(255, 0, 0), RgbColor.FromHsv(360, 1, 1));
        Assert.Equal(new RgbColor(0, 255, 0), RgbColor.FromHsv(120, 1, 1));
    }

    [Test]
    public static void LerpAndScale()
    {
        Assert.Equal(new RgbColor(128, 128, 128), RgbColor.Lerp(RgbColor.Black, RgbColor.White, 0.5));
        Assert.Equal(RgbColor.White, RgbColor.Lerp(RgbColor.Black, RgbColor.White, 3));
        Assert.Equal(new RgbColor(50, 100, 0), new RgbColor(100, 200, 0).Scale(0.5));
        Assert.Equal(new RgbColor(255, 255, 255), new RgbColor(200, 200, 200).Scale(2));
    }

    [Test]
    public static void HueInterpolationTakesShortestPath()
    {
        var red = RgbColor.FromHsv(350, 1, 1);
        var other = RgbColor.FromHsv(10, 1, 1);
        var mid = RgbColor.LerpHsv(red, other, 0.5).ToHsv();
        Assert.True(mid.H < 5 || mid.H > 355, $"La teinte médiane devrait être proche de 0°, obtenu {mid.H}");
    }

    [Test]
    public static void GradientEvaluationAndSerialization()
    {
        var g = Gradient.Parse("0:#000000;1:#FFFFFF");
        Assert.Equal(new RgbColor(128, 128, 128), g.Evaluate(0.5));
        Assert.Equal(RgbColor.Black, g.Evaluate(-1));
        var g2 = Gradient.Parse(g.Serialize());
        Assert.Equal(g.Serialize(), g2.Serialize());
        Assert.False(Gradient.TryParse("0:#000000;x:#FFFFFF", out _));
        // Évaluation cyclique continue au raccord
        var c = Gradient.FromColors(new RgbColor(255, 0, 0), new RgbColor(0, 0, 255));
        Assert.True(c.EvaluateCyclic(0.999).MaxChannelDifference(c.EvaluateCyclic(0.0)) < 30, "Raccord cyclique");
    }
}

public static class LayoutTests
{
    [Test]
    public static void ExactlyFiveZonesAllPopulated()
    {
        Assert.Equal(5, G213Layout.ZoneCount);
        for (int z = 1; z <= 5; z++) Assert.True(G213Layout.KeysInZone(z).Any(), $"Zone {z} vide");
        Assert.True(G213Layout.Keys.All(k => k.Zone >= 1 && k.Zone <= 5));
    }

    [Test]
    public static void KeyIdsAreUnique()
    {
        var dup = G213Layout.Keys.GroupBy(k => k.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(dup.Count == 0, "Identifiants en double : " + string.Join(",", dup.Select(d => d.ToString("X"))));
        Assert.Equal(105, G213Layout.KeyCount); // clavier ISO pleine taille AZERTY : 105 touches
    }

    [Test]
    public static void AzertyKeysMapToExpectedZones()
    {
        Assert.Equal(1, G213Layout.ZoneForKeyId(0x10)); // A (position Q en QWERTY)
        Assert.Equal(1, G213Layout.ZoneForKeyId(0x01)); // Échap
        Assert.Equal(3, G213Layout.ZoneForKeyId(0x1C)); // Entrée
        Assert.Equal(4, G213Layout.ZoneForKeyId(0xE048)); // Flèche haut
        Assert.Equal(5, G213Layout.ZoneForKeyId(0x48)); // 8 du pavé numérique
        Assert.Equal(5, G213Layout.ZoneForKeyId(G213Layout.KeyIdFromHook(0x45, true, 0x90))); // Verr num
        Assert.Equal(4, G213Layout.ZoneForKeyId(G213Layout.KeyIdFromHook(0x45, false, 0x13))); // Pause
        Assert.Equal(3, G213Layout.ZoneForKeyId(G213Layout.KeyIdFromHook(0x36, true, 0xA1))); // Maj droite signalée étendue
        Assert.Equal(0, G213Layout.ZoneForKeyId(0x7F));
    }

    [Test]
    public static void ZoneCentersOrderedLeftToRight()
    {
        var c = G213Layout.ZoneCenters;
        for (int i = 1; i < c.Count; i++) Assert.True(c[i] > c[i - 1], "Centres non ordonnés");
        Assert.True(c.All(x => x > 0 && x < 1));
    }
}

public static class EffectTests
{
    [Test]
    public static void LibraryHasAtLeastThirtyEffectsWithUniqueIds()
    {
        Assert.True(EffectLibrary.All.Count >= 30, $"Seulement {EffectLibrary.All.Count} effets");
        Assert.Equal(EffectLibrary.All.Count, EffectLibrary.All.Select(e => e.Id).Distinct().Count());
        string[] required =
        {
            "rainbow", "wave", "breathing", "storm", "lightning", "flames", "lava", "ocean", "aurora", "galaxy",
            "nebula", "supernova", "meteors", "heartbeat", "shockwave", "cyberpunk", "neon", "glitch", "scanner",
            "comet", "fireice", "cascade", "keyreactive", "keyripple", "typingspeed", "disco", "bassviz",
            "screensync", "cputemp", "smartrandom",
        };
        foreach (var id in required) Assert.True(EffectLibrary.Find(id) != null, "Effet manquant : " + id);
    }

    [Test]
    public static void EveryParameterDefaultIsValid()
    {
        foreach (var d in EffectLibrary.All)
            foreach (var p in d.Parameters)
                Assert.Equal(p.Default, p.Sanitize(p.Default), $"{d.Id}.{p.Key}");
    }

    private static AudioSnapshot LoudAudio(int frame, long beat) => new()
    {
        Bands = Enumerable.Range(0, 32).Select(i => 0.05 + 0.2 * (1 + Math.Sin(frame * 0.13 + i * 0.7))).ToArray(),
        BandFrequencies = Enumerable.Range(0, 32).Select(i => 20 * Math.Pow(800, i / 31.0)).ToArray(),
        Bass = 0.8, Mid = 0.5, Treble = 0.4, Level = 0.7, BeatCounter = beat, PeakCounter = beat / 2, IsActive = true,
    };

    private static ScreenSnapshot Stripes()
    {
        var rgb = new byte[64 * 36 * 3];
        var colors = new[] { new RgbColor(255, 0, 0), new RgbColor(0, 255, 0), new RgbColor(0, 0, 255), new RgbColor(255, 255, 0), new RgbColor(255, 0, 255) };
        for (int y = 0; y < 36; y++)
            for (int x = 0; x < 64; x++)
            {
                var c = colors[x * 5 / 64];
                int o = (y * 64 + x) * 3;
                rgb[o] = c.R; rgb[o + 1] = c.G; rgb[o + 2] = c.B;
            }
        return new ScreenSnapshot(64, 36, rgb, 1);
    }

    /// <summary>Chaque effet est rendu pendant 20 s simulées avec des entrées actives, sans exception, et doit varier si animé.</summary>
    [Test]
    public static void AllEffectsRenderWithoutErrorAndAnimate()
    {
        var anim = CustomAnimation.CreateEmpty("Test");
        AnimationEditing.AddKeyframe(anim, 1, 0, RgbColor.Black);
        AnimationEditing.AddKeyframe(anim, 1, 2, RgbColor.White);
        var lookup = new DictLookup(anim);
        var staticEffects = new HashSet<string> { "zones", "gradient", "cputemp" };

        foreach (var d in EffectLibrary.All)
        {
            var renderer = d.Factory();
            var values = d.DefaultValues();
            if (d.Id == EffectLibrary.AnimationId) values["animation"] = anim.Id;
            var p = d.CreateValues(values);
            var ctx = new EffectContext { Random = new Random(42), Animations = lookup };
            var zones = new RgbColor[5];
            var seen = new HashSet<string>();
            var keyboard = new KeyboardActivity();
            for (int frame = 0; frame < 600; frame++)
            {
                double t = frame / 30.0;
                if (frame % 7 == 0) keyboard.RegisterPress(frame % 5, t);
                ctx.Time = t;
                ctx.Now = t;
                ctx.DeltaTime = 1 / 30.0;
                ctx.Audio = LoudAudio(frame, frame / 10);
                ctx.Screen = Stripes();
                ctx.Keyboard = keyboard.Snapshot(t);
                ctx.Sensors = new SensorSnapshot(55 + 20 * Math.Sin(t), 0.5, "test");
                renderer.Render(ctx, p, zones);
                seen.Add(string.Join(",", zones.Select(z => z.ToHex())));
            }
            if (!staticEffects.Contains(d.Id))
                Assert.True(seen.Count > 3, $"L'effet « {d.Name} » ne varie pas ({seen.Count} images distinctes)");
        }
    }

    [Test]
    public static void ScreenSyncRegionsFollowScreen()
    {
        var d = EffectLibrary.Find("screensync")!;
        var vals = d.DefaultValues();
        vals["saturation"] = "1";
        vals["lissage"] = "0";
        var p = d.CreateValues(vals);
        var r = d.Factory();
        var ctx = new EffectContext { Screen = Stripes(), DeltaTime = 1 / 30.0 };
        var z = new RgbColor[5];
        r.Render(ctx, p, z);
        Assert.Equal(new RgbColor(255, 0, 0), z[0]);
        Assert.Equal(new RgbColor(0, 255, 0), z[1]);
        Assert.Equal(new RgbColor(255, 0, 255), z[4]);
    }

    [Test]
    public static void ReactiveEffectLightsPressedZoneOnly()
    {
        var d = EffectLibrary.Find("keyreactive")!;
        var vals = d.DefaultValues();
        vals["fond"] = "#000000";
        vals["couleur"] = "#FFFFFF";
        var r = d.Factory();
        var kb = new KeyboardActivity();
        kb.RegisterPress(2, 10.0);
        var ctx = new EffectContext { Now = 10.05, Keyboard = kb.Snapshot(10.05) };
        var z = new RgbColor[5];
        r.Render(ctx, d.CreateValues(vals), z);
        Assert.True(z[2].R > 200, "La zone frappée doit être allumée");
        Assert.Equal(RgbColor.Black, z[0]);
        Assert.Equal(RgbColor.Black, z[4]);
    }

    [Test]
    public static void ReactiveRainbowModesGiveDifferentColors()
    {
        var d = EffectLibrary.Find("keyreactive")!;
        foreach (var mode in new[] { "arcenciel", "arcencielfrappe", "aleatoire", "zone", "degrade" })
        {
            var vals = d.DefaultValues();
            vals["modecouleur"] = mode;
            vals["fondmode"] = "eteint";
            var p = d.CreateValues(vals);
            var r = d.Factory();
            var kb = new KeyboardActivity();
            kb.RegisterPress(0, 10.0);
            kb.RegisterPress(4, 10.37);
            var ctx = new EffectContext { Now = 10.4, Keyboard = kb.Snapshot(10.4) };
            var z = new RgbColor[5];
            r.Render(ctx, p, z);
            Assert.True(z[0] != RgbColor.Black && z[4] != RgbColor.Black, mode + " : les zones frappées doivent être allumées");
            Assert.True(z[1] == RgbColor.Black, mode + " : fond éteint");
            Assert.True(z[0].ToHsv().H != z[4].ToHsv().H || mode == "degrade", mode + " : deux frappes, deux teintes");
        }
    }

    [Test]
    public static void RippleMixesColorsOfSeveralPresses()
    {
        var d = EffectLibrary.Find("keyripple")!;
        var p = d.CreateValues(d.DefaultValues()); // arc-en-ciel par frappe par défaut
        var kb = new KeyboardActivity();
        kb.RegisterPress(0, 1.0);
        kb.RegisterPress(4, 1.0);
        var z = new RgbColor[5];
        d.Factory().Render(new EffectContext { Now = 1.05, Keyboard = kb.Snapshot(1.05) }, p, z);
        Assert.True(z[0].MaxChannelDifference(z[4]) > 30, "Deux ondes de couleurs différentes");
    }

    [Test]
    public static void CpuEffectFallsBackToLoadWhenTemperatureMissing()
    {
        var d = EffectLibrary.Find("cputemp")!;
        var r = d.Factory();
        var p = d.CreateValues(d.DefaultValues());
        var z = new RgbColor[5];
        var ctx = new EffectContext { DeltaTime = 1, Sensors = new SensorSnapshot(null, 1.0, "Indisponible") };
        for (int i = 0; i < 30; i++) r.Render(ctx, p, z);
        Assert.True(z[0].R > z[0].B, "Charge 100 % → couleur chaude");
    }

    [Test]
    public static void ParameterSanitizeClampsAndRejects()
    {
        var p = ParameterDefinition.Number("x", "X", 1, 0, 2);
        Assert.Equal("2", p.Sanitize("5"));
        Assert.Equal("1", p.Sanitize("abc"));
        var c = ParameterDefinition.Color("c", "C", "#FFFFFF");
        Assert.Equal("#FFFFFF", c.Sanitize("pas une couleur"));
        var ch = ParameterDefinition.Choice("d", "D", "ltr", EffectMath.Directions);
        Assert.Equal("ltr", ch.Sanitize("diagonale"));
    }

    [Test]
    public static void HarmoniousParametersAreValid()
    {
        var rnd = new Random(3);
        foreach (var d in EffectLibrary.Standalone)
        {
            var v = EffectLibrary.HarmoniousParameters(d, rnd);
            foreach (var def in d.Parameters) Assert.Equal(def.Sanitize(v[def.Key]), v[def.Key], $"{d.Id}.{def.Key}");
        }
    }

    private sealed class DictLookup : IAnimationLookup
    {
        private readonly CustomAnimation _a;
        public DictLookup(CustomAnimation a) => _a = a;
        public CustomAnimation? Find(string id) => id == _a.Id ? _a : null;
    }
}

public static class CompositionTests
{
    [Test]
    public static void BlendModes()
    {
        var a = new RgbColor(100, 100, 100);
        var b = new RgbColor(200, 50, 0);
        Assert.Equal(b, Blending.Blend(a, b, BlendMode.Normal, 1));
        Assert.Equal(new RgbColor(255, 150, 100), Blending.Blend(a, b, BlendMode.Addition, 1));
        Assert.Equal(new RgbColor(200, 100, 100), Blending.Blend(a, b, BlendMode.Maximum, 1));
        Assert.Equal(new RgbColor(78, 19, 0), Blending.Blend(a, b, BlendMode.Multiplication, 1));
        Assert.Equal(new RgbColor(150, 75, 50), Blending.Blend(a, b, BlendMode.Normal, 0.5));
    }

    [Test]
    public static void LayersMasksBrightnessAndDisabledZones()
    {
        var setup = LightingSetup.Single("zones", new Dictionary<string, string>
        {
            ["zone1"] = "#FF0000", ["zone2"] = "#FF0000", ["zone3"] = "#FF0000", ["zone4"] = "#FF0000", ["zone5"] = "#FF0000",
        });
        setup.Layers.Add(new Layer
        {
            EffectId = "zones",
            Blend = BlendMode.Addition,
            Parameters = new Dictionary<string, string> { ["zone1"] = "#0000FF", ["zone2"] = "#0000FF", ["zone3"] = "#0000FF", ["zone4"] = "#0000FF", ["zone5"] = "#0000FF" },
            Zones = new[] { false, true, false, false, false },
        });
        setup.ZoneEnabled[4] = false;
        setup.Brightness = 0.5;
        var comp = new Compositor(1);
        var output = new RgbColor[5];
        comp.Render(setup, new EffectContext(), 0, output);
        Assert.Equal(new RgbColor(128, 0, 0), output[0]);
        Assert.Equal(new RgbColor(128, 0, 128), output[1]);
        Assert.Equal(RgbColor.Black, output[4]);
    }

    [Test]
    public static void EffectStateSurvivesParameterChange()
    {
        var setup = LightingSetup.Single("rainbow");
        var comp = new Compositor(1);
        var output = new RgbColor[5];
        comp.Render(setup, new EffectContext(), 0, output);
        comp.Render(setup, new EffectContext(), 5, output);
        var before = output[0];
        var changed = setup.Clone();
        changed.Layers[0].Parameters["saturation"] = "1";
        comp.Render(changed, new EffectContext(), 5, output);
        Assert.Equal(before, output[0], "Le temps de l'effet ne doit pas repartir à zéro");
    }

    [Test]
    public static void RequiredInputsDetected()
    {
        var s = LightingSetup.Single("disco");
        s.Layers.Add(new Layer { EffectId = "keyreactive" });
        var inputs = Compositor.RequiredInputs(s);
        Assert.True(inputs.HasFlag(EffectInputs.Audio) && inputs.HasFlag(EffectInputs.Keyboard));
        Assert.False(inputs.HasFlag(EffectInputs.Screen));
        s.Layers[0].Enabled = false;
        Assert.False(Compositor.RequiredInputs(s).HasFlag(EffectInputs.Audio));
    }
}

public static class AnimationTests
{
    [Test]
    public static void EasingBounds()
    {
        foreach (var (k, _) in Easing.Labels)
        {
            Assert.Near(0, Easing.Apply(k, 0), 1e-9, k.ToString());
            Assert.Near(1, Easing.Apply(k, 1), 1e-9, k.ToString());
            for (double t = 0; t <= 1; t += 0.05) Assert.True(Easing.Apply(k, t) is >= -0.01 and <= 1.01, k.ToString());
        }
        Assert.Equal(0.0, Easing.Apply(EasingKind.Palier, 0.99));
    }

    [Test]
    public static void TrackInterpolation()
    {
        var a = CustomAnimation.CreateEmpty();
        AnimationEditing.AddKeyframe(a, 1, 0, RgbColor.Black);
        AnimationEditing.AddKeyframe(a, 1, 2, RgbColor.White);
        Assert.Equal(new RgbColor(128, 128, 128), a.Track(1).Evaluate(1));
        Assert.Equal(RgbColor.White, a.Track(1).Evaluate(3));
        Assert.Equal(RgbColor.Black, a.Track(2).Evaluate(1));
    }

    [Test]
    public static void LoopModes()
    {
        var a = CustomAnimation.CreateEmpty();
        a.Duration = 2;
        Assert.Near(0.5, a.LocalTime(4.5).Local, 1e-9);
        a.Loop = LoopMode.Limitee;
        a.LoopCount = 2;
        Assert.False(a.LocalTime(3.9).Finished);
        Assert.True(a.LocalTime(4.1).Finished);
        Assert.Near(2, a.LocalTime(10).Local, 1e-9);
        a.Loop = LoopMode.AllerRetour;
        Assert.Near(1.5, a.LocalTime(2.5).Local, 1e-9);
    }

    [Test]
    public static void MoveDuplicateDeleteKeyframes()
    {
        var a = CustomAnimation.CreateEmpty();
        a.Duration = 4;
        var k1 = AnimationEditing.AddKeyframe(a, 1, 1, RgbColor.White);
        var k2 = AnimationEditing.AddKeyframe(a, 2, 3, RgbColor.White);
        AnimationEditing.MoveKeyframes(a, new[] { k1.Id, k2.Id }, 5); // borné par la durée
        Assert.Near(2, k1.Time, 1e-9);
        Assert.Near(4, k2.Time, 1e-9);
        AnimationEditing.MoveKeyframes(a, new[] { k1.Id }, 0, 2);
        Assert.True(a.Track(3).Keyframes.Contains(k1), "Déplacement vers la zone 3");
        var copies = AnimationEditing.DuplicateKeyframes(a, new[] { k1.Id }, 1);
        Assert.Equal(2, a.Track(3).Keyframes.Count);
        Assert.Equal(1, AnimationEditing.DeleteKeyframes(a, copies));
        AnimationEditing.SetDuration(a, 8, scaleKeys: true);
        Assert.Near(4, k1.Time, 1e-9);
    }

    [Test]
    public static void UndoRedo()
    {
        var stack = new UndoRedoStack();
        stack.Push("A");
        stack.Push("B");
        Assert.Equal("B", stack.Undo("C"));
        Assert.Equal("A", stack.Undo("B"));
        Assert.Equal(null, stack.Undo("A"));
        Assert.Equal("B", stack.Redo("A"));
        stack.Push("X");
        Assert.False(stack.CanRedo);
    }

    [Test]
    public static void JsonRoundTripAndSanitizing()
    {
        var a = CustomAnimation.CreateEmpty("Mon animation");
        AnimationEditing.AddKeyframe(a, 4, 1.5, new RgbColor(1, 2, 3), EasingKind.Rebond);
        a.Overlays.Add(new AnimationOverlay { EffectId = "lightning", Start = 0.5, End = 9 });
        var json = AnimationStore.ToJson(a);
        Assert.True(json.Contains("\"Rebond\""), "Les courbes sont écrites en texte lisible");
        var b = AnimationStore.FromJson(json);
        Assert.Equal("Mon animation", b.Name);
        Assert.Equal("#010203", b.Track(4).Keyframes[0].Color);
        Assert.Near(4, b.Overlays[0].End, 1e-9); // borné à la durée
        Assert.Equal(5, b.Tracks.Count);
        var broken = AnimationStore.FromJson("{\"name\":\"x\",\"duration\":-3,\"tracks\":[{\"zone\":2,\"keyframes\":[{\"time\":1,\"color\":\"rouge\"}]}]}");
        Assert.Equal(5, broken.Tracks.Count);
        Assert.Equal("#000000", broken.Track(2).Keyframes[0].Color);
    }

    [Test]
    public static void OverlayIsBlendedDuringItsWindow()
    {
        var a = CustomAnimation.CreateEmpty();
        a.Duration = 4;
        a.Overlays.Add(new AnimationOverlay
        {
            EffectId = "zones",
            Parameters = new Dictionary<string, string> { ["zone1"] = "#00FF00", ["zone2"] = "#00FF00", ["zone3"] = "#00FF00", ["zone4"] = "#00FF00", ["zone5"] = "#00FF00" },
            Blend = BlendMode.Normal, Start = 1, End = 2,
        });
        var player = new AnimationPlayer();
        var z = new RgbColor[5];
        player.Render(a, 0.5, new EffectContext(), z);
        Assert.Equal(RgbColor.Black, z[0]);
        player.Render(a, 1.5, new EffectContext(), z);
        Assert.Equal(new RgbColor(0, 255, 0), z[0]);
    }

    [Test]
    public static void TimelinePlayPauseSeek()
    {
        var src = new TimelineFrameSource();
        var a = CustomAnimation.CreateEmpty();
        a.Duration = 10;
        src.SetAnimation(a);
        src.Play(100);
        Assert.Near(2, src.PlayTime(102), 1e-9);
        src.Pause(103);
        Assert.Near(3, src.PlayTime(200), 1e-9);
        src.Seek(7, 200);
        src.Play(200);
        Assert.Near(1, src.LocalPosition(204), 1e-9);
        src.Stop();
        Assert.Near(0, src.PlayTime(300), 1e-9);
    }
}

public static class AudioTests
{
    private static float[] Sine(double freq, int rate, int count, double amp = 0.8)
        => Enumerable.Range(0, count).Select(i => (float)(amp * Math.Sin(2 * Math.PI * freq * i / rate))).ToArray();

    [Test]
    public static void FftFindsPeak()
    {
        int n = 1024;
        var re = new double[n];
        var im = new double[n];
        for (int i = 0; i < n; i++) re[i] = Math.Sin(2 * Math.PI * 64 * i / n);
        Fft.Transform(re, im);
        int best = Enumerable.Range(1, n / 2 - 1).OrderByDescending(k => re[k] * re[k] + im[k] * im[k]).First();
        Assert.Equal(64, best);
        Assert.Throws<ArgumentException>(() => Fft.Transform(new double[100], new double[100]));
    }

    [Test]
    public static void BassVersusTreble()
    {
        var a = new AudioAnalyzer();
        a.SetSampleRate(48000);
        a.AddSamples(Sine(60, 48000, 48000));
        var s = a.Snapshot;
        Assert.True(s.IsActive);
        Assert.True(s.Bass > 0.6 && s.Bass > s.Treble * 2, $"Basses {s.Bass:0.00} / aigus {s.Treble:0.00}");

        var b = new AudioAnalyzer();
        b.SetSampleRate(48000);
        b.AddSamples(Sine(8000, 48000, 48000));
        var t = b.Snapshot;
        Assert.True(t.Treble > t.Bass * 2, $"Aigus {t.Treble:0.00} / basses {t.Bass:0.00}");
    }

    [Test]
    public static void SilenceIsInactive()
    {
        var a = new AudioAnalyzer();
        a.AddSilence(48000 * 3);
        Assert.False(a.Snapshot.IsActive);
        Assert.True(a.Snapshot.Level < 0.01);
    }

    [Test]
    public static void BeatDetectionOnKickPattern()
    {
        var a = new AudioAnalyzer();
        a.SetSampleRate(48000);
        int rate = 48000;
        // 120 BPM : 8 impulsions de basse de 100 ms séparées par du silence (4 s).
        for (int beat = 0; beat < 8; beat++)
        {
            a.AddSamples(Sine(55, rate, rate / 10, 0.9));
            a.AddSamples(new float[rate * 4 / 10]);
        }
        Assert.True(a.Snapshot.BeatCounter >= 6, $"Battements détectés : {a.Snapshot.BeatCounter}");
    }
}

public static class ScreenTests
{
    private static ScreenSnapshot Fill(Func<int, int, RgbColor> f, int w = 32, int h = 18)
    {
        var rgb = new byte[w * h * 3];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = f(x, y);
                int o = (y * w + x) * 3;
                rgb[o] = c.R; rgb[o + 1] = c.G; rgb[o + 2] = c.B;
            }
        return new ScreenSnapshot(w, h, rgb, 1);
    }

    [Test]
    public static void DominantIgnoresGreyBackground()
    {
        var s = Fill((x, y) => x < 8 ? new RgbColor(0, 120, 255) : new RgbColor(60, 60, 60));
        var d = ScreenAnalyzer.Dominant(s, false).ToHsv();
        Assert.True(d.H > 190 && d.H < 230, $"Teinte dominante {d.H}");
    }

    [Test]
    public static void LetterboxDetectedAndCropped()
    {
        var s = Fill((x, y) => y < 3 || y >= 15 ? RgbColor.Black : new RgbColor(255, 128, 0));
        var (top, bottom) = ScreenAnalyzer.DetectLetterbox(s);
        Assert.Equal(3, top);
        Assert.Equal(15, bottom);
        var withCrop = ScreenAnalyzer.Regions(s, 5, true)[0];
        Assert.Equal(new RgbColor(255, 128, 0), withCrop);
    }

    [Test]
    public static void SaturationCorrection()
    {
        var c = new RgbColor(200, 150, 150);
        Assert.True(ScreenAnalyzer.AdjustSaturation(c, 2).ToHsv().S > c.ToHsv().S);
        Assert.Equal(new RgbColor(200, 200, 200), ScreenAnalyzer.AdjustSaturation(c, 0));
    }
}

public static class DeviceTests
{
    private sealed class FakeTransport : IHidTransport
    {
        public List<byte[]> Written { get; } = new();
        public bool Fail { get; set; }
        public bool IsOpen { get; private set; } = true;
        public void Write(byte[] report)
        {
            if (Fail) throw new DeviceCommunicationException("débranché");
            Written.Add(report);
        }
        public void Dispose() => IsOpen = false;
    }

    private sealed class FakeEnumerator : IHidEnumerator
    {
        public bool Present { get; set; } = true;
        public FakeTransport? LastTransport { get; private set; }
        public static readonly HidDeviceInfo G213 = new("\\\\?\\hid#vid_046d&pid_c336&mi_01", 0x046D, 0xC336, 0xFF43, 0x0602, 20, 20, 0, "G213");
        public static readonly HidDeviceInfo G213Keyboard = new("\\\\?\\hid#vid_046d&pid_c336&mi_00", 0x046D, 0xC336, 0x0001, 0x0006, 8, 1, 0, "G213");
        public bool IsSupported => true;
        public IReadOnlyList<HidDeviceInfo> Enumerate(ushort? vendorId = null) => Present ? new[] { G213Keyboard, G213 } : Array.Empty<HidDeviceInfo>();
        public IHidTransport Open(HidDeviceInfo device) => LastTransport = new FakeTransport();
    }

    [Test]
    public static void G213PacketsMatchDocumentedProtocol()
    {
        Assert.SequenceEqual(
            Convert.FromHexString("11FF0C3A0301FF80000200000000000000000000"),
            G213Protocol.StaticColor(3, new RgbColor(0xFF, 0x80, 0x00)));
        Assert.SequenceEqual(
            Convert.FromHexString("11FF0C3A00010000FF0200000000000000000000"),
            G213Protocol.StaticColor(0, new RgbColor(0, 0, 0xFF)));
        Assert.SequenceEqual(
            Convert.FromHexString("11FF0C3A0002FF000003E8006400000000000000"),
            G213Protocol.Breathing(new RgbColor(255, 0, 0), 1000));
        Assert.SequenceEqual(
            Convert.FromHexString("11FF0C3A0003FFFFFF000013886400000000000000".Substring(0, 40)),
            G213Protocol.ColorCycle(5000));
        Assert.Throws<ArgumentOutOfRangeException>(() => G213Protocol.StaticColor(6, RgbColor.White));
    }

    [Test]
    public static void KeyboardRejectsZonesBeyondCapabilities()
    {
        var t = new FakeTransport();
        var kb = new G213Keyboard(t, FakeEnumerator.G213);
        Assert.False(kb.Capabilities.PerKeyLighting);
        Assert.Throws<ArgumentOutOfRangeException>(() => kb.SetZoneColor(5, RgbColor.White));
        kb.SetZoneColor(4, RgbColor.White);
        Assert.Equal((byte)5, t.Written[0][4]);
    }

    [Test]
    public static void DispatcherSendsOnlyChangesAndThrottles()
    {
        var t = new FakeTransport();
        IRgbDevice kb = new G213Keyboard(t, FakeEnumerator.G213);
        var d = new FrameDispatcher(() => kb) { MaxRate = 30 };
        var frame = new[] { new RgbColor(1, 0, 0), new RgbColor(2, 0, 0), new RgbColor(3, 0, 0), new RgbColor(4, 0, 0), new RgbColor(5, 0, 0) };
        Assert.Equal(5, d.Submit(frame, 0));
        Assert.Equal(0, d.Submit(frame, 1)); // inchangé
        frame[2] = new RgbColor(9, 9, 9);
        Assert.Equal(1, d.Submit(frame, 2)); // une seule zone modifiée → un seul paquet
        frame[0] = new RgbColor(7, 7, 7);
        Assert.Equal(0, d.Submit(frame, 2.01)); // limitation de cadence (30 images/s)
        Assert.Equal(1, d.Submit(frame, 2.1));
        var same = Enumerable.Repeat(new RgbColor(50, 50, 50), 5).ToArray();
        Assert.Equal(1, d.Submit(same, 3)); // une seule commande « toutes zones »
        Assert.Equal((byte)0, t.Written[^1][4]);
    }

    [Test]
    public static void DispatcherSkipsImperceptibleChangesButConverges()
    {
        var sim = new SimulatedKeyboard();
        var d = new FrameDispatcher(() => sim) { MaxRate = 100 };
        var frame = Enumerable.Repeat(new RgbColor(100, 100, 100), 5).ToArray();
        d.Submit(frame, 0);
        frame[1] = new RgbColor(101, 100, 100);
        Assert.Equal(0, d.Submit(frame, 0.5), "Variation de 1 ignorée immédiatement");
        Assert.Equal(1, d.Submit(frame, 1.2), "Puis envoyée lors du rattrapage");
        Assert.Equal(new RgbColor(101, 100, 100), sim.Colors[1]);
    }

    [Test]
    public static void DispatcherCountsErrorsAndResendsAfterwards()
    {
        var t = new FakeTransport();
        IRgbDevice kb = new G213Keyboard(t, FakeEnumerator.G213);
        var d = new FrameDispatcher(() => kb);
        var frame = Enumerable.Range(0, 5).Select(i => new RgbColor((byte)i, 0, 0)).ToArray();
        t.Fail = true;
        d.Submit(frame, 0);
        Assert.Equal(1L, d.Errors);
        Assert.False(kb.IsConnected, "Le clavier est marqué déconnecté après une erreur");
    }

    [Test]
    public static void ManagerFallsBackToSimulationAndReconnects()
    {
        var log = new GHubClick.Core.Diagnostics.DiagnosticLog();
        var e = new FakeEnumerator { Present = false };
        using var m = new DeviceManager(e, new[] { new G213Driver() }, log);
        int changes = 0;
        m.DeviceChanged += (_, _) => changes++;
        m.Scan();
        Assert.Equal(DeviceMode.Simulation, m.Mode);

        e.Present = true;
        m.Scan();
        Assert.Equal(DeviceMode.Reel, m.Mode);
        Assert.Equal(FakeEnumerator.G213.Path, m.Current.Identifier); // l'interface clavier (mi_00) est ignorée

        e.LastTransport!.Fail = true;
        Assert.Throws<DeviceCommunicationException>(() => m.Current.SetZoneColor(0, RgbColor.White));
        Assert.Equal(DeviceMode.Simulation, m.Mode);

        m.Scan();
        Assert.Equal(DeviceMode.Reel, m.Mode);
        m.ForceSimulation = true;
        Assert.Equal(DeviceMode.Simulation, m.Mode);
        Assert.True(changes >= 4, $"Événements de changement : {changes}");
    }

    [Test]
    public static void CalibrationLut()
    {
        Assert.True(ColorCalibration.Neutral().BuildLut().IsIdentity, "Calibrage neutre = identité");
        var lut = new ColorCalibration { Gamma = 2.0, BlueGain = 0.5 }.BuildLut();
        Assert.Equal(new RgbColor(255, 255, 128), lut.Apply(RgbColor.White));
        Assert.Equal(new RgbColor(64, 64, 32), lut.Apply(new RgbColor(128, 128, 128)));
        Assert.Equal(new RgbColor(1, 0, 0), lut.Apply(new RgbColor(3, 0, 0)), "Une couleur faible ne s'éteint pas");
        var broken = new ColorCalibration { Gamma = double.NaN, RedGain = 9 };
        broken.Normalize();
        Assert.Near(1, broken.Gamma, 1e-9);
        Assert.Near(1, broken.RedGain, 1e-9);
    }

    [Test]
    public static void CalibrationAppliesToDeviceOnly()
    {
        var sim = new SimulatedKeyboard();
        var d = new FrameDispatcher(() => sim) { MaxRate = 1000 };
        double clock = 0;
        var engine = new LightingEngine(d, null, () => clock) { Calibration = new ColorCalibration { BlueGain = 0.5 }.BuildLut() };
        engine.SetActiveSource(new SetupFrameSource(LightingSetup.Single("zones", new Dictionary<string, string>
        {
            ["zone1"] = "#FFFFFF", ["zone2"] = "#FFFFFF", ["zone3"] = "#FFFFFF", ["zone4"] = "#FFFFFF", ["zone5"] = "#FFFFFF",
        })));
        RgbColor[]? shown = null;
        engine.FrameRendered += (a, _) => shown = a;
        engine.RenderFrame(clock += 0.1);
        Assert.Equal(new RgbColor(255, 255, 128), sim.Colors[0]);
        Assert.Equal(RgbColor.White, shown![0]);
    }

    [Test]
    public static void EngineSendsPreviewOnlyWhenRequested()
    {
        var sim = new SimulatedKeyboard();
        var d = new FrameDispatcher(() => sim) { MaxRate = 1000 };
        double clock = 0;
        var engine = new LightingEngine(d, null, () => clock);
        engine.SetActiveSource(new SetupFrameSource(LightingSetup.Single("zones", new Dictionary<string, string>
        {
            ["zone1"] = "#FF0000", ["zone2"] = "#FF0000", ["zone3"] = "#FF0000", ["zone4"] = "#FF0000", ["zone5"] = "#FF0000",
        })));
        var preview = new SetupFrameSource(LightingSetup.Single("zones", new Dictionary<string, string>
        {
            ["zone1"] = "#00FF00", ["zone2"] = "#00FF00", ["zone3"] = "#00FF00", ["zone4"] = "#00FF00", ["zone5"] = "#00FF00",
        }));
        RgbColor[]? lastPreview = null;
        engine.FrameRendered += (_, p) => lastPreview = p;

        engine.SetPreview(preview, onDevice: false);
        engine.RenderFrame(clock += 0.1);
        Assert.Equal(new RgbColor(255, 0, 0), sim.Colors[0]);
        Assert.Equal(new RgbColor(0, 255, 0), lastPreview![0]);

        engine.SetPreview(preview, onDevice: true);
        engine.RenderFrame(clock += 0.1);
        Assert.Equal(new RgbColor(0, 255, 0), sim.Colors[0]);

        engine.LightsOn = false;
        engine.RenderFrame(clock += 0.1);
        Assert.Equal(RgbColor.Black, sim.Colors[0]);
    }
}

public static class ProfileTests
{
    private static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "ghubclick-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    [Test]
    public static void StoreCrudImportExport()
    {
        var dir = TempDir();
        try
        {
            var store = new ProfileStore(Path.Combine(dir, "profils"));
            var p = new Profile { Name = "Jeu", Lighting = LightingSetup.Single("rainbow"), Applications = { @"C:\Jeux\Valorant.EXE", "csgo" } };
            store.Save(p);
            var loaded = store.LoadAll();
            Assert.Equal(1, loaded.Count);
            Assert.True(loaded[0].Applications.SequenceEqual(new[] { "valorant.exe", "csgo.exe" }));

            var dup = store.Duplicate(loaded[0]);
            Assert.Equal("Jeu (copie)", dup.Name);
            Assert.Equal(0, dup.Applications.Count);
            store.Rename(dup, "Bureau");
            Assert.Equal(2, store.LoadAll().Count);

            var export = Path.Combine(dir, "export.json");
            ProfileStore.Export(p, export);
            var imported = store.Import(export, store.LoadAll().Select(x => x.Id));
            Assert.True(imported.Id != p.Id, "Un identifiant existant doit être remplacé");
            Assert.Equal(3, store.LoadAll().Count);

            File.WriteAllText(Path.Combine(dir, "profils", "casse.json"), "{ pas du json");
            var errors = new List<string>();
            Assert.Equal(3, store.LoadAll(errors).Count);
            Assert.Equal(1, errors.Count);

            store.Delete(p.Id);
            Assert.Equal(2, store.LoadAll().Count);
            Assert.True(store.RestoreDefaults().Count >= 10);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void LegacyDataFolderIsMigrated()
    {
        var dir = TempDir();
        try
        {
            var legacy = Path.Combine(dir, DataPaths.LegacyFolderName);
            var root = Path.Combine(dir, "G-HubClick");
            Directory.CreateDirectory(Path.Combine(legacy, "profils"));
            File.WriteAllText(Path.Combine(legacy, "profils", "p.json"), "{}");
            Assert.True(DataPaths.MigrateLegacy(legacy, root));
            Assert.True(File.Exists(Path.Combine(root, "profils", "p.json")), "Profils déplacés");
            Assert.False(Directory.Exists(legacy), "Ancien dossier retiré");
            Assert.False(DataPaths.MigrateLegacy(legacy, root), "Pas de seconde migration");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void PresetsAreValidAndRoundTrip()
    {
        foreach (var p in PresetProfiles.Create())
        {
            foreach (var l in p.Lighting.Layers) Assert.True(EffectLibrary.Find(l.EffectId) != null, l.EffectId);
            var back = Json.Deserialize<Profile>(Json.Serialize(p))!;
            Assert.Equal(p.Name, back.Name);
            Assert.Equal(p.Lighting.Layers.Count, back.Lighting.Layers.Count);
        }
    }

    [Test]
    public static void SettingsDefaultsAndCorruption()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "parametres.json");
            var store = new SettingsStore(path);
            var s = store.Load(out var err);
            Assert.Equal(null, err);
            Assert.Equal(6, s.Hotkeys.Count);
            s.TargetFps = 500;
            store.Save(s);
            Assert.Equal(60, store.Load(out _).TargetFps);
            File.WriteAllText(path, "{{{");
            var recovered = store.Load(out err);
            Assert.True(err != null && File.Exists(path + ".corrompu"));
            Assert.Equal(30, recovered.TargetFps);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void ScheduleRanges()
    {
        var day = new ScheduleEntry { Start = "09:00", End = "17:00", Days = { } };
        day.Days.Clear();
        day.Days.Add(DayOfWeek.Monday);
        var monday = new DateTime(2026, 12, 21); // lundi
        Assert.True(day.IsActive(monday.AddHours(10)));
        Assert.False(day.IsActive(monday.AddHours(18)));
        Assert.False(day.IsActive(monday.AddDays(1).AddHours(10)));

        var night = new ScheduleEntry { Start = "22:00", End = "02:00" };
        night.Days.Clear();
        night.Days.Add(DayOfWeek.Monday);
        Assert.True(night.IsActive(monday.AddHours(23)));
        Assert.True(night.IsActive(monday.AddDays(1).AddHours(1))); // mardi 1 h appartient à lundi soir
        Assert.False(night.IsActive(monday.AddHours(1)));
        Assert.False(ScheduleEntry.TryParseTime("25:00", out _));
    }

    [Test]
    public static void ResolverPriorities()
    {
        var game = new Profile { Id = "jeu", Name = "Jeu", Applications = { "game.exe" } };
        var night = new Profile { Id = "nuit", Name = "Nuit" };
        var manual = new Profile { Id = "manuel", Name = "Manuel" };
        var profiles = new List<Profile> { game, night, manual };
        var settings = new AppSettings();
        settings.Schedule.Add(new ScheduleEntry { ProfileId = "nuit", Start = "20:00", End = "23:00" });
        var evening = new DateTime(2026, 12, 21, 21, 0, 0);

        Assert.Equal("jeu", ProfileResolver.Resolve(profiles, settings, "GAME.exe", evening, "manuel").ProfileId);
        Assert.Equal("nuit", ProfileResolver.Resolve(profiles, settings, "explorer.exe", evening, "manuel").ProfileId);
        Assert.Equal("manuel", ProfileResolver.Resolve(profiles, settings, "explorer.exe", evening.AddHours(-10), "manuel").ProfileId);
        settings.AutoSwitchByApplication = false;
        Assert.Equal(ProfileReason.Planification, ProfileResolver.Resolve(profiles, settings, "game.exe", evening, "manuel").Reason);
    }

    [Test]
    public static void HotkeyParsing()
    {
        Assert.True(HotkeyParser.TryParse("Ctrl+Alt+L", out var mods, out var key));
        Assert.Equal(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, mods);
        Assert.Equal("L", key);
        Assert.False(HotkeyParser.TryParse("L", out _, out _));
        Assert.False(HotkeyParser.TryParse("Ctrl+Alt", out _, out _));
        Assert.False(HotkeyParser.TryParse("Hyper+L", out _, out _));
        Assert.Equal("Ctrl+Shift+F5", HotkeyParser.Format(HotkeyModifiers.Shift | HotkeyModifiers.Ctrl, "F5"));
    }

    [Test]
    public static void KeyboardActivityPrivacyAndSpeed()
    {
        var k = new KeyboardActivity();
        for (int i = 0; i < 12; i++) k.RegisterPress(i % 5, i * 0.25);
        var s = k.Snapshot(3.0);
        Assert.Near(4, s.TypingSpeed, 0.01); // 12 frappes / 3 s
        Assert.True(s.Recent.All(r => r.ZoneIndex is >= 0 and < 5), "Seules des zones sont conservées");
        Assert.Near(0, k.Snapshot(10).TypingSpeed, 1e-9);
        k.RegisterPress(9, 1); // zone invalide ignorée
        Assert.Equal(12L, k.Snapshot(10).TotalPresses);
    }
}
