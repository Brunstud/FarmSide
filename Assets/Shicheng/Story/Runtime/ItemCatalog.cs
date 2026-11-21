using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// B2: story item ids -&gt; how to recognise them in the scene (name fragments / tags, see <see cref="ItemRules"/>) and
    /// how she holds them (offset in her hand, optional prop prefab for "hold &lt;id&gt;").
    /// Used by "receive &lt;itemId&gt;" (which object the player is handing over) and "hold &lt;id&gt;".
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

        /// <summary>Built-in rules for the Day 1-2 items.</summary>
        public static List<Entry> Defaults() => new List<Entry>
        {
            new Entry { id = "tea_cup", displayName = "Tea cup", nameContains = new[] { "teacup", "tea_cup", "cup", "mug" }, excludeContains = new[] { "cupboard" } },
            new Entry { id = "kettle", displayName = "Kettle", nameContains = new[] { "kettle" } },
            new Entry { id = "hand_mirror", displayName = "Hand mirror", nameContains = new[] { "handmirror", "mirror" } },
            new Entry { id = "carrot", displayName = "Carrot", nameContains = new[] { "carrot" } },
            new Entry { id = "tomato", displayName = "Tomato", nameContains = new[] { "tomato" } },
            new Entry { id = "flower", displayName = "Flower", nameContains = new[] { "flower" } },
            new Entry { id = "knife", displayName = "Knife", nameContains = new[] { "knife" } },
        };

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
            return ItemRules.Matches(names, tag, e.nameContains, e.tags, e.excludeContains);
        }
    }
}
