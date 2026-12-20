using System;
using System.Collections.Generic;
using RgbFusion.Core.Color;
using RgbFusion.Core.Effects;
using RgbFusion.Core.Layout;

namespace RgbFusion.Core.Composition;

/// <summary>
/// Calcule la couleur des cinq zones à partir d'une pile de calques. Conserve l'état des effets
/// (par identifiant de calque) pour que la modification d'un paramètre ne réinitialise pas l'animation.
/// </summary>
public sealed class Compositor
{
    private sealed class Slot
    {
        public required string EffectId;
        public required EffectRenderer Renderer;
        public required double StartTime;
        public Dictionary<string, string>? ParamSource;
        public ParameterValues? Values;
        public bool Seen;
    }

    private readonly Dictionary<string, Slot> _slots = new();
    private readonly RgbColor[] _layerBuffer = new RgbColor[G213Layout.ZoneCount];
    private readonly Random _random;
    private double _lastNow = double.NaN;

    public Compositor(int seed = 0)
    {
        _random = seed == 0 ? new Random() : new Random(seed);
    }

    /// <summary>Réinitialise tous les effets (redémarrage des animations).</summary>
    public void Reset() => _slots.Clear();

    /// <summary>Entrées (audio, écran, clavier, capteurs) nécessaires à une pile de calques.</summary>
    public static EffectInputs RequiredInputs(LightingSetup setup, IAnimationLookup? animations = null)
    {
        var inputs = EffectInputs.None;
        foreach (var l in setup.Layers)
        {
            if (!l.Enabled) continue;
            var d = EffectLibrary.Find(l.EffectId);
            if (d != null) inputs |= d.Inputs;
            if (l.EffectId == EffectLibrary.AnimationId && animations != null
                && l.Parameters.TryGetValue("animation", out var id))
            {
                var anim = animations.Find(id);
                if (anim != null)
                    foreach (var o in anim.Overlays)
                        inputs |= EffectLibrary.Find(o.EffectId)?.Inputs ?? EffectInputs.None;
            }
        }
        return inputs;
    }

    /// <summary>Rend une image complète. <paramref name="context"/> doit contenir les entrées (audio, écran...).</summary>
    public void Render(LightingSetup setup, EffectContext context, double now, Span<RgbColor> output)
    {
        if (output.Length < G213Layout.ZoneCount) throw new ArgumentException("Tampon de sortie trop petit.", nameof(output));
        double dt = double.IsNaN(_lastNow) ? 1.0 / 30 : Math.Clamp(now - _lastNow, 0, 0.5);
        _lastNow = now;

        for (int i = 0; i < G213Layout.ZoneCount; i++) output[i] = RgbColor.Black;
        foreach (var s in _slots.Values) s.Seen = false;

        context.Now = now;
        context.DeltaTime = dt;
        context.Random = _random;

        foreach (var layer in setup.Layers)
        {
            if (!layer.Enabled || layer.Opacity <= 0) continue;
            var descriptor = EffectLibrary.Find(layer.EffectId);
            if (descriptor is null) continue;

            if (!_slots.TryGetValue(layer.Id, out var slot) || slot.EffectId != layer.EffectId)
            {
                slot = new Slot { EffectId = layer.EffectId, Renderer = descriptor.Factory(), StartTime = now };
                _slots[layer.Id] = slot;
            }
            slot.Seen = true;
            if (!ReferenceEquals(slot.ParamSource, layer.Parameters) || slot.Values is null)
            {
                slot.ParamSource = layer.Parameters;
                slot.Values = descriptor.CreateValues(layer.Parameters);
            }

            context.Time = now - slot.StartTime;
            Span<RgbColor> buffer = _layerBuffer;
            for (int i = 0; i < buffer.Length; i++) buffer[i] = RgbColor.Black;
            try
            {
                slot.Renderer.Render(context, slot.Values, buffer);
            }
            catch (Exception)
            {
                // Un effet défaillant ne doit jamais interrompre le moteur : son calque est ignoré pour cette image.
                continue;
            }

            for (int i = 0; i < G213Layout.ZoneCount; i++)
            {
                if (!layer.AppliesToZone(i)) continue;
                output[i] = Blending.Blend(output[i], buffer[i], layer.Blend, layer.Opacity);
            }
        }

        // Purge des calques supprimés.
        List<string>? dead = null;
        foreach (var kv in _slots)
            if (!kv.Value.Seen) (dead ??= new List<string>()).Add(kv.Key);
        if (dead != null) foreach (var k in dead) _slots.Remove(k);

        double brightness = Math.Clamp(setup.Brightness, 0, 1);
        for (int i = 0; i < G213Layout.ZoneCount; i++)
            output[i] = setup.IsZoneEnabled(i) ? output[i].Scale(brightness) : RgbColor.Black;
    }
}
