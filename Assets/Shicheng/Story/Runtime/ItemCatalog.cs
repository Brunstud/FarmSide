using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// B2: story item ids -&gt; how to recognise them in the scene (name fragments / tags, see <see cref="ItemRules"/>) and
    /// how she holds them (offset in her hand, optional prop prefab for "hold &lt;id&gt;").
    /// Used by "receive &lt;itemId&gt;" (which object the player is handing over), "hold &lt;id&gt;" and (P1-a patch) by
    /// NpcDirector to tell which item the player's XR interactors hold (held.&lt;id&gt;, item_pickup / item_drop).
    /// An entry with no name fragment and no tag never matches: Validate Item Catalog lists them so they get filled in.
    /// Loaded from Resources/FarmSideItemCatalog (FarmSide/Tools/Build/Story/Create Item Catalog); without that asset the
    /// built-in defaults below are used, so nothing has to be wired in a scene.
    /// </summary>
    [CreateAssetMenu(menuName = "FarmSide/Story/Item Catalog", fileName = "FarmSideItemCatalog")]
    public sealed class ItemCatalog : ScriptableObject
    {
        public const string ResourceName = "FarmSideItemCatalog";

        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Story id (receive tea_cup / hold tea_cup / gift:tea_cup).")]
            public string id = "";
            public string displayName = "";
            [Tooltip("The object (or a parent) name contains one of these (case-insensitive; spaces, '_' and '-' ignored).")]
            public string[] nameContains = new string[0];
            [Tooltip("Names containing one of these never match (e.g. 'cupboard' for a cup).")]
            public string[] excludeContains = new string[0];
            [Tooltip("Or the object has one of these tags.")]
            public string[] tags = new string[0];
            [Tooltip("Local offset of the item in her hand (relative to the hand hold point).")]
            public Vector3 holdPosition = Vector3.zero;
            public Vector3 holdEuler = Vector3.zero;
            [Tooltip("Prop spawned by 'hold <id>' when no scene object is given (optional).")]
            public GameObject prefab;
        }

        public List<Entry> items = new List<Entry>();

        static ItemCatalog cached;

        /// <summary>Resources/FarmSideItemCatalog, or an in-memory catalog with the defaults.</summary>
        public static ItemCatalog Active
        {
            get
            {
                if (cached != null) return cached;
                cached = Resources.Load<ItemCatalog>(ResourceName);
                if (cached == null)
                {
                    cached = CreateInstance<ItemCatalog>();
                    cached.name = "ItemCatalog (defaults)";
                    cached.items = Defaults();
                }
                return cached;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cached = null;

        /// <summary>
        /// Built-in rules. P1-a patch: the key items (KuriStateSystem 3.5: hand_mirror from Day 3, fuse, study_key, gate_key,
        /// old_door_key) and the gift foods. gate_key and old_door_key have no rule yet (the scene objects belong to teammates):
        /// Validate Item Catalog asks for them.
        /// </summary>
        public static List<Entry> Defaults() => new List<Entry>
        {
            new Entry { id = "hand_mirror", displayName = "Hand mirror", nameContains = new[] { "handmirror", "mirror" } },
            new Entry { id = "fuse", displayName = "Fuse", nameContains = new[] { "fuse" }, excludeContains = new[] { "fusebox", "fuseslot", "fusesocket", "fuseinbox", "fusefeedback" } },
            new Entry { id = "study_key", displayName = "Study key", nameContains = new[] { "studykey", "study_key" } },
            new Entry { id = "gate_key", displayName = "Gate key", nameContains = new[] { "gatekey" } },
            new Entry { id = "old_door_key", displayName = "Old door key", nameContains = new[] { "olddoorkey" } },
            new Entry { id = "tea_cup", displayName = "Tea cup", nameContains = new[] { "teacup", "tea_cup", "cup", "mug" }, excludeContains = new[] { "cupboard" } },
            new Entry { id = "carrot", displayName = "Carrot", nameContains = new[] { "carrot" } },
            new Entry { id = "tomato", displayName = "Tomato", nameContains = new[] { "tomato" } },
            new Entry { id = "kettle", displayName = "Kettle", nameContains = new[] { "kettle" } },
            new Entry { id = "flower", displayName = "Flower", nameContains = new[] { "flower" } },
            new Entry { id = "knife", displayName = "Knife", nameContains = new[] { "knife" } },
        };

        /// <summary>True when the entry has no name fragment and no tag (it can never match an object).</summary>
        public static bool HasNoRule(Entry e)
        {
            if (e == null) return true;
            foreach (var n in e.nameContains ?? new string[0]) if (!string.IsNullOrWhiteSpace(n)) return false;
            foreach (var t in e.tags ?? new string[0]) if (!string.IsNullOrWhiteSpace(t)) return false;
            return true;
        }

        public Entry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var e in items)
                if (e != null && e.id == id) return e;
            return null;
        }

        /// <summary>Does this object (or a parent, up to the scene root) look like the item?</summary>
        public bool Is(GameObject go, string id)
        {
            var e = Find(id);
            return e != null && go != null && Matches(go, e);
        }

        /// <summary>First entry the object matches, or null.</summary>
        public Entry Identify(GameObject go)
        {
            if (go == null) return null;
            foreach (var e in items)
                if (e != null && Matches(go, e)) return e;
            return null;
        }

        static bool Matches(GameObject go, Entry e)
        {
            var names = new List<string>();
            for (var t = go.transform; t != null && names.Count < 4; t = t.parent) names.Add(t.name);
            string tag;
            try { tag = go.tag; }
            catch (UnityException) { tag = null; }
            return ItemRules.Matches(names, tag, e.nameContains, e.tags, ExcludesOf(e));
        }

        /// <summary>
        /// G: teammates' scene objects whose names contain an item's fragment but are not the item (always excluded, on top
        /// of the asset's excludeContains, so an older catalog asset is safe too): Yunfan's hidden GateKey_StandIn and the
        /// GateKeySpot anchor, Zijian's OldDoorKeyPedestal / OldDoorKeySpot, the MirrorNote / MirrorSpot by the fireplace.
        /// </summary>
        static readonly Dictionary<string, string[]> BuiltInExcludes = new Dictionary<string, string[]>
        {
            ["gate_key"] = new[] { "standin", "gatekeyspot" },
            ["old_door_key"] = new[] { "pedestal", "olddoorkeyspot" },
            ["hand_mirror"] = new[] { "mirrornote", "mirrorspot" },
        };

        static readonly Dictionary<Entry, IList<string>> excludeCache = new Dictionary<Entry, IList<string>>();

        static IList<string> ExcludesOf(Entry e)
        {
            if (e == null || string.IsNullOrEmpty(e.id) || !BuiltInExcludes.TryGetValue(e.id, out var extra)) return e?.excludeContains;
            if (excludeCache.TryGetValue(e, out var cached)) return cached;
            var list = new List<string>(e.excludeContains ?? new string[0]);
            foreach (var x in extra) if (!list.Contains(x)) list.Add(x);
            excludeCache[e] = list;
            return list;
        }
    }
}
