using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarmSide.Menu
{
    static partial class MenuSceneBuilder
    {
        // M7 Phase 2: the open hilltop meadow. Removes the M4 courtyard fence and border, keeps the
        // Courtyard floor collider used by the Ending A free-roam boundary, and adds landmarks,
        // instanced grass, particles, ambience and fog.
        sealed partial class M7Build
        {
            static readonly float[] MeadowRings =
            {
                0f, 0.5f, 1f, 1.5f, 2f, 2.4f, 2.8f, 3.2f, 3.6f, 4f, 4.6f, 5.3f, 6f, 7f, 8.5f, 10f, 12f, 15f, 19f, 24f,
                30f, 38f, 48f, 60f, 75f, 92f, 112f, 135f, 160f, 190f, 225f, 265f, 310f, 360f,
            };
            const int MeadowSegments = 72;
            static readonly Vector3 SwingAnchor = new(0.77f, 2.32f, 0f);
            static readonly Vector3 SailHub = new(0f, 9.6f, -1.85f);
            static readonly Vector3 ManorWindow = new(2f, 4.5f, -3.58f);

            Light legacySun;

            void BuildEnvironment()
            {
                var environment = root.transform.Find("Environment")
                    ?? throw new InvalidOperationException("Menu_root/Environment (MenuLocalSky) is missing.");
                var sky = environment.GetComponent<MenuLocalSky>();
                RemoveLegacySun(environment, sky);

                var court = environment.Find("Courtyard");
                if (court == null || !court.TryGetComponent<BoxCollider>(out _))
                    throw new InvalidOperationException("Environment/Courtyard and its floor collider are required by the Ending A free-roam boundary.");
                foreach (var name in new[] { "Low Wooden Fence", "Meadow Border", "Distant Tree Silhouettes" })
                    RemoveLegacyGroup(court.Find(name));
                if (Mathf.Abs(court.localPosition.z - config.MeadowShape.courtCentre.y) > 0.01f || Mathf.Abs(court.localPosition.x) > 0.01f)
                    Debug.LogWarning("[Menu M7] Courtyard was moved. The meadow plateau still follows MenuConfig.groundSize around (0, 0.6).", court);

                var shape = config.MeadowShape;
                var ground = Adopt(court.Find("Continuous Meadow")?.gameObject, "env.ground", "Meadow Ground", court, out _);
                SetLocal(ground, court.InverseTransformPoint(environment.position), Quaternion.Inverse(court.localRotation));
                Dress(ground, StoreMesh("M7_Meadow", MeadowMesh(shape)), art.Meadow, false);
                BatchStatic(ground.gameObject);

                var road = RoadLine();
                var roadRenderer = MeshPart(environment, "env.road", "Dirt Road", StoreMesh("M7_DirtRoad", RoadMesh(road, shape)), art.Road, false);
                BatchStatic(roadRenderer.gameObject);

                var tree = BuildTree(environment, shape);
                BuildWindmill(environment, shape);
                var window = BuildManor(environment, shape);

                var grass = Part(environment, "env.grass", "Meadow Grass", out _);
                SetLocal(grass, Vector3.zero, Quaternion.identity);
                var field = grass.GetComponent<MenuGrassField>();
                if (field == null) field = Undo.AddComponent<MenuGrassField>(grass.gameObject);
                Undo.RecordObject(field, M7Undo);
                field.Configure(config, art.Grass, KeepOut(tree, road));

                var seeds = Particles(environment, "env.seeds", "Dandelion Seeds", new Vector3(0f, 1.0f, 2f), art.Dandelion, SetupSeeds);
                var fireflies = Particles(environment, "env.fireflies", "Fireflies", new Vector3(0f, 0.9f, 1.2f), art.Firefly, SetupFireflies);
                var day = Ambience(environment, "env.ambience.day", "Ambience Day", art.AmbienceDay);
                var night = Ambience(environment, "env.ambience.night", "Ambience Night", art.AmbienceNight);

                var atmosphere = environment.GetComponent<MenuAtmosphere>();
                if (atmosphere == null) atmosphere = Undo.AddComponent<MenuAtmosphere>(environment.gameObject);
                Undo.RecordObject(atmosphere, M7Undo);
                atmosphere.Configure(config, sky, window, seeds, fireflies, day, night);

                ConfigureSceneSettings();
            }

            // ---------- Legacy cleanup ----------

            void RemoveLegacySun(Transform environment, MenuLocalSky sky)
            {
                var sun = environment.Find("Sun");
                if (sun == null) return;
                // The old builder light: Light plus URP's additional data, nothing else.
                bool plain = sun.childCount == 0 && sun.GetComponents<Component>().All(component =>
                    component is Transform || component is Light || component.GetType().Name == "UniversalAdditionalLightData");
                if (!plain)
                {
                    Debug.LogWarning("[Menu M7] Kept the customised legacy 'Environment/Sun'. Main's sun lights the menu.", sun);
                    return;
                }
                legacySun = sun.GetComponent<Light>();
                if (sky != null)
                {
                    var references = new SerializedObject(sky);
                    var field = references.FindProperty("sun");
                    if (field != null && field.objectReferenceValue == legacySun)
                    {
                        field.objectReferenceValue = null;
                        references.ApplyModifiedProperties();
                    }
                }
                ConfigureSceneSettings();
                Undo.DestroyObjectImmediate(sun.gameObject);
                Debug.Log("[Menu M7] Removed the legacy menu Sun (it was disabled at runtime; Main's sun lights the menu).", root);
            }

            void RemoveLegacyGroup(Transform group)
            {
                if (group == null) return;
                bool plain = group.GetComponents<Component>().All(component => component is Transform) &&
                    group.Cast<Transform>().All(IsPlainMesh);
                if (plain) Undo.DestroyObjectImmediate(group.gameObject);
                else Debug.LogWarning($"[Menu M7] Kept customised legacy '{group.name}'. Remove it by hand if it is no longer wanted.", group);
            }

            // Fog (same mode as Main, for shader variants) and the legacy sun reference live in the scene's RenderSettings.
            void ConfigureSceneSettings()
            {
                var scene = root.scene;
                var previous = SceneManager.GetActiveScene();
                if (previous != scene) SceneManager.SetActiveScene(scene);
                try
                {
                    var getter = typeof(RenderSettings).GetMethod("GetRenderSettings", BindingFlags.NonPublic | BindingFlags.Static);
                    if (getter?.Invoke(null, null) is not UnityEngine.Object settings)
                    {
                        Debug.LogWarning("[Menu M7] Could not reach the scene RenderSettings. Enable Exponential Squared fog on Shicheng_Menu by hand.", root);
                        return;
                    }
                    var serialized = new SerializedObject(settings);
                    serialized.FindProperty("m_Fog").boolValue = true;
                    serialized.FindProperty("m_FogMode").intValue = (int)FogMode.ExponentialSquared;
                    serialized.FindProperty("m_FogDensity").floatValue = config.fogDensity;
                    var mainSky = UnityEngine.Object.FindAnyObjectByType<SkyController>();
                    serialized.FindProperty("m_FogColor").colorValue = mainSky != null && mainSky.fogColor != null
                        ? mainSky.fogColor.Evaluate(0.5f) : new Color(0.75f, 0.82f, 0.90f);
                    var sun = serialized.FindProperty("m_Sun");
                    if (sun != null && legacySun != null && sun.objectReferenceValue == legacySun) sun.objectReferenceValue = null;
                    serialized.ApplyModifiedProperties();
                }
                finally
                {
                    if (previous.IsValid() && previous.isLoaded && previous != scene) SceneManager.SetActiveScene(previous);
                }
            }

            // ---------- Helpers ----------

            void Dress(Transform node, Mesh mesh, Material material, bool castShadows)
            {
                var filter = node.GetComponent<MeshFilter>();
                if (filter == null) filter = Undo.AddComponent<MeshFilter>(node.gameObject);
                var renderer = node.GetComponent<MeshRenderer>();
                if (renderer == null) renderer = Undo.AddComponent<MeshRenderer>(node.gameObject);
                Undo.RecordObject(filter, M7Undo);
                Undo.RecordObject(renderer, M7Undo);
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            // Static batching only; nothing in the menu is lightmapped (the sky changes in real time).
            static void BatchStatic(GameObject item)
            {
                if (GameObjectUtility.GetStaticEditorFlags(item) == StaticEditorFlags.BatchingStatic) return;
                Undo.RecordObject(item, M7Undo);
                GameObjectUtility.SetStaticEditorFlags(item, StaticEditorFlags.BatchingStatic);
            }

            static Mesh StoreMesh(string name, Mesh mesh)
            {
                mesh.name = name;
                string path = $"{MenuM7Art.Root}/Meshes/{name}.asset";
                var stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (stored == null)
                {
                    AssetDatabase.CreateAsset(mesh, path);
                    return mesh;
                }
                EditorUtility.CopySerialized(mesh, stored);
                UnityEngine.Object.DestroyImmediate(mesh);
                AssetDatabase.SaveAssetIfDirty(stored);
                return stored;
            }

            Vector3 Ground(Vector2 placement, MenuMeadowShape.Shape shape)
            {
                var point = Polar(placement.x, placement.y);
                point.y = MenuMeadowShape.Height(point, shape);
                return point;
            }

            // True while a landmark still sits where an earlier default put it (not moved by hand).
            bool AtPlacement(Transform landmark, Vector2 placement, MenuMeadowShape.Shape shape) =>
                (landmark.localPosition - Ground(placement, shape)).sqrMagnitude < 0.01f;

            static Transform FindDeep(Transform parent, string name)
            {
                foreach (var child in parent.GetComponentsInChildren<Transform>(true))
                    if (child.name == name) return child;
                return null;
            }

            void Motion(Transform node, MenuAmbientMotion.Mode mode, Vector3 axis, float amount, float period)
            {
                var motion = node.GetComponent<MenuAmbientMotion>();
                if (motion == null) motion = Undo.AddComponent<MenuAmbientMotion>(node.gameObject);
                Undo.RecordObject(motion, M7Undo);
                motion.Configure(mode, axis, amount, period);
            }

            // ---------- Ground and road ----------

            Mesh MeadowMesh(MenuMeadowShape.Shape shape)
            {
                var rings = MeadowRings.Where(radius => radius < config.meadowHorizon - 1f).Append(config.meadowHorizon).ToArray();
                var vertices = new List<Vector3> { Vector3.zero };
                var uvs = new List<Vector2> { Vector2.zero };
                var colours = new List<Color> { MeadowPatch(Vector3.zero) };
                var triangles = new List<int>();
                const float tiling = 0.33f;
                for (int ring = 1; ring < rings.Length; ring++)
                    for (int segment = 0; segment < MeadowSegments; segment++)
                    {
                        var point = Polar(segment * 360f / MeadowSegments, rings[ring]);
                        point.y = MenuMeadowShape.Height(point, shape);
                        vertices.Add(point);
                        uvs.Add(new Vector2(point.x, point.z) * tiling);
                        colours.Add(MeadowPatch(point));
                    }
                int Index(int ring, int segment) => ring == 0 ? 0 : 1 + (ring - 1) * MeadowSegments + segment % MeadowSegments;
                for (int ring = 0; ring + 1 < rings.Length; ring++)
                    for (int segment = 0; segment < MeadowSegments; segment++)
                    {
                        // Angles grow from +Z towards +X, so (inner, outer, next outer) faces up.
                        int inner = Index(ring, segment), innerNext = Index(ring, segment + 1);
                        int outer = Index(ring + 1, segment), outerNext = Index(ring + 1, segment + 1);
                        triangles.AddRange(new[] { inner, outer, outerNext });
                        if (ring != 0) triangles.AddRange(new[] { inner, outerNext, innerNext });
                    }
                var mesh = new Mesh();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colours);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            // Large, soft patches of lusher and sun-dried grass for the far meadow colour (multiplies _FarColor).
            static Color MeadowPatch(Vector3 point)
            {
                float lush = 0.92f + 0.10f * Mathf.Sin(point.x * 0.045f + 1.3f) * Mathf.Cos(point.z * 0.038f)
                    + 0.06f * Mathf.Sin((point.x + point.z) * 0.11f);
                float dry = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.9f,
                    0.5f + 0.5f * Mathf.Sin(point.x * 0.021f - point.z * 0.017f + 2f))) * 0.35f;
                return new Color(lush * (1f + 0.25f * dry), lush * (1f + 0.05f * dry), lush * (1f - 0.45f * dry), 1f);
            }

            List<Vector2> RoadLine()
            {
                var points = config.roadPoints ?? Array.Empty<Vector2>();
                var line = new List<Vector2>();
                for (int i = 0; i + 1 < points.Length; i++)
                {
                    var p0 = points[Mathf.Max(0, i - 1)];
                    var p1 = points[i];
                    var p2 = points[i + 1];
                    var p3 = points[Mathf.Min(points.Length - 1, i + 2)];
                    float length = Vector2.Distance(p1, p2);
                    int steps = Mathf.Max(2, Mathf.CeilToInt(length / (p1.magnitude < 20f ? 0.8f : 4f)));
                    for (int s = 0; s < steps; s++)
                    {
                        float t = s / (float)steps;
                        // Catmull-Rom through the control points.
                        line.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t +
                            (3f * p1 - p0 - 3f * p2 + p3) * t * t * t));
                    }
                }
                if (points.Length > 0) line.Add(points[^1]);
                return line;
            }

            Mesh RoadMesh(List<Vector2> line, MenuMeadowShape.Shape shape)
            {
                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                var triangles = new List<int>();
                float travelled = 0f;
                for (int i = 0; i < line.Count; i++)
                {
                    if (i > 0) travelled += Vector2.Distance(line[i - 1], line[i]);
                    var tangent = (line[Mathf.Min(line.Count - 1, i + 1)] - line[Mathf.Max(0, i - 1)]).normalized;
                    var side = new Vector2(tangent.y, -tangent.x);
                    float width = config.roadWidth * Mathf.Lerp(1f, 0.8f, Mathf.Clamp01(travelled / 150f));
                    // Lift grows with distance so the far road never fights the ground in depth.
                    float lift = 0.02f + travelled * 0.0006f;
                    foreach (float s in new[] { -0.5f, 0.5f })
                    {
                        var p = line[i] + side * width * s;
                        vertices.Add(new Vector3(p.x, MenuMeadowShape.Height(p, shape) + lift, p.y));
                        uvs.Add(new Vector2(s + 0.5f, travelled / config.roadWidth * 0.5f));
                    }
                    if (i == 0) continue;
                    int left = vertices.Count - 2, right = vertices.Count - 1;
                    triangles.AddRange(new[] { left - 2, left, right, left - 2, right, right - 2 });
                }
                var mesh = new Mesh();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            MenuGrassField.KeepOut KeepOut(Transform tree, List<Vector2> road)
            {
                Vector2 Flat(Vector3 point) => new(point.x, point.z);
                var standOrigin = stand.localPosition;
                var circles = new List<Vector3>();
                foreach (float side in new[] { -1f, 1f })
                {
                    var post = standOrigin + stand.localRotation * (boardPosition + boardRotation * new Vector3(side * PostOffset, 0f, 0f));
                    circles.Add(new Vector3(post.x, post.z, 0.12f));
                }
                circles.Add(new Vector3(tree.localPosition.x, tree.localPosition.z, 0.45f));
                return new MenuGrassField.KeepOut
                {
                    standCentre = Flat(standOrigin),
                    standSector = new Vector3(config.counterRadii.x - 0.06f, config.counterRadii.y + 0.08f, config.counterHalfAngle + 4f),
                    circles = circles.ToArray(),
                    // Only the stretch inside the grass field matters.
                    road = road.Where(point => point.magnitude < config.grassRadius + 2f).ToArray(),
                    roadClearance = config.roadWidth * 0.5f + 0.12f,
                };
            }

            // ---------- Landmarks ----------

            Transform BuildTree(Transform environment, MenuMeadowShape.Shape shape)
            {
                var tree = Part(environment, "env.tree", "Lone Tree", out bool created);
                // Turned so the swing moves across the player's view rather than straight at it.
                if (created) SetLocal(tree, Ground(config.treePlacement, shape), Facing(config.treePlacement.x + 45f));
                if (!Override(tree, "env.tree.mesh", config.treePrefab, Vector3.zero, Quaternion.identity))
                {
                    var kit = new MenuMeshKit();
                    kit.Paint(MenuM7Art.Cell(MenuM7Art.Land.Bark)).Cylinder(Vector3.zero, 0.24f, 0.15f, 2.6f, 7);
                    kit.Cylinder(new Vector3(0f, 2.1f, 0f), 0.11f, 0.07f, 1.7f, 6, Quaternion.FromToRotation(Vector3.up, new Vector3(1f, 0.28f, 0f)));
                    kit.Cylinder(new Vector3(0f, 2.3f, 0f), 0.09f, 0.05f, 1.3f, 6, Quaternion.FromToRotation(Vector3.up, new Vector3(-0.6f, 1f, 0.3f)));
                    for (int i = 0; i < 3; i++)
                        kit.Cylinder(Vector3.zero, 0.10f, 0.02f, 0.5f, 4, Quaternion.Euler(0f, i * 120f, 70f));
                    var blobs = new (Vector3 centre, Vector3 radii, MenuM7Art.Land colour)[]
                    {
                        (new Vector3(0.2f, 3.4f, 0f), new Vector3(1.5f, 1.1f, 1.4f), MenuM7Art.Land.Leaf),
                        (new Vector3(1.2f, 3.0f, 0.3f), new Vector3(1.1f, 0.8f, 1.0f), MenuM7Art.Land.LeafLight),
                        (new Vector3(-0.9f, 3.1f, -0.2f), new Vector3(1.0f, 0.8f, 1.0f), MenuM7Art.Land.LeafDark),
                        (new Vector3(0.3f, 3.0f, -1.0f), new Vector3(0.9f, 0.7f, 0.9f), MenuM7Art.Land.Leaf),
                        (new Vector3(0.1f, 4.1f, 0.2f), new Vector3(0.9f, 0.7f, 0.9f), MenuM7Art.Land.LeafLight),
                        (new Vector3(1.9f, 2.9f, 0f), new Vector3(0.8f, 0.55f, 0.8f), MenuM7Art.Land.LeafDark),
                    };
                    foreach (var (centre, radii, colour) in blobs)
                        kit.Paint(MenuM7Art.Cell(colour)).Ellipsoid(centre, radii, 5, 8);
                    var renderer = MeshPart(tree, "env.tree.mesh", "Tree", SaveMesh("M7_LoneTree", kit), art.Landmarks, true);
                    BatchStatic(renderer.gameObject);
                }

                // The swing keeps a manual position after creation, so it can be hung on a replacement tree.
                var swing = Part(tree, "env.tree.swing", "Swing", out bool newSwing);
                if (newSwing) SetLocal(swing, SwingAnchor, Quaternion.identity);
                var ropes = new MenuMeshKit();
                foreach (float x in new[] { -0.25f, 0.25f })
                    ropes.Paint(MenuM7Art.Cell(MenuM7Art.Land.Rope)).Cylinder(new Vector3(x, -1.75f, 0f), 0.012f, 0.012f, 1.75f, 4);
                ropes.Paint(MenuM7Art.Cell(MenuM7Art.Land.SeatWood)).Box(new Vector3(0f, -1.77f, 0f), new Vector3(0.62f, 0.05f, 0.24f));
                MeshPart(swing, "env.tree.swing.mesh", "Ropes and Seat", SaveMesh("M7_Swing", ropes), art.Landmarks, true);
                Motion(swing, MenuAmbientMotion.Mode.Sway, Vector3.right, 7f, 3.4f);
                return tree;
            }

            void BuildWindmill(Transform environment, MenuMeadowShape.Shape shape)
            {
                var mill = Part(environment, "env.windmill", "Windmill", out bool created);
                if (created || AtPlacement(mill, LegacyWindmillPlacement, shape))
                    SetLocal(mill, Ground(config.windmillPlacement, shape), Facing(config.windmillPlacement.x));
                Transform sails = null;
                if (Override(mill, "env.windmill.tower", config.windmillPrefab, Vector3.zero, Quaternion.identity))
                {
                    sails = FindDeep(parts["env.windmill.tower.prefab"].transform, "Blades");
                    if (sails != null) RemovePart("env.windmill.blades");
                }
                else
                {
                    var tower = new MenuMeshKit();
                    tower.Paint(MenuM7Art.Cell(MenuM7Art.Land.WallStone)).Cylinder(new Vector3(0f, -1.5f, 0f), 2.5f, 2.4f, 1.5f, 8);
                    tower.Paint(MenuM7Art.Cell(MenuM7Art.Land.WallCream)).Cylinder(Vector3.zero, 2.3f, 1.5f, 9f, 8);
                    tower.Paint(MenuM7Art.Cell(MenuM7Art.Land.Timber)).Cylinder(new Vector3(0f, 8.9f, 0f), 1.8f, 1.8f, 0.25f, 8);
                    tower.Paint(MenuM7Art.Cell(MenuM7Art.Land.RoofDark)).Cylinder(new Vector3(0f, 9.15f, 0f), 1.75f, 0f, 2.4f, 8);
                    tower.Paint(MenuM7Art.Cell(MenuM7Art.Land.Door)).Box(new Vector3(0f, 1f, -2.18f), new Vector3(0.9f, 1.9f, 0.2f));
                    tower.Paint(MenuM7Art.Cell(MenuM7Art.Land.WindowDark)).Box(new Vector3(0f, 4.6f, -1.98f), new Vector3(0.55f, 0.75f, 0.12f));
                    tower.Box(new Vector3(0f, 6.9f, -1.74f), new Vector3(0.45f, 0.6f, 0.12f));
                    tower.Paint(MenuM7Art.Cell(MenuM7Art.Land.Timber)).Box(new Vector3(0f, 9.6f, -1.45f), new Vector3(0.45f, 0.45f, 0.7f));
                    var renderer = MeshPart(mill, "env.windmill.tower", "Tower", SaveMesh("M7_WindmillTower", tower), art.Landmarks, false);
                    BatchStatic(renderer.gameObject);
                }

                if (sails == null)
                {
                    sails = Part(mill, "env.windmill.blades", "Blades", out _);
                    SetLocal(sails, SailHub, Quaternion.identity);
                    var kit = new MenuMeshKit();
                    kit.Paint(MenuM7Art.Cell(MenuM7Art.Land.Timber)).Cylinder(new Vector3(0f, 0f, 0.1f), 0.3f, 0.3f, 0.35f, 8, Quaternion.Euler(-90f, 0f, 0f));
                    for (int arm = 0; arm < 4; arm++)
                    {
                        var turn = Quaternion.Euler(0f, 0f, arm * 90f);
                        kit.Paint(MenuM7Art.Cell(MenuM7Art.Land.Timber)).Box(turn * new Vector3(0f, 3.3f, 0f), new Vector3(0.16f, 6.4f, 0.12f), turn);
                        kit.Paint(MenuM7Art.Cell(MenuM7Art.Land.Sail)).Box(turn * new Vector3(0.58f, 3.7f, 0.03f), new Vector3(0.9f, 4.6f, 0.04f), turn);
                        kit.Paint(MenuM7Art.Cell(MenuM7Art.Land.Timber));
                        foreach (float y in new[] { 1.9f, 3.4f, 4.9f })
                            kit.Box(turn * new Vector3(0.55f, y, -0.01f), new Vector3(1.0f, 0.05f, 0.06f), turn);
                    }
                    MeshPart(sails, "env.windmill.blades.mesh", "Sails", SaveMesh("M7_WindmillSails", kit), art.Landmarks, false);
                }
                Motion(sails, MenuAmbientMotion.Mode.Spin, Vector3.forward, 9f, 1f);
            }

            Renderer BuildManor(Transform environment, MenuMeadowShape.Shape shape)
            {
                var manor = Part(environment, "env.manor", "Valley Manor", out bool created);
                if (created || AtPlacement(manor, LegacyManorPlacement, shape))
                    SetLocal(manor, Ground(config.manorPlacement, shape), Facing(config.manorPlacement.x));
                if (!Override(manor, "env.manor.mesh", config.manorPrefab, Vector3.zero, Quaternion.identity))
                {
                    var kit = new MenuMeshKit();
                    kit.Paint(MenuM7Art.Cell(MenuM7Art.Land.WallStone));
                    kit.Box(new Vector3(0f, -1.5f, 0f), new Vector3(17f, 3f, 9f));
                    kit.Box(new Vector3(0f, 3f, 0f), new Vector3(14f, 6f, 7f));
                    kit.Box(new Vector3(9.5f, 2.5f, 1f), new Vector3(6f, 5f, 6f));
                    kit.Box(new Vector3(-8.5f, 5f, -0.5f), new Vector3(3.4f, 10f, 3.4f));
                    kit.Paint(MenuM7Art.Cell(MenuM7Art.Land.RoofDark));
                    Gable(kit, new Vector3(0f, 6f, 0f), 7.3f, 3.8f, 4f, false);
                    Gable(kit, new Vector3(9.5f, 5f, 1f), 3.4f, 3.3f, 3f, true);
                    var apex = new Vector3(-8.5f, 14.5f, -0.5f);
                    foreach (var (a, b) in new[] { (new Vector2(-1, -1), new Vector2(1, -1)), (new Vector2(1, -1), new Vector2(1, 1)),
                        (new Vector2(1, 1), new Vector2(-1, 1)), (new Vector2(-1, 1), new Vector2(-1, -1)) })
                    {
                        var p = new Vector3(-8.5f + a.x * 1.9f, 10f, -0.5f + a.y * 1.9f);
                        var q = new Vector3(-8.5f + b.x * 1.9f, 10f, -0.5f + b.y * 1.9f);
                        var outward = new Vector3((a.x + b.x) * 0.5f, 0.6f, (a.y + b.y) * 0.5f);
                        kit.TriangleFace(p, apex, q, outward);
                    }
                    kit.Paint(MenuM7Art.Cell(MenuM7Art.Land.Chimney));
                    kit.Box(new Vector3(3f, 10.5f, 1f), new Vector3(0.8f, 2.5f, 0.8f));
                    kit.Box(new Vector3(-3f, 10.2f, -1f), new Vector3(0.8f, 2f, 0.8f));
                    kit.Paint(MenuM7Art.Cell(MenuM7Art.Land.WindowDark));
                    foreach (float x in new[] { -5.5f, -3f, 2f, 4.5f })
                        foreach (float y in new[] { 2f, 4.5f })
                            kit.Box(new Vector3(x, y, -3.52f), new Vector3(1.2f, 1.6f, 0.1f));
                    kit.Box(new Vector3(-8.5f, 7.5f, -2.22f), new Vector3(1f, 1.5f, 0.1f));
                    kit.Box(new Vector3(9.5f, 2.2f, -2.02f), new Vector3(1.2f, 1.5f, 0.1f));
                    kit.Paint(MenuM7Art.Cell(MenuM7Art.Land.Door)).Box(new Vector3(-0.5f, 1.2f, -3.52f), new Vector3(1.6f, 2.4f, 0.1f));
                    var renderer = MeshPart(manor, "env.manor.mesh", "Manor", SaveMesh("M7_Manor", kit), art.Landmarks, false);
                    BatchStatic(renderer.gameObject);
                }

                // One upstairs window lights up at night. Kept where you move it, for a replacement model.
                var window = Part(manor, "env.manor.window", "Window Glow", out bool newWindow);
                if (newWindow) SetLocal(window, ManorWindow, Quaternion.identity);
                var quad = new MenuMeshKit().Local(1f);
                quad.Quad(new Vector3(-0.6f, -0.8f, 0f), new Vector3(-0.6f, 0.8f, 0f), new Vector3(0.6f, 0.8f, 0f), new Vector3(0.6f, -0.8f, 0f), Vector3.back);
                Dress(window, SaveMesh("M7_ManorWindow", quad), art.WindowGlow, false);
                return window.GetComponent<MeshRenderer>();
            }

            // A pitched roof over a box; the ridge runs along X (or Z when alongZ).
            static void Gable(MenuMeshKit kit, Vector3 eave, float halfLength, float halfDepth, float height, bool alongZ)
            {
                Vector3 P(float along, float across, float y) => eave + (alongZ ? new Vector3(across, y, along) : new Vector3(along, y, across));
                var ridgeA = P(-halfLength, 0f, height);
                var ridgeB = P(halfLength, 0f, height);
                foreach (float side in new[] { -1f, 1f })
                {
                    var normal = (alongZ ? new Vector3(side, 0f, 0f) : new Vector3(0f, 0f, side)) + Vector3.up;
                    kit.Quad(P(-halfLength, side * halfDepth, 0f), ridgeA, ridgeB, P(halfLength, side * halfDepth, 0f), normal);
                    var endNormal = alongZ ? new Vector3(0f, 0f, side) : new Vector3(side, 0f, 0f);
                    float end = side * halfLength;
                    kit.TriangleFace(P(end, -halfDepth, 0f), P(end, 0f, height), P(end, halfDepth, 0f), endNormal);
                }
            }

            // ---------- Particles and ambience ----------

            ParticleSystem Particles(Transform environment, string id, string name, Vector3 position, Material material,
                Action<ParticleSystem> setup)
            {
                var node = Part(environment, id, name, out _);
                SetLocal(node, position, Quaternion.identity);
                var system = node.GetComponent<ParticleSystem>();
                if (system == null) system = Undo.AddComponent<ParticleSystem>(node.gameObject);
                Undo.RecordObject(system, M7Undo);
                setup(system);
                var renderer = node.GetComponent<ParticleSystemRenderer>();
                Undo.RecordObject(renderer, M7Undo);
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                return system;
            }

            void SetupSeeds(ParticleSystem system)
            {
                var main = system.main;
                main.loop = true;
                main.prewarm = true;
                main.duration = 10f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.055f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(1f, 1f, 1f, 0.85f);
                main.gravityModifier = -0.003f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = config.dandelionMax;
                main.playOnAwake = true;
                var emission = system.emission;
                emission.enabled = true;
                emission.rateOverTime = Mathf.Max(0.5f, config.dandelionMax / 12f);
                var area = system.shape;
                area.enabled = true;
                area.shapeType = ParticleSystemShapeType.Box;
                area.scale = new Vector3(14f, 1.6f, 14f);
                var wind = config.windDirection.sqrMagnitude > 0.0001f ? config.windDirection.normalized : Vector2.right;
                var drift = system.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
                drift.x = new ParticleSystem.MinMaxCurve(wind.x * 0.25f);
                drift.y = new ParticleSystem.MinMaxCurve(0.01f);
                drift.z = new ParticleSystem.MinMaxCurve(wind.y * 0.25f);
                Noise(system, 0.12f, 0.25f, 0.1f);
                Fade(system, new[] { (0f, 0f), (0.1f, 1f), (0.85f, 1f), (1f, 0f) });
                var spin = system.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            }

            void SetupFireflies(ParticleSystem system)
            {
                var main = system.main;
                main.loop = true;
                main.prewarm = true;
                main.duration = 8f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
                main.startColor = new Color(0.82f, 1f, 0.45f, 1f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = config.fireflyMax;
                main.playOnAwake = true;
                var emission = system.emission;
                emission.enabled = true;
                emission.rateOverTime = Mathf.Max(0.5f, config.fireflyMax / 6f);
                var area = system.shape;
                area.enabled = true;
                area.shapeType = ParticleSystemShapeType.Box;
                area.scale = new Vector3(10f, 1.4f, 10f);
                Noise(system, 0.3f, 0.6f, 0.25f);
                // Slow blinking.
                Fade(system, new[] { (0f, 0f), (0.15f, 1f), (0.3f, 0.15f), (0.45f, 1f), (0.7f, 0.2f), (0.85f, 1f), (1f, 0f) });
            }

            static void Noise(ParticleSystem system, float strength, float frequency, float scroll)
            {
                var noise = system.noise;
                noise.enabled = true;
                noise.strength = strength;
                noise.frequency = frequency;
                noise.scrollSpeed = scroll;
                noise.quality = ParticleSystemNoiseQuality.Low;
            }

            static void Fade(ParticleSystem system, (float time, float alpha)[] keys)
            {
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    keys.Select(key => new GradientAlphaKey(key.alpha, key.time)).ToArray());
                var colour = system.colorOverLifetime;
                colour.enabled = true;
                colour.color = new ParticleSystem.MinMaxGradient(gradient);
            }

            AudioSource Ambience(Transform environment, string id, string name, AudioClip clip)
            {
                var node = Part(environment, id, name, out _);
                SetLocal(node, Vector3.zero, Quaternion.identity);
                var source = node.GetComponent<AudioSource>();
                if (source == null) source = Undo.AddComponent<AudioSource>(node.gameObject);
                Undo.RecordObject(source, M7Undo);
                source.clip = clip;
                source.loop = true;
                source.playOnAwake = true;
                source.spatialBlend = 0f;
                source.volume = 0f;
                source.priority = 200;
                var group = config.houseMixer != null ? config.houseMixer.FindMatchingGroups("Ambience").FirstOrDefault() : null;
                if (group != null) source.outputAudioMixerGroup = group;
                else Debug.LogWarning("[Menu M7] HouseMixer/Ambience is missing. Menu ambience plays unrouted.", node);
                return source;
            }
        }
    }
}
