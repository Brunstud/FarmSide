using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Menu
{
    // GPU-instanced grass and wildflowers around the farm stand. Instances are generated
    // deterministically from MenuMeadowShape, so nothing per blade is saved in the scene.
    // Grass is split into angular sectors, so each camera culls whole chunks; no shadows are cast.
    [ExecuteAlways]
    public sealed class MenuGrassField : MonoBehaviour
    {
        public const int Sectors = 8;
        const int MaxPerDraw = 500; // stays under the per-draw instance limit with Single Pass Instanced (doubled instances)

        [Serializable]
        public struct KeepOut
        {
            [Tooltip("Stand arc centre (x, z) in Menu_root space.")]
            public Vector2 standCentre;
            [Tooltip("Counter footprint: inner radius, outer radius, half angle (degrees).")]
            public Vector3 standSector;
            [Tooltip("Circles (x, z, radius): posts, tree trunk.")]
            public Vector3[] circles;
            [Tooltip("Road centre line (x, z).")]
            public Vector2[] road;
            public float roadClearance;
        }

        public sealed class Plan
        {
            public readonly List<Matrix4x4>[] grass = new List<Matrix4x4>[Sectors];
            public readonly List<Matrix4x4>[] flowers = { new(), new(), new() };
            public int Clumps, Flowers;

            public Plan()
            {
                for (int i = 0; i < Sectors; i++) grass[i] = new List<Matrix4x4>();
            }

            public int DrawCalls
            {
                get
                {
                    int draws = 0;
                    foreach (var chunk in grass) draws += (chunk.Count + MaxPerDraw - 1) / MaxPerDraw;
                    foreach (var chunk in flowers) draws += (chunk.Count + MaxPerDraw - 1) / MaxPerDraw;
                    return draws;
                }
            }
        }

        [SerializeField] MenuConfig config;
        [SerializeField] Material material;
        [SerializeField] KeepOut keepOut;
        [SerializeField] int seed = 417;

        static readonly Color[] FlowerColours = { new(0.96f, 0.62f, 0.74f), new(0.99f, 0.86f, 0.32f), new(0.97f, 0.96f, 0.92f) };

        Mesh clump;
        readonly Mesh[] flowerMeshes = new Mesh[3];
        Material runtimeMaterial;
        Matrix4x4[][] grassData, flowerData;
        Bounds[] grassBounds, flowerBounds;
        Matrix4x4 builtFor;

        public void Configure(MenuConfig settings, Material grassMaterial, KeepOut exclusions)
        {
            config = settings;
            material = grassMaterial;
            keepOut = exclusions;
            if (isActiveAndEnabled) Rebuild();
        }

        void OnEnable()
        {
            Rebuild();
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            Release();
        }

        bool dirty;

        // Rebuilding creates objects, which OnValidate must not do; defer it to the next draw.
        void OnValidate() => dirty = true;

        void Release()
        {
            Destroy(clump);
            for (int i = 0; i < flowerMeshes.Length; i++) Destroy(flowerMeshes[i]);
            Destroy(runtimeMaterial);
            grassData = flowerData = null;

            static void Destroy(UnityEngine.Object item)
            {
                if (item == null) return;
                if (Application.isPlaying) UnityEngine.Object.Destroy(item);
                else UnityEngine.Object.DestroyImmediate(item);
            }
        }

        public void Rebuild()
        {
            Release();
            dirty = false;
            if (config == null || material == null) return;

            clump = BuildClump(seed);
            for (int i = 0; i < flowerMeshes.Length; i++) flowerMeshes[i] = BuildFlower(FlowerColours[i]);
            runtimeMaterial = new Material(material) { name = material.name + " (Runtime)", hideFlags = HideFlags.HideAndDontSave, enableInstancing = true };
            runtimeMaterial.SetColor("_BaseColor", config.grassBase);
            runtimeMaterial.SetColor("_TipColor", config.grassTip);
            var wind = config.windDirection.sqrMagnitude > 0.0001f ? config.windDirection.normalized : Vector2.right;
            runtimeMaterial.SetVector("_Wind", new Vector4(wind.x, wind.y, config.windStrength, config.windSpeed));

            // Instances are laid out in Menu_root space.
            builtFor = transform.root.localToWorldMatrix;
            var plan = BuildPlan(config, keepOut, seed);
            grassData = ToWorld(plan.grass, out grassBounds, 1.2f);
            flowerData = ToWorld(plan.flowers, out flowerBounds, 0.6f);
        }

        Matrix4x4[][] ToWorld(List<Matrix4x4>[] chunks, out Bounds[] bounds, float height)
        {
            var result = new Matrix4x4[chunks.Length][];
            bounds = new Bounds[chunks.Length];
            for (int c = 0; c < chunks.Length; c++)
            {
                var data = new Matrix4x4[chunks[c].Count];
                var box = new Bounds();
                for (int i = 0; i < data.Length; i++)
                {
                    data[i] = builtFor * chunks[c][i];
                    var p = data[i].GetColumn(3);
                    if (i == 0) box = new Bounds(p, Vector3.zero);
                    else box.Encapsulate(p);
                }
                box.Expand(new Vector3(1f, height * 2f, 1f));
                box.center += Vector3.up * height * 0.5f;
                result[c] = data;
                bounds[c] = box;
            }
            return result;
        }

        void Draw(ScriptableRenderContext context, Camera viewer)
        {
            if (viewer == null) return;
            if (dirty) Rebuild();
            if (grassData == null || runtimeMaterial == null) return;
            if (viewer.cameraType == CameraType.Preview || viewer.cameraType == CameraType.Reflection) return;
            if ((viewer.cullingMask & (1 << gameObject.layer)) == 0) return;
            if (dirty || transform.root.localToWorldMatrix != builtFor) Rebuild();

            var parameters = new RenderParams(runtimeMaterial)
            {
                camera = viewer,
                layer = gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.BlendProbes,
            };
            for (int c = 0; c < grassData.Length; c++) Submit(parameters, clump, grassData[c], grassBounds[c]);
            for (int c = 0; c < flowerData.Length; c++) Submit(parameters, flowerMeshes[c], flowerData[c], flowerBounds[c]);
        }

        static void Submit(RenderParams parameters, Mesh mesh, Matrix4x4[] data, Bounds bounds)
        {
            if (data.Length == 0 || mesh == null) return;
            parameters.worldBounds = bounds;
            for (int start = 0; start < data.Length; start += MaxPerDraw)
                Graphics.RenderMeshInstanced(parameters, mesh, 0, data, Mathf.Min(MaxPerDraw, data.Length - start), start);
        }

        // ---------- Placement ----------

        public static bool IsKeptOut(Vector2 point, KeepOut keepOut)
        {
            var local = point - keepOut.standCentre;
            float radius = local.magnitude;
            if (radius >= keepOut.standSector.x && radius <= keepOut.standSector.y &&
                Mathf.Abs(Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg) <= keepOut.standSector.z) return true;
            if (keepOut.circles != null)
                foreach (var circle in keepOut.circles)
                    if ((point - new Vector2(circle.x, circle.y)).sqrMagnitude < circle.z * circle.z) return true;
            if (keepOut.road != null)
                for (int i = 0; i + 1 < keepOut.road.Length; i++)
                    if (DistanceToSegment(point, keepOut.road[i], keepOut.road[i + 1]) < keepOut.roadClearance) return true;
            return false;
        }

        static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector2.Distance(point, a + ab * t);
        }

        /// <summary>Deterministic instance layout in Menu_root space.</summary>
        public static Plan BuildPlan(MenuConfig config, KeepOut keepOut, int seed)
        {
            var plan = new Plan();
            var shape = config.MeadowShape;
            var random = new System.Random(seed);
            float Next() => (float)random.NextDouble();
            float radius = config.grassRadius;
            int target = Mathf.Min(config.grassMaxClumps, Mathf.RoundToInt(config.grassDensity * Mathf.PI * radius * radius));

            for (int attempt = 0; attempt < target * 8 && plan.Clumps < target; attempt++)
            {
                float r = radius * Mathf.Sqrt(Next());
                float angle = Next() * Mathf.PI * 2f;
                // Twice as dense at the player's feet as at the edge of the field.
                if (Next() > Mathf.Lerp(1f, 0.5f, r / radius)) continue;
                var point = new Vector2(Mathf.Sin(angle) * r, Mathf.Cos(angle) * r);
                if (IsKeptOut(point, keepOut)) continue;

                float edge = MenuMeadowShape.BoundaryDistance(point, shape);
                float boost = 1f + config.boundaryGrassBoost * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.4f, 0.8f, edge));
                float height = Mathf.Lerp(config.grassHeight.x, config.grassHeight.y, Next()) * boost;
                var rotation = Quaternion.Euler((Next() - 0.5f) * 14f, Next() * 360f, (Next() - 0.5f) * 14f);
                var position = new Vector3(point.x, MenuMeadowShape.Height(point, shape), point.y);
                int sector = Mathf.Clamp(Mathf.FloorToInt(angle / (Mathf.PI * 2f) * Sectors), 0, Sectors - 1);
                plan.grass[sector].Add(Matrix4x4.TRS(position, rotation, new Vector3(1f, height, 1f)));
                plan.Clumps++;
            }

            // Wildflowers grow in loose patches.
            int patches = Mathf.Max(1, config.wildflowerCount / 30);
            var centres = new Vector2[patches];
            for (int i = 0; i < patches; i++)
            {
                float r = Mathf.Lerp(2.5f, radius * 0.95f, Mathf.Sqrt(Next()));
                float angle = Next() * Mathf.PI * 2f;
                centres[i] = new Vector2(Mathf.Sin(angle) * r, Mathf.Cos(angle) * r);
            }
            for (int attempt = 0; attempt < config.wildflowerCount * 6 && plan.Flowers < config.wildflowerCount; attempt++)
            {
                var centre = centres[attempt % patches];
                var point = centre + new Vector2(Next() - 0.5f, Next() - 0.5f) * 2.4f * Next();
                if (point.magnitude > radius || IsKeptOut(point, keepOut)) continue;
                float height = Mathf.Lerp(0.22f, 0.34f, Next());
                var position = new Vector3(point.x, MenuMeadowShape.Height(point, shape), point.y);
                var rotation = Quaternion.Euler((Next() - 0.5f) * 10f, Next() * 360f, (Next() - 0.5f) * 10f);
                plan.flowers[attempt % 3].Add(Matrix4x4.TRS(position, rotation, new Vector3(1f, height, 1f)));
                plan.Flowers++;
            }
            return plan;
        }

        // ---------- Meshes (unit height; instances scale Y to metres) ----------

        public static Mesh BuildClump(int seed)
        {
            var random = new System.Random(seed * 31 + 7);
            float Next() => (float)random.NextDouble();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int blade = 0; blade < 6; blade++)
            {
                float yaw = Next() * Mathf.PI * 2f;
                var right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
                var forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
                float rootAngle = Next() * Mathf.PI * 2f, rootDistance = Mathf.Sqrt(Next()) * 0.09f;
                var root = new Vector3(Mathf.Cos(rootAngle), 0f, Mathf.Sin(rootAngle)) * rootDistance;
                float height = Mathf.Lerp(0.7f, 1.05f, Next());
                float width = Mathf.Lerp(0.028f, 0.040f, Next());
                float bend = Mathf.Lerp(0.06f, 0.18f, Next());
                float tint = Next();
                var normal = (forward + Vector3.up * 0.5f).normalized;
                int i = vertices.Count;
                vertices.Add(root - right * width * 0.5f);
                vertices.Add(root + right * width * 0.5f);
                vertices.Add(root - right * width * 0.38f + forward * bend * 0.3f + Vector3.up * height * 0.5f);
                vertices.Add(root + right * width * 0.38f + forward * bend * 0.3f + Vector3.up * height * 0.5f);
                vertices.Add(root + forward * bend + Vector3.up * height);
                foreach (float y in new[] { 0f, 0f, 0.5f, 0.5f, 1f })
                {
                    normals.Add(normal);
                    uvs.Add(new Vector2(tint, y));
                }
                // Front faces (clockwise from the front) match the blade normal.
                triangles.AddRange(new[] { i, i + 3, i + 2, i, i + 1, i + 3, i + 2, i + 3, i + 4 });
            }
            var mesh = new Mesh { name = "Menu Grass Clump", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(new List<Color>(new Color[vertices.Count]).ConvertAll(_ => Color.white));
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildFlower(Color petals)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var triangles = new List<int>();

            void Vertex(Vector3 position, Vector3 normal, float height, Color colour)
            {
                vertices.Add(position);
                normals.Add(normal);
                uvs.Add(new Vector2(0.5f, height));
                colours.Add(colour);
            }

            // Two crossed stem quads.
            var stem = new Color(0.85f, 1f, 0.85f, 1f);
            for (int q = 0; q < 2; q++)
            {
                var side = q == 0 ? Vector3.right : Vector3.forward;
                var normal = q == 0 ? Vector3.forward : Vector3.left;
                int i = vertices.Count;
                Vertex(-side * 0.004f, normal, 0f, stem);
                Vertex(side * 0.004f, normal, 0f, stem);
                Vertex(-side * 0.003f + Vector3.up, normal, 1f, stem);
                Vertex(side * 0.003f + Vector3.up, normal, 1f, stem);
                triangles.AddRange(new[] { i, i + 3, i + 2, i, i + 1, i + 3 });
            }

            // A five-petal star head and a yellow centre, petals in vertex colour (alpha 0 = unshaded by the gradient).
            var petal = new Color(petals.r, petals.g, petals.b, 0f);
            var heart = new Color(0.98f, 0.72f, 0.20f, 0f);
            int centre = vertices.Count;
            Vertex(Vector3.up * 1.01f, Vector3.up, 1f, heart);
            for (int k = 0; k < 10; k++)
            {
                float angle = k * Mathf.PI / 5f;
                float r = k % 2 == 0 ? 0.034f : 0.014f;
                Vertex(new Vector3(Mathf.Cos(angle) * r, 1f, Mathf.Sin(angle) * r), Vector3.up, 1f, k % 2 == 0 ? petal : heart);
            }
            for (int k = 0; k < 10; k++) triangles.AddRange(new[] { centre, centre + 1 + (k + 1) % 10, centre + 1 + k });

            var mesh = new Mesh { name = "Menu Wildflower", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Worst-case budget if every chunk is in view. Safe to call in Edit Mode.</summary>
        public (int drawCalls, int triangles, int clumps, int flowers) Estimate()
        {
            if (config == null) return default;
            var plan = BuildPlan(config, keepOut, seed);
            var grassMesh = BuildClump(seed);
            var flowerMesh = BuildFlower(Color.white);
            int triangles = plan.Clumps * (int)(grassMesh.GetIndexCount(0) / 3) + plan.Flowers * (int)(flowerMesh.GetIndexCount(0) / 3);
            UnityEngine.Object.DestroyImmediate(grassMesh);
            UnityEngine.Object.DestroyImmediate(flowerMesh);
            return (plan.DrawCalls, triangles, plan.Clumps, plan.Flowers);
        }
    }
}
