using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FarmSide.Finale.EditorTools
{
    /// <summary>
    /// The prop prefabs of the abandoned robot basement (Assets/Shicheng/Finale/Props/*.prefab).
    /// Each prop is ONE GameObject: MeshFilter (Props/Meshes/&lt;name&gt;.asset, one sub-mesh per material) + MeshRenderer
    /// + colliders. To restyle a prop, open its prefab and replace the mesh (and materials): every instance in the
    /// scene follows. Build Finale Scene only creates MISSING prefabs; "Rebuild Prop Prefabs (overwrite)" regenerates all.
    ///   Solid props: BoxColliders, cast shadows, NavMeshModifier = Not Walkable (robots never stand on top of them),
    ///                static (batching, occluder, occludee).
    ///   Details (small parts, stains, pipes, ceiling things, LEDs): no collider, no shadows, NavMeshModifier =
    ///                Ignore From Build, static (batching, occludee).
    /// Pivot conventions: on the floor (y = 0) unless noted; wall props stand on the wall surface with +Z pointing into
    /// the room; ceiling props hang from y = 0 downward.
    /// </summary>
    internal static class FinaleProps
    {
        public const string Folder = FinaleMenus.FinaleFolder + "/Props";
        public const string MeshFolder = Folder + "/Meshes";
        const int NotWalkableArea = 1;

        class Def
        {
            public string Name;
            public string Category;
            public bool Solid;
            public Action<MeshBuilder, FinaleAssets.Set, List<Bounds>> Build;
        }

        static readonly List<Def> Defs = new List<Def>
        {
            new Def { Name = "Pillar", Category = "Structure", Solid = true, Build = Pillar },
            new Def { Name = "WallPilaster", Category = "Structure", Solid = true, Build = WallPilaster },
            new Def { Name = "IBeam", Category = "Structure", Solid = false, Build = IBeam },
            new Def { Name = "PipeRun", Category = "Pipes", Solid = false, Build = PipeRun },
            new Def { Name = "HangingBulb", Category = "Ceiling", Solid = false, Build = HangingBulb },
            new Def { Name = "HangingChain", Category = "Ceiling", Solid = false, Build = HangingChain },
            new Def { Name = "Niche", Category = "Walls", Solid = true, Build = Niche },
            new Def { Name = "Workbench", Category = "Workshop", Solid = true, Build = Workbench },
            new Def { Name = "Pegboard", Category = "Walls", Solid = true, Build = Pegboard },
            new Def { Name = "Crate", Category = "Storage", Solid = true, Build = Crate },
            new Def { Name = "CrateStack", Category = "Storage", Solid = true, Build = null },   // nested Crates
            new Def { Name = "Barrel", Category = "Storage", Solid = true, Build = Barrel },
            new Def { Name = "ConveyorSegment", Category = "Workshop", Solid = true, Build = Conveyor },
            new Def { Name = "FallenCabinet", Category = "Storage", Solid = true, Build = FallenCabinet },
            new Def { Name = "OperatingTable", Category = "Workshop", Solid = true, Build = OperatingTable },
            new Def { Name = "DrainGrate", Category = "Floor", Solid = false, Build = DrainGrate },
            new Def { Name = "OilStain", Category = "Floor", Solid = false, Build = OilStain },
            new Def { Name = "RobotPart_Arm", Category = "RobotParts", Solid = false, Build = RobotArm },
            new Def { Name = "RobotPart_Head", Category = "RobotParts", Solid = false, Build = RobotHead },
            new Def { Name = "RobotPart_Torso", Category = "RobotParts", Solid = false, Build = RobotTorso },
            new Def { Name = "StandbyLED", Category = "LEDs", Solid = false, Build = StandbyLed },
            new Def { Name = "DoorFrame", Category = "Doors", Solid = true, Build = DoorFrame },
        };

        /// <summary>Categories that go under Generated/Details instead of Generated/Props/&lt;category&gt;.</summary>
        public static bool IsDetail(string prefab)
        {
            string c = Category(prefab);
            return c == "Floor" || c == "RobotParts" || c == "LEDs";
        }

        public static string Category(string prefab) => Defs.FirstOrDefault(d => d.Name == prefab)?.Category ?? "Misc";

        public static string PathOf(string prefab) => $"{Folder}/{prefab}.prefab";

        [MenuItem("FarmSide/Tools/Build/Finale/Rebuild Prop Prefabs (overwrite)", false, 1020)]
        public static void RebuildAllMenu()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Prop Prefabs",
                    "重新生成 Finale/Props 下所有道具 prefab 和网格。\n你在 prefab 里替换过的网格 / 材质会被覆盖。继续？", "覆盖", "取消")) return;
            var cfg = FinaleMenus.GetOrCreateConfig();
            BuildAll(cfg, true);
            EditorUtility.DisplayDialog("Rebuild Prop Prefabs", $"已重新生成 {Defs.Count} 个道具 prefab。场景里的实例会自动更新。", "OK");
        }

        /// <summary>Create the prop prefabs (all of them when overwrite, otherwise only the missing ones).</summary>
        public static void BuildAll(FinaleConfig cfg, bool overwrite)
        {
            FinaleMenus.EnsureFolder(MeshFolder);
            var mats = FinaleAssets.Materials(cfg);
            int built = 0;
            // Crate before CrateStack (nested).
            foreach (var d in Defs)
            {
                if (!overwrite && AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(d.Name)) != null) continue;
                if (d.Name == "CrateStack") BuildCrateStack();
                else BuildOne(d, mats);
                built++;
            }
            AssetDatabase.SaveAssets();
            if (built > 0) Debug.Log($"[Finale] {built} prop prefab(s) built in {Folder}.");
        }

        static void BuildOne(Def d, FinaleAssets.Set mats)
        {
            var mb = new MeshBuilder();
            var boxes = new List<Bounds>();
            d.Build(mb, mats, boxes);
            var mesh = MeshBuilder.Save(mb.Build(d.Name, out var used), $"{MeshFolder}/{d.Name}.asset");

            var root = new GameObject(d.Name);
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = root.AddComponent<MeshRenderer>();
                r.sharedMaterials = used;
                r.shadowCastingMode = d.Solid ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
                foreach (var b in boxes)
                {
                    var bc = root.AddComponent<BoxCollider>();
                    bc.center = b.center;
                    bc.size = b.size;
                }
                MarkNavigation(root, d.Solid);
                if (d.Name == "Niche")
                {
                    var anchor = new GameObject("SpawnAnchor");
                    anchor.transform.SetParent(root.transform, false);
                    anchor.transform.localPosition = new Vector3(0f, 0f, 0.33f);
                    anchor.transform.localRotation = Quaternion.identity;
                    anchor.AddComponent<SpawnAnchor>();
                }
                SetStatic(root, d.Solid);
                PrefabUtility.SaveAsPrefabAsset(root, PathOf(d.Name));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void BuildCrateStack()
        {
            var crate = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf("Crate"));
            if (crate == null)
            {
                Debug.LogWarning("[Finale] CrateStack needs Crate.prefab first.");
                return;
            }
            var root = new GameObject("CrateStack");
            try
            {
                Place(crate, root.transform, new Vector3(0f, 0f, -0.42f), 3f, 1f);
                Place(crate, root.transform, new Vector3(0.02f, 0f, 0.42f), -4f, 1f);
                Place(crate, root.transform, new Vector3(0.02f, 0.8f, -0.38f), 12f, 1f);
                Place(crate, root.transform, new Vector3(-0.05f, 0.8f, 0.36f), -20f, 0.6f);
                SetStatic(root, true);
                PrefabUtility.SaveAsPrefabAsset(root, PathOf("CrateStack"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void Place(GameObject prefab, Transform parent, Vector3 pos, float yaw, float scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
        }

        internal static void MarkNavigation(GameObject go, bool solid)
        {
            var mod = go.GetComponent<NavMeshModifier>();
            if (mod == null) mod = go.AddComponent<NavMeshModifier>();
            if (solid)
            {
                mod.ignoreFromBuild = false;
                mod.overrideArea = true;
                mod.area = NotWalkableArea;   // an obstacle, never a walkable top
            }
            else
            {
                mod.ignoreFromBuild = true;
            }
        }

        internal static void SetStatic(GameObject root, bool occluder)
        {
            var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
            if (occluder) flags |= StaticEditorFlags.OccluderStatic;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.GetComponent<SpawnAnchor>() != null) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            }
        }

        static Bounds B(Vector3 center, Vector3 size) => new Bounds(center, size);
        static Quaternion Q(float x, float y, float z) => Quaternion.Euler(x, y, z);
        static readonly Quaternion I = Quaternion.identity;

        // ================================================================== structure

        static void Pillar(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.Concrete, new Vector3(0f, 2f, 0f), new Vector3(0.8f, 4f, 0.8f), I, 2f);
            mb.Box(m.Concrete, new Vector3(0f, 0.125f, 0f), new Vector3(1.0f, 0.25f, 1.0f), I, 2f);
            mb.Box(m.Rust, new Vector3(0f, 3.55f, 0f), new Vector3(0.86f, 0.14f, 0.86f), I);
            mb.Box(m.Rust, new Vector3(0f, 0.6f, 0f), new Vector3(0.84f, 0.08f, 0.84f), I);
            col.Add(B(new Vector3(0f, 2f, 0f), new Vector3(0.8f, 4f, 0.8f)));
            col.Add(B(new Vector3(0f, 0.125f, 0f), new Vector3(1.0f, 0.25f, 1.0f)));
        }

        static void WallPilaster(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.Concrete, new Vector3(0f, 2f, 0.1f), new Vector3(0.4f, 4f, 0.2f), I, 2f);
            mb.Box(m.Concrete, new Vector3(0f, 0.15f, 0.13f), new Vector3(0.46f, 0.3f, 0.26f), I, 2f);
            col.Add(B(new Vector3(0f, 2f, 0.1f), new Vector3(0.4f, 4f, 0.2f)));
            col.Add(B(new Vector3(0f, 0.15f, 0.13f), new Vector3(0.46f, 0.3f, 0.26f)));
        }

        /// <summary>Along X, 15 m; pivot at the top centre (hangs below y = 0).</summary>
        static void IBeam(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.Rust, new Vector3(0f, -0.01f, 0f), new Vector3(15f, 0.02f, 0.2f), I);
            mb.Box(m.Rust, new Vector3(0f, -0.15f, 0f), new Vector3(15f, 0.26f, 0.015f), I);
            mb.Box(m.Rust, new Vector3(0f, -0.29f, 0f), new Vector3(15f, 0.02f, 0.2f), I);
        }

        /// <summary>3 m along +Z from the pivot, flanges at both ends and the middle.</summary>
        static void PipeRun(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            var along = Q(90f, 0f, 0f);
            mb.Cylinder(m.Rust, new Vector3(0f, 0f, 1.5f), 0.06f, 3f, along, 10, 1f, false);
            foreach (float z in new[] { 0.02f, 1.5f, 2.98f })
                mb.Cylinder(m.Rust, new Vector3(0f, 0f, z), 0.1f, 0.035f, along, 12);
            mb.Box(m.DarkMetal, new Vector3(0f, -0.09f, 0.75f), new Vector3(0.05f, 0.06f, 0.04f), I);
            mb.Box(m.DarkMetal, new Vector3(0f, -0.09f, 2.25f), new Vector3(0.05f, 0.06f, 0.04f), I);
        }

        // ================================================================== ceiling

        /// <summary>Pivot at the mount point; the dead bulb hangs 1.37 m below it.</summary>
        static void HangingBulb(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Cylinder(m.Rubber, new Vector3(0f, -0.6f, 0f), 0.004f, 1.2f, I, 5, 1f, false);
            mb.Cylinder(m.DarkMetal, new Vector3(0f, -1.23f, 0f), 0.022f, 0.06f, I, 10);
            mb.Sphere(m.Glass, new Vector3(0f, -1.31f, 0f), new Vector3(0.045f, 0.06f, 0.045f), I, 10, 8);
        }

        /// <summary>Pivot at the top; about 1 m of chain.</summary>
        static void HangingChain(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            const int links = 11;
            for (int i = 0; i < links; i++)
            {
                float y = -(0.055f + i * 0.09f);
                var rot = Q(0f, i % 2 == 0 ? 0f : 90f, 0f);
                Vector3 c = new Vector3(0f, y, 0f);
                mb.Box(m.Rust, c + rot * new Vector3(-0.024f, 0f, 0f), new Vector3(0.012f, 0.11f, 0.012f), rot);
                mb.Box(m.Rust, c + rot * new Vector3(0.024f, 0f, 0f), new Vector3(0.012f, 0.11f, 0.012f), rot);
                mb.Box(m.Rust, c + rot * new Vector3(0f, 0.049f, 0f), new Vector3(0.06f, 0.012f, 0.012f), rot);
                mb.Box(m.Rust, c + rot * new Vector3(0f, -0.049f, 0f), new Vector3(0.06f, 0.012f, 0.012f), rot);
            }
            mb.Cylinder(m.DarkMetal, new Vector3(0f, -1.04f, 0.02f), 0.03f, 0.012f, Q(90f, 0f, 0f), 10);   // hook ring
        }

        // ================================================================== walls

        /// <summary>A display niche a robot can stand in. Pivot on the wall surface, +Z out of the wall.</summary>
        static void Niche(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.Rust, new Vector3(0f, 1.2f, 0.02f), new Vector3(1.2f, 2.4f, 0.04f), I);
            mb.Box(m.Green, new Vector3(-0.55f, 1.25f, 0.32f), new Vector3(0.1f, 2.5f, 0.6f), I);
            mb.Box(m.Green, new Vector3(0.55f, 1.25f, 0.32f), new Vector3(0.1f, 2.5f, 0.6f), I);
            mb.Box(m.Green, new Vector3(0f, 2.44f, 0.32f), new Vector3(1.2f, 0.12f, 0.6f), I);
            mb.Box(m.Hazard, new Vector3(0f, 2.44f, 0.621f), new Vector3(1.0f, 0.07f, 0.004f), I, 0.5f);
            mb.Box(m.DarkMetal, new Vector3(0f, 0.004f, 0.32f), new Vector3(1.0f, 0.008f, 0.56f), I);
            foreach (float x in new[] { -0.25f, 0.25f })
            {
                mb.Cylinder(m.DarkMetal, new Vector3(x, 1.75f, 0.09f), 0.012f, 0.1f, Q(90f, 0f, 0f), 8);
                mb.Box(m.DarkMetal, new Vector3(x, 1.77f, 0.14f), new Vector3(0.024f, 0.04f, 0.012f), I);
            }
            col.Add(B(new Vector3(0f, 1.2f, 0.02f), new Vector3(1.2f, 2.4f, 0.04f)));
            col.Add(B(new Vector3(-0.55f, 1.25f, 0.32f), new Vector3(0.1f, 2.5f, 0.6f)));
            col.Add(B(new Vector3(0.55f, 1.25f, 0.32f), new Vector3(0.1f, 2.5f, 0.6f)));
            col.Add(B(new Vector3(0f, 2.44f, 0.32f), new Vector3(1.2f, 0.12f, 0.6f)));
        }

        /// <summary>Pegboard full of tools. Pivot on the wall surface at the floor, +Z out of the wall.</summary>
        static void Pegboard(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.Wood, new Vector3(0f, 1.55f, 0.015f), new Vector3(1.8f, 1.0f, 0.03f), I);
            mb.Box(m.Green, new Vector3(0f, 2.07f, 0.025f), new Vector3(1.86f, 0.05f, 0.05f), I);
            mb.Box(m.Green, new Vector3(0f, 1.03f, 0.025f), new Vector3(1.86f, 0.05f, 0.05f), I);
            mb.Box(m.Green, new Vector3(-0.92f, 1.55f, 0.025f), new Vector3(0.05f, 1.0f, 0.05f), I);
            mb.Box(m.Green, new Vector3(0.92f, 1.55f, 0.025f), new Vector3(0.05f, 1.0f, 0.05f), I);
            // wrenches
            for (int i = 0; i < 4; i++)
            {
                float x = -0.75f + i * 0.09f, len = 0.16f + i * 0.03f;
                mb.Box(m.DarkMetal, new Vector3(x, 1.85f - len * 0.5f, 0.04f), new Vector3(0.022f, len, 0.008f), Q(0f, 0f, 4f - i * 3f));
                mb.Box(m.DarkMetal, new Vector3(x, 1.86f, 0.04f), new Vector3(0.045f, 0.03f, 0.008f), I);
            }
            // hammer
            mb.Box(m.Wood, new Vector3(-0.25f, 1.5f, 0.05f), new Vector3(0.03f, 0.3f, 0.03f), I);
            mb.Box(m.DarkMetal, new Vector3(-0.25f, 1.66f, 0.05f), new Vector3(0.12f, 0.04f, 0.04f), I);
            // saw
            mb.Box(m.DarkMetal, new Vector3(0.25f, 1.75f, 0.038f), new Vector3(0.45f, 0.11f, 0.004f), Q(0f, 0f, -3f));
            mb.Box(m.Wood, new Vector3(0.52f, 1.76f, 0.045f), new Vector3(0.1f, 0.1f, 0.025f), I);
            // pliers and screwdrivers
            mb.Box(m.DarkMetal, new Vector3(-0.02f, 1.3f, 0.04f), new Vector3(0.018f, 0.2f, 0.01f), Q(0f, 0f, 10f));
            mb.Box(m.DarkMetal, new Vector3(0.02f, 1.3f, 0.04f), new Vector3(0.018f, 0.2f, 0.01f), Q(0f, 0f, -10f));
            for (int i = 0; i < 3; i++)
            {
                float x = 0.55f + i * 0.08f;
                mb.Cylinder(m.Rubber, new Vector3(x, 1.38f, 0.05f), 0.012f, 0.09f, I, 6);
                mb.Cylinder(m.DarkMetal, new Vector3(x, 1.28f, 0.05f), 0.004f, 0.12f, I, 5, 1f, false);
            }
            // coil of cable on a hook
            mb.Cylinder(m.Rubber, new Vector3(0.25f, 1.32f, 0.06f), 0.11f, 0.05f, Q(90f, 0f, 0f), 12);
            col.Add(B(new Vector3(0f, 1.55f, 0.03f), new Vector3(1.86f, 1.06f, 0.06f)));
        }

        // ================================================================== workshop

        /// <summary>2.0 x 0.7 bench; front = +Z.</summary>
        static void Workbench(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.Wood, new Vector3(0f, 0.88f, 0f), new Vector3(2.0f, 0.06f, 0.7f), I);
            foreach (float x in new[] { -0.94f, 0.94f })
            foreach (float z in new[] { -0.3f, 0.3f })
                mb.Box(m.Green, new Vector3(x, 0.425f, z), new Vector3(0.06f, 0.85f, 0.06f), I);
            mb.Box(m.Wood, new Vector3(0f, 0.2f, 0f), new Vector3(1.88f, 0.03f, 0.6f), I);
            mb.Box(m.Green, new Vector3(0f, 0.6f, -0.32f), new Vector3(1.88f, 0.05f, 0.03f), I);
            // vise
            mb.Box(m.Rust, new Vector3(0.75f, 0.95f, 0.28f), new Vector3(0.18f, 0.08f, 0.1f), I);
            mb.Box(m.Rust, new Vector3(0.75f, 0.95f, 0.37f), new Vector3(0.12f, 0.06f, 0.06f), I);
            mb.Cylinder(m.DarkMetal, new Vector3(0.75f, 0.95f, 0.45f), 0.008f, 0.16f, Q(0f, 0f, 90f), 6);
            // clutter
            mb.Box(m.Green, new Vector3(0.2f, 0.97f, -0.15f), new Vector3(0.32f, 0.12f, 0.18f), Q(0f, 8f, 0f));
            mb.Box(m.DarkMetal, new Vector3(-0.4f, 0.92f, 0.1f), new Vector3(0.25f, 0.02f, 0.04f), Q(0f, 25f, 0f));
            mb.Box(m.DarkMetal, new Vector3(-0.1f, 0.93f, -0.05f), new Vector3(0.05f, 0.04f, 0.2f), Q(0f, -15f, 0f));
            mb.Cylinder(m.Rust, new Vector3(-0.7f, 0.96f, -0.1f), 0.05f, 0.1f, I, 10);
            col.Add(B(new Vector3(0f, 0.46f, 0f), new Vector3(2.0f, 0.92f, 0.7f)));
        }

        /// <summary>3 m long (Z), 0.8 m wide, belt at 0.7 m.</summary>
        static void Conveyor(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.Green, new Vector3(-0.38f, 0.62f, 0f), new Vector3(0.06f, 0.16f, 3.0f), I);
            mb.Box(m.Green, new Vector3(0.38f, 0.62f, 0f), new Vector3(0.06f, 0.16f, 3.0f), I);
            mb.Box(m.Rubber, new Vector3(0f, 0.68f, 0f), new Vector3(0.68f, 0.03f, 2.9f), I);
            foreach (float z in new[] { -1.45f, 1.45f })
                mb.Cylinder(m.DarkMetal, new Vector3(0f, 0.66f, z), 0.06f, 0.7f, Q(0f, 0f, 90f), 10);
            foreach (float z in new[] { -1.3f, 0f, 1.3f })
            {
                mb.Box(m.Green, new Vector3(-0.36f, 0.27f, z), new Vector3(0.05f, 0.54f, 0.05f), I);
                mb.Box(m.Green, new Vector3(0.36f, 0.27f, z), new Vector3(0.05f, 0.54f, 0.05f), I);
                mb.Box(m.Green, new Vector3(0f, 0.15f, z), new Vector3(0.72f, 0.04f, 0.04f), I);
            }
            mb.Box(m.Green, new Vector3(0.5f, 0.35f, 1.0f), new Vector3(0.2f, 0.25f, 0.3f), I);
            mb.Cylinder(m.Rubber, new Vector3(0.5f, 0.55f, 1.0f), 0.015f, 0.2f, I, 6, 1f, false);
            col.Add(B(new Vector3(0f, 0.36f, 0f), new Vector3(0.8f, 0.72f, 3.0f)));
            col.Add(B(new Vector3(0.5f, 0.35f, 1.0f), new Vector3(0.2f, 0.25f, 0.3f)));
        }

        /// <summary>A 2 m cabinet lying on its back (2.0 along X, 0.9 along Z, 0.5 high), doors up.</summary>
        static void FallenCabinet(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.Green, new Vector3(0f, 0.25f, 0f), new Vector3(2.0f, 0.5f, 0.9f), I);
            mb.Box(m.Green, new Vector3(0f, 0.505f, -0.225f), new Vector3(1.9f, 0.012f, 0.42f), I);
            mb.Box(m.Green, new Vector3(0.05f, 0.52f, 0.235f), new Vector3(1.9f, 0.012f, 0.42f), Q(0f, 0f, 2.5f));   // a sprung door
            mb.Box(m.DarkMetal, new Vector3(0.1f, 0.525f, -0.03f), new Vector3(0.15f, 0.02f, 0.02f), I);
            mb.Box(m.DarkMetal, new Vector3(0.1f, 0.545f, 0.05f), new Vector3(0.15f, 0.02f, 0.02f), I);
            foreach (float z in new[] { -0.4f, 0.4f })
                mb.Box(m.DarkMetal, new Vector3(-1.03f, 0.08f, z), new Vector3(0.06f, 0.06f, 0.06f), I);
            col.Add(B(new Vector3(0f, 0.27f, 0f), new Vector3(2.0f, 0.54f, 0.9f)));
        }

        /// <summary>Metal table with restraint straps; 2.0 along Z, 0.8 wide, top at 0.88.</summary>
        static void OperatingTable(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.DarkMetal, new Vector3(0f, 0.85f, 0f), new Vector3(0.8f, 0.06f, 2.0f), I);
            mb.Box(m.DarkMetal, new Vector3(0f, 0.8f, 0f), new Vector3(0.7f, 0.04f, 1.8f), I);
            mb.Cylinder(m.DarkMetal, new Vector3(0f, 0.42f, 0f), 0.15f, 0.78f, I, 14);
            mb.Box(m.DarkMetal, new Vector3(0f, 0.03f, 0f), new Vector3(0.7f, 0.06f, 1.0f), I);
            mb.Box(m.Rubber, new Vector3(0f, 0.9f, 0.85f), new Vector3(0.35f, 0.05f, 0.25f), I);
            foreach (float z in new[] { -0.6f, 0f, 0.55f })
            {
                mb.Box(m.Rubber, new Vector3(0f, 0.886f, z), new Vector3(0.84f, 0.012f, 0.08f), I);
                mb.Box(m.Rubber, new Vector3(-0.415f, 0.83f, z), new Vector3(0.012f, 0.12f, 0.08f), I);
                mb.Box(m.Rubber, new Vector3(0.415f, 0.83f, z), new Vector3(0.012f, 0.12f, 0.08f), I);
                mb.Box(m.Rust, new Vector3(0.2f, 0.895f, z), new Vector3(0.05f, 0.012f, 0.06f), I);
            }
            col.Add(B(new Vector3(0f, 0.45f, 0f), new Vector3(0.8f, 0.9f, 2.0f)));
        }

        // ================================================================== storage

        static void Crate(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.Wood, new Vector3(0f, 0.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f), I, 0.8f);
            foreach (float x in new[] { -0.39f, 0.39f })
            foreach (float z in new[] { -0.39f, 0.39f })
                mb.Box(m.Wood, new Vector3(x, 0.4f, z), new Vector3(0.06f, 0.8f, 0.06f), Q(0f, 0f, 0f), 0.5f);
            mb.Box(m.Wood, new Vector3(0f, 0.4f, 0f), new Vector3(0.82f, 0.08f, 0.82f), I, 0.5f);
            col.Add(B(new Vector3(0f, 0.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f)));
        }

        static void Barrel(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Cylinder(m.Green, new Vector3(0f, 0.45f, 0f), 0.29f, 0.9f, I, 16);
            foreach (float y in new[] { 0.3f, 0.6f })
                mb.Cylinder(m.Rust, new Vector3(0f, y, 0f), 0.3f, 0.03f, I, 16);
            mb.Cylinder(m.DarkMetal, new Vector3(0f, 0.905f, 0f), 0.26f, 0.01f, I, 16);
            mb.Cylinder(m.DarkMetal, new Vector3(0.14f, 0.915f, 0.05f), 0.03f, 0.02f, I, 8);
            col.Add(B(new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.9f, 0.6f)));
        }

        // ================================================================== floor details

        static void DrainGrate(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.Rubber, new Vector3(0f, 0.001f, 0f), new Vector3(0.98f, 0.002f, 0.38f), I);
            mb.Box(m.DarkMetal, new Vector3(0f, 0.004f, -0.19f), new Vector3(1.0f, 0.008f, 0.02f), I);
            mb.Box(m.DarkMetal, new Vector3(0f, 0.004f, 0.19f), new Vector3(1.0f, 0.008f, 0.02f), I);
            mb.Box(m.DarkMetal, new Vector3(-0.49f, 0.004f, 0f), new Vector3(0.02f, 0.008f, 0.4f), I);
            mb.Box(m.DarkMetal, new Vector3(0.49f, 0.004f, 0f), new Vector3(0.02f, 0.008f, 0.4f), I);
            for (int i = 0; i < 9; i++)
                mb.Box(m.DarkMetal, new Vector3(-0.4f + i * 0.1f, 0.004f, 0f), new Vector3(0.015f, 0.006f, 0.36f), I);
        }

        static void OilStain(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Plane(m.Oil, new Vector3(0f, 0.003f, 0f), new Vector2(1f, 1f), I, 1f);
        }

        static void RobotArm(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            Vector3 shoulder = new Vector3(-0.17f, 0.055f, 0f), elbow = new Vector3(0.15f, 0.048f, 0f);
            mb.Sphere(m.Porcelain, shoulder, Vector3.one * 0.055f, I, 10, 6);
            mb.Cylinder(m.Porcelain, (shoulder + elbow) * 0.5f, 0.045f, 0.3f, Q(0f, 0f, 90f), 10);
            mb.Sphere(m.Porcelain, elbow, Vector3.one * 0.048f, I, 10, 6);
            var fore = Q(0f, 35f, 90f);
            Vector3 dir = fore * Vector3.up;
            if (Vector3.Dot(dir, Vector3.right) < 0f) dir = -dir;
            Vector3 wrist = elbow + dir * 0.28f;
            mb.Cylinder(m.Porcelain, (elbow + wrist) * 0.5f, 0.04f, 0.28f, fore, 10);
            mb.Box(m.Porcelain, wrist + dir * 0.05f, new Vector3(0.09f, 0.03f, 0.08f), Quaternion.LookRotation(dir, Vector3.up) * Q(0f, 90f, 0f));
            mb.Cylinder(m.DarkMetal, shoulder + Vector3.left * 0.05f, 0.02f, 0.05f, Q(0f, 0f, 90f), 6);   // torn socket
        }

        static void RobotHead(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            // Lying on its side.
            mb.Matrix = Matrix4x4.TRS(new Vector3(0f, 0.09f, 0f), Q(0f, 0f, 78f), Vector3.one);
            mb.Sphere(m.Porcelain, Vector3.zero, new Vector3(0.09f, 0.11f, 0.1f), I, 14, 10);
            mb.Sphere(m.Rubber, new Vector3(-0.035f, 0.02f, 0.088f), Vector3.one * 0.013f, I, 6, 4);
            mb.Sphere(m.Rubber, new Vector3(0.035f, 0.02f, 0.088f), Vector3.one * 0.013f, I, 6, 4);
            mb.Cylinder(m.Porcelain, new Vector3(0f, -0.12f, -0.01f), 0.035f, 0.07f, I, 8);
            mb.Cylinder(m.DarkMetal, new Vector3(0f, -0.16f, -0.01f), 0.02f, 0.03f, I, 6);
            mb.Matrix = Matrix4x4.identity;
        }

        static void RobotTorso(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            // Lying on its back, head end toward +Z.
            mb.Box(m.Porcelain, new Vector3(0f, 0.11f, 0f), new Vector3(0.34f, 0.2f, 0.4f), I);
            mb.Sphere(m.Porcelain, new Vector3(-0.2f, 0.12f, 0.15f), Vector3.one * 0.06f, I, 10, 6);
            mb.Sphere(m.Porcelain, new Vector3(0.2f, 0.12f, 0.15f), Vector3.one * 0.06f, I, 10, 6);
            mb.Cylinder(m.Porcelain, new Vector3(0f, 0.11f, 0.24f), 0.04f, 0.08f, Q(90f, 0f, 0f), 8);
            mb.Cylinder(m.DarkMetal, new Vector3(0f, 0.1f, -0.24f), 0.12f, 0.08f, Q(90f, 0f, 0f), 12);
            mb.Cylinder(m.Rubber, new Vector3(0.04f, 0.1f, -0.32f), 0.012f, 0.12f, Q(80f, 20f, 0f), 5, 1f, false);
            mb.Cylinder(m.Rubber, new Vector3(-0.05f, 0.09f, -0.31f), 0.01f, 0.1f, Q(95f, -25f, 0f), 5, 1f, false);
        }

        /// <summary>Tiny red standby light (glow material, not a Light). Pivot on the mounting surface, +Z out.</summary>
        static void StandbyLed(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            mb.Box(m.DarkMetal, new Vector3(0f, 0f, 0.0075f), new Vector3(0.03f, 0.02f, 0.015f), I);
            mb.Sphere(m.Led, new Vector3(-0.006f, 0f, 0.016f), Vector3.one * 0.004f, I, 8, 6);
        }

        /// <summary>Industrial frame around a 1.2 x 2.2 m doorway (scale x / y for other sizes). Pivot = doorway bottom centre on the wall surface, +Z into the room.</summary>
        static void DoorFrame(MeshBuilder mb, FinaleAssets.Set m, List<Bounds> col)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                mb.Box(m.Green, new Vector3(s * 0.675f, 1.15f, 0.06f), new Vector3(0.15f, 2.3f, 0.12f), I);
                mb.Box(m.Hazard, new Vector3(s * 0.675f, 0.5f, 0.1215f), new Vector3(0.15f, 1.0f, 0.003f), I, 0.5f);
                mb.Box(m.Rust, new Vector3(s * 0.675f, 0.03f, 0.06f), new Vector3(0.19f, 0.06f, 0.16f), I);
                foreach (float y in new[] { 0.4f, 1.2f, 1.9f })
                    mb.Cylinder(m.DarkMetal, new Vector3(s * 0.675f, y, 0.124f), 0.012f, 0.008f, Q(90f, 0f, 0f), 6);
            }
            mb.Box(m.Green, new Vector3(0f, 2.275f, 0.06f), new Vector3(1.5f, 0.15f, 0.12f), I);
            mb.Box(m.Hazard, new Vector3(0f, 2.275f, 0.1215f), new Vector3(1.2f, 0.08f, 0.003f), I, 0.5f);
            col.Add(B(new Vector3(-0.675f, 1.15f, 0.06f), new Vector3(0.15f, 2.3f, 0.12f)));
            col.Add(B(new Vector3(0.675f, 1.15f, 0.06f), new Vector3(0.15f, 2.3f, 0.12f)));
        }
    }
}
