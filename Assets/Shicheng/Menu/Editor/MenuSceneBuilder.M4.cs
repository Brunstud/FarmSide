using FarmSide.Finale;
using KuriSubtitle;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Menu
{
    static partial class MenuSceneBuilder
    {
        static void BuildCourtyard(Transform environment, MenuConfig config, Material grass, Material wood)
        {
            var yard = Child(environment, "Courtyard");
            yard.localPosition = new Vector3(0f, 0f, 0.6f);
            var ground = yard.gameObject.AddComponent<BoxCollider>();
            ground.size = new Vector3(config.groundSize.x, config.groundDepth, config.groundSize.y);
            ground.center = Vector3.down * (config.groundDepth * 0.5f);

            const int sides = 64;
            float[] rings = { 0f, 0.05f, 0.13f, 0.25f, 0.45f, 0.70f, 0.88f, 1f };
            var vertices = new Vector3[1 + sides * rings.Length];
            var indices = new int[3 * sides * (1 + 2 * (rings.Length - 1))];
            float halfX = config.groundSize.x * 0.5f;
            float halfZ = config.groundSize.y * 0.5f;
            float range = Mathf.Max(config.meadowRadius, Mathf.Max(halfX, halfZ) + 10f);
            int nextTriangle = 0;
            for (int ring = 0; ring < rings.Length; ring++)
            {
                float t = rings[ring];
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * (2f * Mathf.PI / sides);
                    int a = 1 + ring * sides + i;
                    int b = 1 + ring * sides + (i + 1) % sides;
                    vertices[a] = new Vector3(
                        Mathf.Cos(angle) * Mathf.Lerp(halfX + 1.25f, range, t),
                        MeadowHeight(t, angle, config.meadowRise),
                        Mathf.Sin(angle) * Mathf.Lerp(halfZ + 1.25f, range, t));
                    if (ring == 0)
                    {
                        AddTriangle(0, b, a);
                    }
                    else
                    {
                        AddTriangle(a - sides, b - sides, a);
                        AddTriangle(b - sides, b, a);
                    }
                }
            }

            var meadow = new Mesh { name = "Menu Meadow", vertices = vertices, triangles = indices };
            meadow.RecalculateNormals();
            var mesh = SaveMenuMesh("MenuMeadow", meadow);
            var terrain = MeshObject(yard, "Continuous Meadow", mesh, grass);
            terrain.receiveShadows = true;

            var fence = Child(yard, "Low Wooden Fence");
            float x = halfX + 0.17f;
            float z = halfZ + 0.16f;
            FenceRun(new Vector3(-x, 0f, -0.4f), new Vector3(-x, 0f, z), 2);
            FenceRun(new Vector3(x, 0f, -0.4f), new Vector3(x, 0f, z), 2);
            FenceRun(new Vector3(-x, 0f, z), new Vector3(x, 0f, z), 3, false);

            var decorations = Child(yard, "Meadow Border");
            var foliage = MaterialAsset("Menu_Foliage", grass.shader, Color.Lerp(config.grass, new Color(0.14f, 0.26f, 0.13f), 0.66f));
            var flowers = MaterialAsset("Menu_Flowers", grass.shader, new Color(0.88f, 0.70f, 0.32f));
            var stone = MaterialAsset("Menu_Fieldstone", grass.shader, new Color(0.39f, 0.38f, 0.30f));
            var clumpMesh = SaveMenuMesh("MenuMeadowClump", CreateClump());
            var random = new System.Random(417);
            for (int i = 0; i < Mathf.Clamp(config.borderPlants, 0, 24); i++)
            {
                bool left = i % 2 == 0;
                float across = (left ? -1f : 1f) * (halfX - 0.32f + (float)random.NextDouble() * 0.45f);
                float lengthwise = Mathf.Lerp(-0.48f, z - 0.2f, (float)random.NextDouble());
                float size = Mathf.Lerp(0.10f, 0.25f, (float)random.NextDouble());
                bool rock = i % 5 == 0;
                var plant = MeshObject(decorations, rock ? "Fieldstone" : "Plant", clumpMesh, rock ? stone : foliage).transform;
                plant.localPosition = new Vector3(across, size * 0.38f, lengthwise);
                plant.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 180f, 0f);
                plant.localScale = new Vector3(size * 1.3f, size * (rock ? 0.50f : 1f), size);
                if (!rock && i % 3 == 1)
                {
                    var flower = MeshObject(decorations, "Wildflower", clumpMesh, flowers).transform;
                    flower.localPosition = plant.localPosition + Vector3.up * (size * 0.91f);
                    flower.localScale = new Vector3(0.049f, 0.031f, 0.049f);
                }
            }

            var backdrop = Child(yard, "Distant Tree Silhouettes");
            for (int i = 0; i < 6; i++)
            {
                float angle = (i + 0.65f) * Mathf.PI / 6f;
                float t = i % 2 == 0 ? 0.25f : 0.45f;
                float px = Mathf.Cos(angle) * Mathf.Lerp(halfX + 1.25f, range, t);
                float pz = Mathf.Sin(angle) * Mathf.Lerp(halfZ + 1.25f, range, t);
                float py = MeadowHeight(t, angle, config.meadowRise);
                float height = Mathf.Lerp(2.8f, 4.5f, (float)random.NextDouble());
                var trunk = Box(backdrop, "Trunk", new Vector3(px, py + height * 0.25f, pz),
                    new Vector3(0.32f, height * 0.60f, 0.32f), wood);
                trunk.shadowCastingMode = ShadowCastingMode.Off;
                var crown = MeshObject(backdrop, "Canopy", clumpMesh, foliage).transform;
                crown.localPosition = new Vector3(px, py + height * 0.69f, pz);
                crown.localScale = new Vector3(height * 0.46f, height * 0.52f, height * 0.41f);
            }

            void AddTriangle(int a, int b, int c)
            {
                indices[nextTriangle++] = a;
                indices[nextTriangle++] = b;
                indices[nextTriangle++] = c;
            }

            void FenceRun(Vector3 a, Vector3 b, int spans, bool endPosts = true)
            {
                for (int j = endPosts ? 0 : 1; j <= (endPosts ? spans : spans - 1); j++)
                {
                    var center = Vector3.Lerp(a, b, j / (float)spans) + Vector3.up * (config.fenceHeight * 0.49f);
                    Box(fence, "Post", center, new Vector3(0.12f, config.fenceHeight, 0.12f), wood)
                        .shadowCastingMode = ShadowCastingMode.Off;
                }
                for (int rail = 1; rail <= 2; rail++)
                {
                    var center = (a + b) * 0.5f + Vector3.up * (config.fenceHeight * rail * 0.35f);
                    var bar = Box(fence, "Rail", center, new Vector3(0.072f, 0.10f, Vector3.Distance(a, b)), wood);
                    bar.transform.localRotation = Quaternion.LookRotation(b - a);
                    bar.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        static float MeadowHeight(float t, float angle, float rise)
        {
            float hill = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f));
            float shape = 0.75f + 0.22f * Mathf.Cos(angle * 3f + t * 4f) + 0.12f * Mathf.Sin(angle * 7f);
            return rise * hill * shape - rise * Mathf.SmoothStep(0f, 0.82f, Mathf.InverseLerp(0.73f, 1f, t));
        }

        static Mesh CreateClump()
        {
            var mesh = new Mesh
            {
                name = "Meadow Clump",
                vertices = new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.forward, Vector3.left, Vector3.back },
                triangles = new[] { 0,3,2, 0,4,3, 0,5,4, 0,2,5, 1,2,3, 1,3,4, 1,4,5, 1,5,2 },
            };
            mesh.RecalculateNormals();
            return mesh;
        }

        static Mesh SaveMenuMesh(string name, Mesh mesh)
        {
            EnsureGeneratedAssets();
            var path = $"{GeneratedAssets}/{name}.asset";
            var stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (stored == null)
            {
                RequireUnusedPath(path);
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, stored);
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(stored);
            AssetDatabase.SaveAssetIfDirty(stored);
            return stored;
        }

        static MeshRenderer MeshObject(Transform parent, string name, Mesh mesh, Material material)
        {
            var node = Child(parent, name).gameObject;
            node.isStatic = true;
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        static SubtitlePlayer BuildKuriSubtitle(Transform stand, string name, MenuConfig config,
            SubtitleStyle style, SubtitleFontSet fonts)
        {
            var canvas = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            var rect = (RectTransform)canvas.transform;
            rect.SetParent(stand, false);
            rect.localPosition = Vector3.up * config.subtitleHeight;
            rect.localScale = Vector3.one * config.subtitleScale;
            rect.sizeDelta = new Vector2(800f, 400f);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            var sub = UiRect(rect, "Subtitle", Vector2.zero, rect.sizeDelta);
            sub.pivot = new Vector2(0.5f, 0f);
            sub.anchoredPosition = Vector2.zero;
            var player = sub.gameObject.AddComponent<SubtitlePlayer>();
            player.ConfigureEnglish(style, fonts);
            var anchor = canvas.AddComponent<NpcSubtitleAnchor>();
            anchor.owner = stand;
            anchor.player = player;
            anchor.mode = NpcSubtitleAnchor.Mode.FollowAround;
            anchor.height = config.subtitleHeight;
            anchor.radius = config.subtitleRadius;
            anchor.referenceDistance = config.subtitleReferenceDistance;
            anchor.maxScaleFactor = config.subtitleMaxScale;
            return player;
        }

        static void BuildEyeTransition(GameObject root, MenuConfig config)
        {
            EnsureGeneratedAssets();
            string path = GeneratedAssets + "/MenuEyeFade.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = RequireShader("FarmSide/MenuEyeFade");
                RequireUnusedPath(path);
                material = new Material(shader) { name = "Menu Eye Fade" };
                AssetDatabase.CreateAsset(material, path);
            }
            var fader = root.AddComponent<ScreenFader>();
            fader.fadeMaterial = material;
            root.AddComponent<VrEyeTransition>().Configure(fader, config.eyeFadeOut, config.eyeFadeIn, config.eyeClosedTimeout);
        }
    }
}
