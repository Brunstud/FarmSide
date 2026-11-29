using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// B2: FarmSide/Tools/Build/Story/Create Item Catalog — writes Assets/Shicheng/Story/Resources/FarmSideItemCatalog.asset
    /// with the built-in rules (tea_cup, kettle, hand_mirror, ...) so they can be tuned (name fragments, tags, hand offsets,
    /// prop prefabs). Optional: without the asset the same defaults are used at runtime.
    /// P1-a patch: when the asset exists, the command adds the default entries it is missing (existing entries are never
    /// changed; Undo-able). FarmSide/Tools/Validation/Story/Validate Item Catalog lists entries without any rule (they never
    /// match, e.g. the keys until you fill in their name fragments), duplicates, and suspicious items of NpcStatsConfig
    /// that the catalog does not know.
    /// </summary>
    public static class ItemCatalogMenu
    {
        const string Folder = "Assets/Shicheng/Story/Resources";
        const string AssetPath = Folder + "/" + ItemCatalog.ResourceName + ".asset";
        const string CreateCommand = "FarmSide/Tools/Build/Story/Create Item Catalog";
        const string ValidateCommand = "FarmSide/Tools/Validation/Story/Validate Item Catalog";

        const string LeftHandCommand = "FarmSide/Tools/Build/Story/Fill Left Hand Hold Offsets";

        /// <summary>
        /// V0.2 B04 (Kuri is left-handed): for every entry whose left-hand offsets are not set yet (leftHoldSet off), write the
        /// right-hand offsets mirrored (position x, rotation y / z negated) into holdPositionLeft / holdEulerLeft and tick
        /// leftHoldSet, so they show up for tuning in the Inspector. Entries already set are never touched (idempotent);
        /// one Undo step. Selects the catalog afterwards.
        /// </summary>
        [MenuItem(LeftHandCommand, false, 1021)]
        static void FillLeftHand()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(AssetPath);
            if (catalog == null) { Debug.LogWarning($"[Story] {AssetPath} not found: run {CreateCommand} first."); return; }
            var filled = new List<string>();
            foreach (var e in catalog.items)
            {
                if (e == null || e.leftHoldSet) continue;
                if (filled.Count == 0) Undo.RecordObject(catalog, "Fill Left Hand Hold Offsets");
                ItemCatalog.Entry.Mirror(e.holdPosition, e.holdEuler, out e.holdPositionLeft, out e.holdEulerLeft);
                e.leftHoldSet = true;
                filled.Add($"{e.id} pos {e.holdPositionLeft} rot {e.holdEulerLeft}");
            }
            if (filled.Count > 0) { EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets(); }
            Selection.activeObject = catalog;
            Debug.Log(filled.Count == 0
                ? "[Story] Fill Left Hand Hold Offsets: every entry already has left-hand offsets (nothing changed)."
                : $"[Story] Fill Left Hand Hold Offsets: {filled.Count} entr(ies) filled from the mirrored right hand — tune them in the Inspector (tea_cup, knife first):\n  " + string.Join("\n  ", filled), catalog);
        }

        [MenuItem(CreateCommand, false, 1021)]
        static void Create()
        {
            var existing = AssetDatabase.LoadAssetAtPath<ItemCatalog>(AssetPath);
            if (existing != null)
            {
                Selection.activeObject = existing;
                var missing = ItemCatalog.Defaults().Where(d => existing.Find(d.id) == null).ToList();
                if (missing.Count == 0)
                {
                    Debug.Log($"[Story] Item catalog already has every default item: {AssetPath}", existing);
                }
                else
                {
                    Undo.RecordObject(existing, "Add Default Items");
                    existing.items.AddRange(missing);
                    EditorUtility.SetDirty(existing);
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[Story] Item catalog: added {missing.Count} default item(s): {string.Join(", ", missing.Select(m => m.id))}.", existing);
                }
                Validate(existing);
                return;
            }
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                Directory.CreateDirectory(Folder);
                AssetDatabase.Refresh();
            }
            var catalog = ScriptableObject.CreateInstance<ItemCatalog>();
            catalog.items = ItemCatalog.Defaults();
            AssetDatabase.CreateAsset(catalog, AssetPath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = catalog;
            Debug.Log($"[Story] Item catalog created: {AssetPath} ({catalog.items.Count} items).", catalog);
            Validate(catalog);
        }

        [MenuItem(ValidateCommand, false, 1021)]
        static void ValidateMenu()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(AssetPath);
            if (catalog == null)
            {
                Debug.LogWarning($"[Story] No item catalog at {AssetPath}; the built-in defaults are used. Run {CreateCommand} to tune them.");
                catalog = ScriptableObject.CreateInstance<ItemCatalog>();
                catalog.items = ItemCatalog.Defaults();
            }
            Validate(catalog);
            Selection.activeObject = catalog;
        }

        static void Validate(ItemCatalog catalog)
        {
            int problems = 0;
            var seen = new HashSet<string>();
            foreach (var e in catalog.items)
            {
                if (e == null || string.IsNullOrWhiteSpace(e.id))
                {
                    Debug.LogWarning("[Story] Item catalog: an entry has no id.", catalog);
                    problems++;
                    continue;
                }
                if (!seen.Add(e.id))
                {
                    Debug.LogWarning($"[Story] Item catalog: duplicate id '{e.id}' (the first entry wins).", catalog);
                    problems++;
                }
                if (ItemCatalog.HasNoRule(e))
                {
                    Debug.LogWarning($"[Story] Item catalog: '{e.id}' has no rule yet. Fill in Name Contains (a fragment of the scene " +
                                     "object's name, or a parent's) or Tags, otherwise the player holding it is never noticed.", catalog);
                    problems++;
                }
            }
            // D3-C: the danger tea shares the one scene cup (tea_cup); keys and knife need rules / props from the scene
            var cup = catalog.Find("tea_cup");
            if (cup == null) { Debug.LogWarning("[Story] Item catalog: no 'tea_cup' entry (Day 1 tea and the Day 3 danger tea both hold it).", catalog); problems++; }
            else if (cup.prefab == null)
                Debug.Log("[Story] Item catalog: 'tea_cup' has no prefab: she holds the scene object named like TeaCup (nameContains). Set a prefab if the scene has none.", catalog);
            var knife = catalog.Find("knife");
            if (knife != null && knife.prefab == null)
                Debug.Log("[Story] Item catalog: 'knife' has no prefab: she takes a scene object named like 'knife' if there is one, otherwise run FarmSide/Tools/Build/Story/Add Day 3 Props.", catalog);
            foreach (var keyId in new[] { "gate_key", "old_door_key" })
            {
                var key = catalog.Find(keyId);
                if (key == null || ItemCatalog.HasNoRule(key))
                {
                    Debug.LogWarning($"[Story] Item catalog: '{keyId}' has no name rule: the teammate's key object name must contain '{keyId}' (or add nameContains / a tag), otherwise item_pickup:{keyId} is never raised.", catalog);
                    problems++;
                }
            }
            foreach (var guid in AssetDatabase.FindAssets("t:NpcStatsConfig", new[] { "Assets/Shicheng" }))
            {
                var config = AssetDatabase.LoadAssetAtPath<NpcStatsConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config == null || config.settings?.suspiciousItems == null) continue;
                foreach (var item in config.settings.suspiciousItems)
                    if (item != null && !string.IsNullOrEmpty(item.id) && catalog.Find(item.id) == null)
                    {
                        Debug.LogWarning($"[Story] Item catalog: suspicious item '{item.id}' ({AssetDatabase.GetAssetPath(config)}) is not in the catalog; add it.", catalog);
                        problems++;
                    }
            }
            if (problems == 0) Debug.Log($"[Story] Item catalog OK: {catalog.items.Count} item(s).", catalog);
            else Debug.LogWarning($"[Story] Item catalog: {problems} problem(s) (see above).", catalog);
        }
    }
}
