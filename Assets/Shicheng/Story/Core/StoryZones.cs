using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story
{
    /// <summary>
    /// P1-a patch: one story zone (a room-sized 3D area placed under Shicheng_NPC/StoryZones, StoryPoints.md "StoryZones").
    /// The player is inside when the head camera's world position is inside any of the zone's boxes (3D, including Y, so
    /// the basement and the room above do not mix).
    /// </summary>
    [Serializable]
    public sealed class StoryZoneDef
    {
        public string id;
        [Tooltip("Suspicion written when she catches the player in this zone (only for forbidden zones).")]
        public float severity;
        [Tooltip("A place she never took the player to: being seen here is suspicious (KuriStateSystem 3.5).")]
        public bool forbidden;
        [Tooltip("Raise enter:<id> when the player comes in.")]
        public bool raiseEnter = true;
        [Tooltip("Raise exit:<id> when the player leaves.")]
        public bool raiseExit = true;
        /// <summary>What the zone is for (docs / validation messages).</summary>
        [NonSerialized] public string purpose;

        public StoryZoneDef() { }

        public StoryZoneDef(string id, float severity, bool forbidden, string purpose = null, bool raiseEnter = true, bool raiseExit = true)
        {
            this.id = id;
            this.severity = severity;
            this.forbidden = forbidden;
            this.purpose = purpose;
            this.raiseEnter = raiseEnter;
            this.raiseExit = raiseExit;
        }

        public StoryZoneDef Clone() => new StoryZoneDef(id, severity, forbidden, purpose, raiseEnter, raiseExit);

        /// <summary>Suspicion of being caught here: severity for forbidden zones, 0 otherwise.</summary>
        public float Suspicion => forbidden ? Mathf.Max(0f, severity) : 0f;
    }

    /// <summary>
    /// P1-a patch: the story zones. <see cref="Defaults"/> is the official list (StoryPoints.md "StoryZones" and
    /// StoryMasterOutline section 13 must match it; Setup Story Zones creates these). Scene StoryZone components register
    /// their own values (severity / forbidden / signal switches), which win over the defaults while they are loaded.
    /// </summary>
    public static class StoryZoneCatalog
    {
        /// <summary>Blackboard key prefix: player.in.&lt;zoneId&gt; (read-only, not saved).</summary>
        public const string PlayerInPrefix = "player.in.";

        /// <summary>Mirrors StoryPoints.md "StoryZones" (ZONES block). Change the docs first.</summary>
        public static readonly StoryZoneDef[] Defaults =
        {
            new StoryZoneDef("study", 10f, true, "her study: forbidden; D2-07 enter:study / exit:study; suspicion +10 when she catches you there"),
            new StoryZoneDef("basement", 20f, true, "the basement: forbidden; suspicion +20 when she catches you there"),
            new StoryZoneDef("bedroom", 0f, false, "the player's bedroom: good night and the night-return branch (player.in.bedroom)"),
        };

        static readonly Dictionary<string, List<StoryZoneDef>> registered = new Dictionary<string, List<StoryZoneDef>>(StringComparer.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => registered.Clear();

        /// <summary>A scene zone came in (the same def object must be passed to <see cref="Unregister"/>).</summary>
        public static void Register(StoryZoneDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.id)) return;
            if (!registered.TryGetValue(def.id, out var list)) registered[def.id] = list = new List<StoryZoneDef>();
            if (!list.Contains(def)) list.Add(def);
        }

        public static void Unregister(StoryZoneDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.id) || !registered.TryGetValue(def.id, out var list)) return;
            list.Remove(def);
            if (list.Count == 0) registered.Remove(def.id);
        }

        /// <summary>Tests: forget every scene registration.</summary>
        public static void ClearRegistered() => registered.Clear();

        public static StoryZoneDef DefaultOf(string id)
        {
            foreach (var d in Defaults) if (d.id == id) return d;
            return null;
        }

        /// <summary>The zone's current values: the newest scene registration, else the default, else null.</summary>
        public static StoryZoneDef Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (registered.TryGetValue(id, out var list) && list.Count > 0) return list[list.Count - 1];
            return DefaultOf(id);
        }

        public static bool IsZone(string id) => Find(id) != null;

        /// <summary>Suspicion of being caught in this zone (0 = not forbidden / not a zone).</summary>
        public static float Suspicion(string id) => Find(id)?.Suspicion ?? 0f;

        public static bool IsForbidden(string id) => Find(id)?.forbidden ?? false;

        /// <summary>Default ids followed by scene-only ids.</summary>
        public static List<string> KnownIds()
        {
            var ids = new List<string>();
            foreach (var d in Defaults) ids.Add(d.id);
            foreach (var id in registered.Keys) if (!ids.Contains(id)) ids.Add(id);
            return ids;
        }

        public static string PlayerInKey(string id) => PlayerInPrefix + id;
    }

    /// <summary>P1-a patch: the 3D box test of a story zone (in the box's local space, Y included).</summary>
    public static class StoryZoneMath
    {
        public static bool InsideLocalBox(Vector3 localPoint, Vector3 center, Vector3 size)
        {
            Vector3 d = localPoint - center;
            return Mathf.Abs(d.x) <= Mathf.Abs(size.x) * 0.5f && Mathf.Abs(d.y) <= Mathf.Abs(size.y) * 0.5f &&
                   Mathf.Abs(d.z) <= Mathf.Abs(size.z) * 0.5f;
        }
    }

    /// <summary>
    /// P1-a patch: per-zone enter / exit debounce. A change of the raw "inside" sample is accepted only after it held for
    /// <see cref="Hysteresis"/> seconds (0.3 s). A zone that is no longer sampled (scene unloaded) exits at once.
    /// </summary>
    public sealed class ZoneTracker
    {
        public float Hysteresis = 0.3f;

        sealed class ZoneState
        {
            public bool Inside;
            public double PendingSince = double.NaN;
        }

        readonly Dictionary<string, ZoneState> states = new Dictionary<string, ZoneState>(StringComparer.Ordinal);
        readonly Dictionary<string, bool> merged = new Dictionary<string, bool>(StringComparer.Ordinal);
        readonly List<string> scratch = new List<string>();

        public bool IsInside(string id) => id != null && states.TryGetValue(id, out var s) && s.Inside;

        /// <summary>Zones the player is in (debounced).</summary>
        public IEnumerable<string> Inside
        {
            get
            {
                foreach (var kv in states) if (kv.Value.Inside) yield return kv.Key;
            }
        }

        /// <summary>
        /// One frame: raw samples (zone id, head inside; several samples of one id are OR-ed). Appends the accepted
        /// changes (id, now inside) to <paramref name="changes"/>.
        /// </summary>
        public void Step(IEnumerable<KeyValuePair<string, bool>> samples, double now, List<KeyValuePair<string, bool>> changes)
        {
            merged.Clear();
            if (samples != null)
                foreach (var s in samples)
                {
                    if (string.IsNullOrEmpty(s.Key)) continue;
                    merged[s.Key] = (merged.TryGetValue(s.Key, out var v) && v) || s.Value;
                }

            // Zones that disappeared: leave immediately.
            scratch.Clear();
            foreach (var kv in states) if (!merged.ContainsKey(kv.Key)) scratch.Add(kv.Key);
            foreach (var id in scratch)
            {
                if (states[id].Inside) changes?.Add(new KeyValuePair<string, bool>(id, false));
                states.Remove(id);
            }

            foreach (var kv in merged)
            {
                if (!states.TryGetValue(kv.Key, out var st)) states[kv.Key] = st = new ZoneState();
                if (kv.Value == st.Inside)
                {
                    st.PendingSince = double.NaN;
                    continue;
                }
                if (double.IsNaN(st.PendingSince)) st.PendingSince = now;
                if (now - st.PendingSince >= Hysteresis - 1e-4)   // tolerance: 0.3f is slightly above 0.3
                {
                    st.Inside = kv.Value;
                    st.PendingSince = double.NaN;
                    changes?.Add(new KeyValuePair<string, bool>(kv.Key, kv.Value));
                }
            }
        }

        public void Clear() => states.Clear();
    }

    /// <summary>
    /// P1-a patch: which items the player holds, from the XR interactors' selections (identified with ItemCatalog), turned
    /// into item_pickup:&lt;id&gt; / item_drop:&lt;id&gt; signals. A signal is skipped when held.&lt;id&gt; already says so (a
    /// teammate's interaction sent it), so the story never sees the same pickup twice from both sources.
    /// </summary>
    public sealed class HeldItemTracker
    {
        readonly HashSet<string> held = new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> scratch = new List<string>();

        public IReadOnlyCollection<string> Held => held;

        /// <summary>
        /// One frame: the ids held now. <paramref name="boardHeld"/> = the current held.&lt;id&gt; value (null = unknown).
        /// Appends the signals to raise.
        /// </summary>
        public void Step(IEnumerable<string> heldNow, Func<string, bool?> boardHeld, List<string> signals)
        {
            scratch.Clear();
            if (heldNow != null)
                foreach (var id in heldNow)
                    if (!string.IsNullOrEmpty(id) && !scratch.Contains(id)) scratch.Add(id);

            foreach (var id in scratch)
            {
                if (!held.Add(id)) continue;
                if (boardHeld?.Invoke(id) == true) continue;   // already known as held (teammate's signal)
                signals?.Add(SignalMemory.PickupPrefix + id);
            }
            var dropped = new List<string>();
            foreach (var id in held) if (!scratch.Contains(id)) dropped.Add(id);
            foreach (var id in dropped)
            {
                held.Remove(id);
                if (boardHeld?.Invoke(id) == false) continue;   // already known as dropped
                signals?.Add(SignalMemory.DropPrefix + id);
            }
        }

        public void Clear() => held.Clear();
    }

    /// <summary>
    /// P1-a patch (KuriStateSystem 3.3 / 6): the affection of the running game. It survives identity changes, Restart,
    /// Farm Life and ending B, and is not written to disk (a new launch starts again at the configured start value, 20).
    /// <see cref="Run"/> is the process-wide memory the NPC director attaches; tests use their own instances.
    /// </summary>
    public sealed class AffectionMemory
    {
        public static readonly AffectionMemory Run = new AffectionMemory();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Run.Clear();

        public bool HasValue { get; private set; }
        public float Value { get; private set; }

        public void Store(float value)
        {
            Value = Mathf.Clamp(value, 0f, 100f);
            HasValue = true;
        }

        public void Clear()
        {
            HasValue = false;
            Value = 0f;
        }
    }

    /// <summary>Why affection is about to change (for a future policy that may lower it).</summary>
    public enum AffectionChange { Grow, Script }

    /// <summary>
    /// P1-a patch: decides the new affection for a proposed change. The current rule (<see cref="GrowOnlyAffectionPolicy"/>)
    /// only lets it grow; a future rule that may lower it (KuriStateSystem 3.3) plugs in here.
    /// </summary>
    public interface IAffectionPolicy
    {
        float Apply(float current, float proposed, AffectionChange change);
    }

    public sealed class GrowOnlyAffectionPolicy : IAffectionPolicy
    {
        public static readonly GrowOnlyAffectionPolicy Instance = new GrowOnlyAffectionPolicy();
        public float Apply(float current, float proposed, AffectionChange change) => Mathf.Max(current, proposed);
    }
}
