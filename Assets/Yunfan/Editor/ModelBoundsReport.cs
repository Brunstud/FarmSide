using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Yunfan.EditorTools
{
    /// <summary>
    /// Writes the size, pivot offset and child layout of selected asset-pack models to a short
    /// text file outside the project, so furniture can be scaled and placed without opening the models.
    /// </summary>
    public static class ModelBoundsReport
    {
        const string FurnitureFolder = "Assets/Yunfan/Models/KenneyFurniture/";
        const string FoodFolder = "Assets/Yunfan/Models/KenneyFood/";

        static readonly string[] Furniture =
        {
            "kitchenSink", "kitchenStove", "kitchenStoveElectric", "kitchenFridge", "kitchenFridgeLarge",
            "kitchenCabinet", "kitchenCabinetDrawer", "kitchenCabinetUpper", "kitchenCabinetUpperDouble",
            "kitchenCabinetCornerInner", "hoodLarge", "table", "tableCloth", "chair", "chairCushion",
            "trashcan", "toaster", "lampSquareCeiling", "kitchenBar", "bookcaseClosedDoors"
        };

        static readonly string[] Food =
        {
            "carrot", "tomato", "tomato-slice", "cooking-knife", "cooking-knife-chopping", "cutting-board",
            "pot", "pot-lid", "pot-stew", "cooking-spoon", "plate", "plate-dinner", "plate-deep",
            "shaker-salt", "shaker-pepper", "cup-tea", "cup-saucer", "mug", "bowl-soup", "bowl", "knife-block"
        };

        [MenuItem("Tools/Yunfan/Report Model Bounds")]
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("name | size (x y z) | min | max | children");
            foreach (var n in Furniture) Describe(sb, FurnitureFolder + n + ".fbx");
            sb.AppendLine();
            foreach (var n in Food) Describe(sb, FoodFolder + n + ".fbx");

            sb.AppendLine();
            sb.AppendLine("PROBES (top = height y hit from above, rows z max->min, cols x min->max; front = z hit looking along +z, rows y max->min)");
            Probe(sb, FurnitureFolder + "kitchenSink.fbx", true, 10, 10, true);
            Probe(sb, FurnitureFolder + "kitchenStove.fbx", true, 10, 10, true);
            Probe(sb, FurnitureFolder + "kitchenFridge.fbx", false, 8, 12, false);
            Probe(sb, FurnitureFolder + "chair.fbx", true, 5, 5, true);
            Probe(sb, FurnitureFolder + "hoodLarge.fbx", true, 6, 6, true);
            Probe(sb, FoodFolder + "pot.fbx", true, 9, 11, true);
            Probe(sb, FoodFolder + "cup-tea.fbx", true, 7, 9, true);
            Probe(sb, FoodFolder + "cooking-knife.fbx", true, 12, 5, true);
            Probe(sb, FoodFolder + "cooking-spoon.fbx", true, 12, 5, true);
            Probe(sb, FoodFolder + "carrot.fbx", false, 5, 8, true);

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../BuildLogs"));
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "model_bounds.txt");
            File.WriteAllText(file, sb.ToString());
            Debug.Log("[ModelBounds] written " + file);
        }

        static void Describe(StringBuilder sb, string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                sb.AppendLine(Path.GetFileNameWithoutExtension(path) + " | MISSING");
                return;
            }
            var go = Object.Instantiate(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                sb.AppendLine(prefab.name + " | no renderers");
                Object.DestroyImmediate(go);
                return;
            }
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            sb.AppendLine(prefab.name + " | size " + V(b.size) + " | min " + V(b.min) + " | max " + V(b.max)
                          + " | rootScale " + V(go.transform.localScale) + " rootEuler " + V(go.transform.localEulerAngles));
            foreach (var r in renderers)
            {
                var t = r.transform;
                string mats = "";
                foreach (var m in r.sharedMaterials) mats += (m != null ? m.name : "null") + ",";
                sb.AppendLine("    - " + RelPath(t, go.transform) + " pos " + V(t.position) + " euler " + V(t.eulerAngles)
                              + " scale " + V(t.lossyScale) + " bmin " + V(r.bounds.min) + " bmax " + V(r.bounds.max)
                              + " mats " + mats);
            }
            Object.DestroyImmediate(go);
        }

        /// <summary>Samples the surface of a model on a grid, from above or from the front.</summary>
        static void Probe(StringBuilder sb, string path, bool fromTop, int cols, int rows, bool includeDoors)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;
            var go = Object.Instantiate(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var colliders = new System.Collections.Generic.List<MeshCollider>();
            Bounds b = new Bounds();
            bool first = true;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (!includeDoors && mf.name.ToLowerInvariant().StartsWith("door")) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                colliders.Add(mc);
                var rb = mf.GetComponent<Renderer>().bounds;
                if (first) { b = rb; first = false; } else b.Encapsulate(rb);
            }
            Physics.SyncTransforms();
            sb.AppendLine(prefab.name + (fromTop ? " top" : " front") + " bounds min " + V(b.min) + " max " + V(b.max));
            for (int r = 0; r < rows; r++)
            {
                var line = new StringBuilder("   ");
                for (int c = 0; c < cols; c++)
                {
                    float u = (c + 0.5f) / cols, v = 1f - (r + 0.5f) / rows;
                    Ray ray;
                    if (fromTop)
                        ray = new Ray(new Vector3(Mathf.Lerp(b.min.x, b.max.x, u), b.max.y + 1f, Mathf.Lerp(b.min.z, b.max.z, v)), Vector3.down);
                    else
                        ray = new Ray(new Vector3(Mathf.Lerp(b.min.x, b.max.x, u), Mathf.Lerp(b.min.y, b.max.y, v), b.min.z - 1f), Vector3.forward);
                    float best = float.MaxValue;
                    Vector3 point = Vector3.zero;
                    foreach (var mc in colliders)
                        if (mc.Raycast(ray, out var hit, 100f) && hit.distance < best) { best = hit.distance; point = hit.point; }
                    string s = best == float.MaxValue ? "  -- " : (fromTop ? point.y : point.z).ToString("F2", CultureInfo.InvariantCulture).PadLeft(5);
                    line.Append(' ').Append(s);
                }
                sb.AppendLine(line.ToString());
            }
            Object.DestroyImmediate(go);
        }

        static string RelPath(Transform t, Transform root)
        {
            string s = t.name;
            while (t.parent != null && t != root)
            {
                t = t.parent;
                if (t != root) s = t.name + "/" + s;
            }
            return t == root && s == root.name ? "(root)" : s;
        }

        static string V(Vector3 v)
        {
            return v.x.ToString("F3", CultureInfo.InvariantCulture) + " "
                   + v.y.ToString("F3", CultureInfo.InvariantCulture) + " "
                   + v.z.ToString("F3", CultureInfo.InvariantCulture);
        }
    }
}
