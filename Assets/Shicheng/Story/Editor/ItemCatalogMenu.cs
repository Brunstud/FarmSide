using System.IO;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// B2: FarmSide/Tools/Build/Story/Create Item Catalog — writes Assets/Shicheng/Story/Resources/FarmSideItemCatalog.asset
    /// with the built-in rules (tea_cup, kettle, hand_mirror, ...) so they can be tuned (name fragments, tags, hand offsets,
    /// prop prefabs). Optional: without the asset the same defaults are used at runtime. Does nothing when it already exists.
    /// </summary>
    public static class ItemCatalogMenu
    {
        const string Folder = "Assets/Shicheng/Story/Resources";
        const string AssetPath = Folder + "/" + ItemCatalog.ResourceName + ".asset";

        [MenuItem("FarmSide/Tools/Build/Story/Create Item Catalog", false, 1021)]
        static void Create()
        {
            var existing = AssetDatabase.LoadAssetAtPath<ItemCatalog>(AssetPath);
            if (existing != null)
            {
                Selection.activeObject = existing;
                Debug.Log($"[Story] Item catalog already exists: {AssetPath}", existing);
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
        }
    }
}
