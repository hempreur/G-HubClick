using System;
using System.Collections.Generic;
using System.Linq;
using GHubClick.Core.Color;

namespace GHubClick.Core.Animation;

/// <summary>Opérations d'édition de la timeline, indépendantes de l'interface (testables).</summary>
public static class AnimationEditing
{
    public static Keyframe AddKeyframe(CustomAnimation anim, int zone, double time, RgbColor color, EasingKind easing = EasingKind.Lineaire)
    {
        var track = anim.Track(zone);
        var k = new Keyframe { Time = Math.Clamp(time, 0, anim.Duration), Color = color.ToHex(), Easing = easing };
        track.Keyframes.Add(k);
        track.Sort();
        return k;
    }

    public static IEnumerable<(AnimationTrack Track, Keyframe Key)> FindKeys(CustomAnimation anim, IEnumerable<string> ids)
    {
        var set = new HashSet<string>(ids);
        foreach (var t in anim.Tracks)
            foreach (var k in t.Keyframes)
                if (set.Contains(k.Id)) yield return (t, k);
    }

    public static int DeleteKeyframes(CustomAnimation anim, IEnumerable<string> ids)
    {
        var set = new HashSet<string>(ids);
        int removed = 0;
        foreach (var t in anim.Tracks) removed += t.Keyframes.RemoveAll(k => set.Contains(k.Id));
        return removed;
    }

    /// <summary>Déplace des images clés dans le temps (bornées à la durée) et éventuellement vers une autre zone.</summary>
    public static void MoveKeyframes(CustomAnimation anim, IEnumerable<string> ids, double deltaTime, int deltaZone = 0)
    {
        var items = FindKeys(anim, ids).ToList();
        if (items.Count == 0) return;
        double minT = items.Min(i => i.Key.Time), maxT = items.Max(i => i.Key.Time);
        deltaTime = Math.Clamp(deltaTime, -minT, anim.Duration - maxT);
        int minZ = items.Min(i => i.Track.Zone), maxZ = items.Max(i => i.Track.Zone);
        deltaZone = Math.Clamp(deltaZone, 1 - minZ, 5 - maxZ);
        foreach (var (track, key) in items)
        {
            key.Time += deltaTime;
            if (deltaZone != 0)
            {
                track.Keyframes.Remove(key);
                anim.Track(track.Zone + deltaZone).Keyframes.Add(key);
            }
        }
        foreach (var t in anim.Tracks) t.Sort();
    }

    /// <summary>Duplique des images clés avec un décalage temporel ; retourne les identifiants des copies.</summary>
    public static List<string> DuplicateKeyframes(CustomAnimation anim, IEnumerable<string> ids, double offset)
    {
        var created = new List<string>();
        foreach (var (track, key) in FindKeys(anim, ids).ToList())
        {
            var copy = key.Clone();
            copy.Id = Guid.NewGuid().ToString("N");
            copy.Time = Math.Clamp(key.Time + offset, 0, anim.Duration);
            track.Keyframes.Add(copy);
            created.Add(copy.Id);
        }
        foreach (var t in anim.Tracks) t.Sort();
        return created;
    }

    /// <summary>Copie le contenu d'une piste vers une autre.</summary>
    public static void CopyTrack(CustomAnimation anim, int fromZone, int toZone)
    {
        if (fromZone == toZone) return;
        var src = anim.Track(fromZone);
        var dst = anim.Track(toZone);
        dst.Keyframes = src.Keyframes.Select(k => { var c = k.Clone(); c.Id = Guid.NewGuid().ToString("N"); return c; }).ToList();
    }

    /// <summary>Modifie la durée ; les images clés peuvent être mises à l'échelle proportionnellement.</summary>
    public static void SetDuration(CustomAnimation anim, double duration, bool scaleKeys)
    {
        duration = Math.Clamp(duration, CustomAnimation.MinDuration, CustomAnimation.MaxDuration);
        double ratio = duration / anim.Duration;
        foreach (var t in anim.Tracks)
            foreach (var k in t.Keyframes)
                k.Time = Math.Clamp(scaleKeys ? k.Time * ratio : k.Time, 0, duration);
        foreach (var o in anim.Overlays)
        {
            o.Start = Math.Clamp(scaleKeys ? o.Start * ratio : o.Start, 0, duration);
            o.End = Math.Clamp(scaleKeys ? o.End * ratio : o.End, o.Start, duration);
        }
        anim.Duration = duration;
        foreach (var t in anim.Tracks) t.Sort();
    }

    /// <summary>Duplique une animation entière sous un nouveau nom et de nouveaux identifiants.</summary>
    public static CustomAnimation DuplicateAnimation(CustomAnimation anim)
    {
        var copy = anim.Clone();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name = anim.Name + " (copie)";
        foreach (var t in copy.Tracks)
            foreach (var k in t.Keyframes) k.Id = Guid.NewGuid().ToString("N");
        foreach (var o in copy.Overlays) o.Id = Guid.NewGuid().ToString("N");
        return copy;
    }
}

/// <summary>Historique annuler / rétablir basé sur des instantanés sérialisés.</summary>
public sealed class UndoRedoStack
{
    private readonly int _capacity;
    private readonly LinkedList<string> _undo = new();
    private readonly Stack<string> _redo = new();

    public UndoRedoStack(int capacity = 200) => _capacity = capacity;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Mémorise l'état AVANT une modification.</summary>
    public void Push(string stateBeforeChange)
    {
        if (_undo.Count > 0 && _undo.Last!.Value == stateBeforeChange) return;
        _undo.AddLast(stateBeforeChange);
        while (_undo.Count > _capacity) _undo.RemoveFirst();
        _redo.Clear();
    }

    public string? Undo(string currentState)
    {
        if (_undo.Count == 0) return null;
        var s = _undo.Last!.Value;
        _undo.RemoveLast();
        _redo.Push(currentState);
        return s;
    }

    public string? Redo(string currentState)
    {
        if (_redo.Count == 0) return null;
        var s = _redo.Pop();
        _undo.AddLast(currentState);
        return s;
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }
}
