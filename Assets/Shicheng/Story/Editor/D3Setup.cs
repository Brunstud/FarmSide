using System.Collections.Generic;
using System.Linq;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// D3-C / D3-D setup commands (kuri_social.story is registered together with the C scripts). Both are idempotent and only add what is missing (nothing is removed or moved):
    ///   FarmSide/Tools/Build/Story/Register Day 3 Scripts   - d3_main.story / d3_tea.story / kuri_social.story / ending_b.story (session E) into FarmNpcContent (the default
    ///        content of the farm NPC) and into any open-scene NpcDirector that already lists day2.story.
    ///   FarmSide/Tools/Build/Story/Add Day 3 Props          - Prefabs/D3_Knife (placeholder blade) and the ItemCatalog knife prefab.
    ///        The danger tea uses the one scene cup (tea_cup); an old Prefabs/D3_DangerousTea is only reported, never touched.
    /// </summary>
    public static class D3Setup
    {
        const string DataScripts = "Assets/Shicheng/Story/Data/Scripts/";
        const string ContentAsset = "Assets/Shicheng/Story/Resources/FarmNpcContent.asset";
        const string CatalogAsset = "Assets/Shicheng/Story/Resources/FarmSideItemCatalog.asset";
        const string PrefabFolder = "Assets/Shicheng/Prefabs";
        // V0.3 P2: menu.story (every Menu line; read by id in the Menu scene) is registered with them.
        // Session E: ending_b.story (Ending B lines, ending_b_house, the Farm Life reactions) rides along with the Day 3 scripts.
        static readonly string[] D3Scripts = { "d3_main.story", "d3_tea.story", "kuri_social.story", "ending_b.story", "menu.story" };

        // ------------------------------------------------------------------ scripts

        [MenuItem("FarmSide/Tools/Build/Story/Register Day 3 Scripts", false, 1022)]
        static void RegisterScripts()
        {
            var assets = new List<TextAsset>();
            foreach (var file in D3Scripts)
            {
                var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(DataScripts + file);
                if (asset == null) { Debug.LogError($"[Story] {DataScripts}{file} is not imported as a TextAsset yet (let Unity import it, then run again)."); return; }
                assets.Add(asset);
            }

            int added = 0;
            var content = AssetDatabase.LoadAssetAtPath<FarmNpcContent>(ContentAsset);
            if (content != null) added += AddMissing(new SerializedObject(content), content, "scripts", assets);
            else Debug.LogWarning($"[Story] {ContentAsset} not found: the default farm content was not changed.");

            // NpcDirectors authored in open scenes (only those that already run the story: they list day2.story)
            foreach (var director in Object.FindObjectsByType<NpcDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (director.scripts == null || !director.scripts.Any(s => s != null && s.name == "day2")) continue;
                int n = AddMissing(new SerializedObject(director), director, "scripts", assets);
                if (n > 0) Debug.Log($"[Story] {n} Day 3 script(s) added to NpcDirector '{director.name}' — save the scene.", director);
                added += n;
            }

            AssetDatabase.SaveAssets();
            Debug.Log(added == 0
                ? "[Story] Day 3 scripts are already registered."
                : $"[Story] Registered {added} Day 3 script slot(s): {string.Join(", ", D3Scripts)}.");
        }

        static int AddMissing(SerializedObject so, Object owner, string arrayName, List<TextAsset> wanted)
        {
            var array = so.FindProperty(arrayName);
            if (array == null || !array.isArray) return 0;
            var have = new HashSet<Object>();
            for (int i = 0; i < array.arraySize; i++) have.Add(array.GetArrayElementAtIndex(i).objectReferenceValue);
            int added = 0;
            Undo.RecordObject(owner, "Register Day 3 Scripts");
            foreach (var asset in wanted)
            {
                if (have.Contains(asset)) continue;
                array.InsertArrayElementAtIndex(array.arraySize);
                array.GetArrayElementAtIndex(array.arraySize - 1).objectReferenceValue = asset;
                added++;
            }
            if (added > 0)
            {
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(owner);
            }
            return added;
        }

        // ------------------------------------------------------------------ props

        [MenuItem("FarmSide/Tools/Build/Story/Add Day 3 Props", false, 1023)]
        static void AddProps()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Shicheng", "Prefabs");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/D3_DangerousTea.prefab") != null)
                Debug.Log("[Story] Prefabs/D3_DangerousTea (+ its catalog entry tea_dangerous) is no longer used: the danger tea uses the scene's TeaCup (tea_cup). Delete it by hand when you like.");
            var knifePrefab = EnsurePrefab(PrefabFolder + "/D3_Knife.prefab", MakeKnife, new Color(0.7f, 0.72f, 0.78f));

            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(CatalogAsset);
            if (catalog == null)
            {
                Debug.LogWarning($"[Story] {CatalogAsset} not found: run FarmSide/Tools/Build/Story/Create Item Catalog first, then this command again.");
                return;
            }
            Undo.RecordObject(catalog, "Add Day 3 Props");
            var changes = new List<string>();
            foreach (var missing in ItemCatalog.Defaults().Where(d => d.id == "knife" && catalog.Find(d.id) == null))
            {
                catalog.items.Add(missing);
                changes.Add("entry " + missing.id);
            }
            var knife = catalog.Find("knife");
            if (knife != null && knife.prefab == null && knifePrefab != null) { knife.prefab = knifePrefab; changes.Add("knife prefab"); }
            if (changes.Count > 0)
            {
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
            }
            Debug.Log(changes.Count == 0
                ? "[Story] Day 3 props are already in place."
                : $"[Story] Day 3 props: {string.Join(", ", changes)}. Tune holdPosition / holdEuler of the knife in the ItemCatalog so they sit in her palm.", catalog);
        }

        /// <summary>
        /// G: the old door key the Finale's old door takes (Prefabs/Key.prefab, KeyItem keyId = basement) as "OldDoorKey" in the
        /// open Shicheng_Finale scene, only when no object named like OldDoorKey exists in any open scene (idempotent, Undo).
        /// Where it starts does not matter: at run time TeammateBridge puts it on Zijian's OldDoorKeyPedestal/OldDoorKeySpot.
        /// </summary>
        [MenuItem("FarmSide/Tools/Build/Story/Add Old Door Key", false, 1025)]
        static void AddOldDoorKey()
        {
            for (int s = 0; s < UnityEngine.SceneManagement.SceneManager.sceneCount; s++)
            {
                var open = UnityEngine.SceneManagement.SceneManager.GetSceneAt(s);
                if (!open.isLoaded) continue;
                foreach (var root in open.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        string n = ItemRules.Normalize(t.name);
                        if (n.Contains("olddoorkey") && !n.Contains("pedestal") && !n.Contains("spot"))
                        {
                            Debug.Log($"[Story] Old door key already in the scene: {TeammateBridge.PathOf(t)} ({open.name}). Nothing added.", t);
                            return;
                        }
                    }
            }
            var finale = UnityEngine.SceneManagement.SceneManager.GetSceneByName("Shicheng_Finale");
            if (!finale.IsValid() || !finale.isLoaded)
            {
                Debug.LogWarning("[Story] Open Shicheng_Finale first (FarmSide/Open All Scenes), then run Add Old Door Key again.");
                return;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/Key.prefab");
            if (prefab == null) { Debug.LogWarning("[Story] " + PrefabFolder + "/Key.prefab not found."); return; }
            var key = (GameObject)PrefabUtility.InstantiatePrefab(prefab, finale);
            key.name = "OldDoorKey";
            Undo.RegisterCreatedObjectUndo(key, "Add Old Door Key");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(finale);
            Debug.Log("[Story] Added OldDoorKey (Key.prefab, keyId basement) to Shicheng_Finale. At run time it is moved onto the maze pedestal. Save the scene.", key);
        }

        static GameObject MakeKnife()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "D3_Knife";
            go.transform.localScale = new Vector3(0.025f, 0.012f, 0.22f);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            return go;
        }

        /// <summary>Creates the prefab when the file does not exist (an existing file is never touched). Returns the prefab or null.</summary>
        static GameObject EnsurePrefab(string path, System.Func<GameObject> make, Color color)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var go = make();
            var renderer = go.GetComponentInChildren<MeshRenderer>();
            var material = EnsureMaterial(PrefabFolder + "/" + go.name + ".mat", color);
            if (renderer != null && material != null) renderer.sharedMaterial = material;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            Debug.Log($"[Story] Created placeholder prop prefab: {path}", prefab);
            return prefab;
        }

        /// <summary>One flat-colour material per prop (Prefabs/&lt;prop&gt;.mat), created only when missing.</summary>
        static Material EnsureMaterial(string file, Color color)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(file);
            if (existing != null) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return null;
            var material = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(file) };
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, file);
            return material;
        }
    }
}
