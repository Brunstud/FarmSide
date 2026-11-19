using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Finale.EditorTools
{
    /// <summary>
    /// Procedural textures (FarmSide/Finale/Generate Textures -> Finale/Textures/*.png, tileable, mipmapped) and the
    /// finale materials (Finale/Materials). Lit materials: URP Lit, GPU instancing on, no emission, environment
    /// reflections off (nothing should mirror the skybox in the dark). Glow materials (doors, LEDs, wrist tag plate):
    /// FarmSide/Finale/Glow - the only self-lit surfaces of the finale.
    /// </summary>
    internal static class FinaleAssets
    {
        public const string TextureFolder = FinaleMenus.FinaleFolder + "/Textures";
        public const string GlowShaderPath = FinaleMenus.FinaleFolder + "/Shaders/FinaleGlow.shader";
        public const string GlowShaderName = "FarmSide/Finale/Glow";
        public const string TmpLitShaderPath = "Assets/TextMesh Pro/Shaders/TMP_SDF-URP Lit.shadergraph";

        static readonly string[] TextureNames = { "Finale_Concrete", "Finale_Rust", "Finale_GreenPaint", "Finale_Wood", "Finale_Hazard", "Finale_OilStain" };

        /// <summary>Every material the builders use.</summary>
        internal class Set
        {
            public Material Concrete, Floor, Rust, Green, Wood, Hazard, DarkMetal, Rubber, Glass, Oil, Porcelain;
            public Material Ribbon, TagPlate, Carve;
            public Material Led, DoorReturn, DoorExit, TagGlow;
        }

        // ================================================================== textures

        [MenuItem("FarmSide/Finale/Generate Textures")]
        public static void GenerateTexturesMenu()
        {
            GenerateTextures();
            EditorUtility.DisplayDialog("Generate Textures", $"已生成 {TextureNames.Length} 张贴图到 {TextureFolder}。", "OK");
        }

        public static bool TexturesMissing()
        {
            foreach (var n in TextureNames)
                if (AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{n}.png") == null) return true;
            return false;
        }

        public static void GenerateTextures()
        {
            FinaleMenus.EnsureFolder(TextureFolder);
            Write("Finale_Concrete", 512, false, Concrete);
            Write("Finale_Rust", 512, false, Rust);
            Write("Finale_GreenPaint", 512, false, GreenPaint);
            Write("Finale_Wood", 512, false, Wood);
            Write("Finale_Hazard", 256, false, Hazard);
            Write("Finale_OilStain", 256, true, OilStain);
            AssetDatabase.SaveAssets();
            Debug.Log("[Finale] textures generated in " + TextureFolder);
        }

        delegate Color Pixel(float u, float v, int x, int y, int size);

        static void Write(string name, int size, bool alpha, Pixel pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color c = pixel((x + 0.5f) / size, (y + 0.5f) / size, x, y, size);
                if (!alpha) c.a = 1f;
                px[y * size + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            string assetPath = $"{TextureFolder}/{name}.png";
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 2;
                ti.maxTextureSize = size;
                ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = alpha;
                ti.SaveAndReimport();
            }
        }

        // ---- tileable value noise ----

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static int Wrap(int i, int p) => ((i % p) + p) % p;

        static float Noise(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(Wrap(x0, px), Wrap(y0, py), seed), b = Hash(Wrap(x0 + 1, px), Wrap(y0, py), seed);
            float c = Hash(Wrap(x0, px), Wrap(y0 + 1, py), seed), d = Hash(Wrap(x0 + 1, px), Wrap(y0 + 1, py), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Fractal noise in 0..1, tileable over u, v in 0..1 (periods px, py doubled every octave).</summary>
        static float Fbm(float u, float v, int px, int py, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Noise(u * px, v * py, px, py, seed + o * 101);
                norm += amp;
                amp *= 0.5f;
                px *= 2;
                py *= 2;
            }
            return sum / norm;
        }

        static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1f);

        // ---- the textures ----

        static Color Concrete(float u, float v, int x, int y, int size)
        {
            float g = 0.42f + 0.22f * (Fbm(u, v, 4, 4, 5, 11) - 0.5f);
            g += (Hash(x, y, 3) - 0.5f) * 0.05f;                                  // grain
            float stain = Fbm(u, v, 2, 2, 3, 29);
            if (stain > 0.56f) g -= (stain - 0.56f) * 0.9f;                       // damp patches
            float streak = Noise(u * 24f, v * 3f, 24, 3, 47);
            if (streak > 0.7f) g -= (streak - 0.7f) * 0.25f;                      // vertical run-off
            if (Hash(x, y, 5) > 0.997f) g -= 0.12f;                                // pores
            g = Mathf.Clamp01(g);
            return Rgb(g, g * 0.985f, g * 0.95f);
        }

        static Color Rust(float u, float v, int x, int y, int size)
        {
            float n = Fbm(u, v, 6, 6, 5, 7);
            float pits = Fbm(u, v, 16, 16, 3, 19);
            var c = Color.Lerp(Rgb(0.20f, 0.10f, 0.06f), Rgb(0.56f, 0.27f, 0.10f), Mathf.SmoothStep(0.3f, 0.75f, n));
            if (pits > 0.66f) c *= 0.55f;
            c *= 0.9f + (Hash(x, y, 13) - 0.5f) * 0.12f;
            c.a = 1f;
            return c;
        }

        static Color GreenPaint(float u, float v, int x, int y, int size)
        {
            var paint = Rgb(0.11f, 0.22f, 0.15f) * (0.85f + 0.3f * Fbm(u, v, 8, 8, 4, 23));
            float wear = Fbm(u, v, 10, 10, 5, 31);
            var metal = Rgb(0.33f, 0.32f, 0.30f) * (0.85f + 0.2f * Hash(x, y, 9));
            var rust = Rgb(0.42f, 0.20f, 0.08f);
            Color c = paint;
            if (wear > 0.6f) c = Color.Lerp(paint, metal, Mathf.SmoothStep(0.6f, 0.66f, wear));
            if (wear > 0.7f) c = Color.Lerp(c, rust, Mathf.SmoothStep(0.7f, 0.78f, wear));
            c.a = 1f;
            return c;
        }

        static Color Wood(float u, float v, int x, int y, int size)
        {
            const int planks = 4;
            int plank = Mathf.FloorToInt(v * planks);
            float pv = v * planks - plank;
            float tone = 0.85f + 0.3f * Hash(plank, 0, 41);
            float grain = Noise(u * 4f + plank * 1.7f, v * 96f, 4, 96, 43) * 0.6f + Fbm(u, v, 2, 32, 3, 47) * 0.4f;
            var c = Color.Lerp(Rgb(0.28f, 0.18f, 0.10f), Rgb(0.52f, 0.36f, 0.20f), grain) * tone;
            if (pv < 0.03f || pv > 0.97f) c *= 0.35f;                             // seams between planks
            float dirt = Fbm(u, v, 3, 3, 3, 53);
            if (dirt > 0.6f) c *= 1f - (dirt - 0.6f) * 1.2f;
            c.a = 1f;
            return c;
        }

        static Color Hazard(float u, float v, int x, int y, int size)
        {
            int period = size / 4;
            bool yellow = Wrap(x + y, period) < period / 2;
            var c = yellow ? Rgb(0.80f, 0.60f, 0.06f) : Rgb(0.05f, 0.05f, 0.05f);
            float wear = Fbm(u, v, 8, 8, 4, 61);
            if (wear > 0.62f) c = Color.Lerp(c, Rgb(0.36f, 0.35f, 0.33f), Mathf.SmoothStep(0.62f, 0.72f, wear));
            c *= 0.9f + (Hash(x, y, 67) - 0.5f) * 0.1f;
            c.a = 1f;
            return c;
        }

        static Color OilStain(float u, float v, int x, int y, int size)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            float r = d + (Fbm(u, v, 4, 4, 4, 71) - 0.5f) * 0.45f;
            float a = Mathf.SmoothStep(0.85f, 0.35f, r) * (0.65f + 0.35f * Fbm(u, v, 12, 12, 3, 73));
            return new Color(0.035f, 0.03f, 0.025f, Mathf.Clamp01(a) * 0.9f);
        }

        // ================================================================== materials

        public static Set Materials(FinaleConfig cfg)
        {
            if (TexturesMissing()) GenerateTextures();
            Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{n}.png");

            var s = new Set
            {
                Concrete = Lit("Finale_Concrete", T("Finale_Concrete"), cfg.concreteTint, 0f, 0.15f),
                Floor = Lit("Finale_ConcreteFloor", T("Finale_Concrete"), cfg.floorTint, 0f, 0.25f),
                Rust = Lit("Finale_RustMetal", T("Finale_Rust"), Color.white, 0.3f, 0.25f),
                Green = Lit("Finale_GreenPaint", T("Finale_GreenPaint"), Color.white, 0.2f, 0.35f),
                Wood = Lit("Finale_Wood", T("Finale_Wood"), Color.white, 0f, 0.1f),
                Hazard = Lit("Finale_Hazard", T("Finale_Hazard"), Color.white, 0f, 0.2f),
                DarkMetal = Lit("Finale_DarkMetal", T("Finale_Rust"), new Color(0.32f, 0.32f, 0.34f), 0.5f, 0.35f),
                Rubber = Lit("Finale_Rubber", null, new Color(0.05f, 0.05f, 0.05f), 0f, 0.2f),
                Glass = Lit("Finale_BulbGlass", null, new Color(0.55f, 0.55f, 0.52f), 0f, 0.85f),
                Oil = Lit("Finale_OilStain", T("Finale_OilStain"), Color.white, 0f, 0.6f),
                Porcelain = PorcelainMaterial(),
                Ribbon = Lit("Finale_Ribbon", null, new Color(0.30f, 0.06f, 0.07f), 0f, 0.25f),
                TagPlate = Lit("Finale_TagPlate", null, new Color(0.55f, 0.46f, 0.28f), 0.6f, 0.5f),
                Carve = Lit("Finale_Carve", null, cfg.carveColor, 0f, 0f),
                Led = Glow("Finale_StandbyLED", new Color(1f, 0.04f, 0.02f), 2f),
                DoorReturn = Glow("Finale_DoorReturn", cfg.returnDoorColor, cfg.doorGlowIntensity),
                DoorExit = Glow("Finale_DoorExit", cfg.exitDoorColor, cfg.doorGlowIntensity),
                TagGlow = Glow("Finale_TagGlow", cfg.wristTagPlateGlow, 1f),
            };
            MakeTransparent(s.Oil);
            return s;
        }

        /// <summary>Chaser_Porcelain (also the robot parts): no skybox reflections.</summary>
        public static Material PorcelainMaterial() => FinaleMenus.GetMaterial("Chaser_Porcelain", FinaleMenus.LitShader, m =>
        {
            FinaleMenus.SetColor(m, "_BaseColor", new Color32(0xC9, 0xC6, 0xC0, 0xFF));
            FinaleMenus.SetFloat(m, "_Smoothness", 0.55f);
            FinaleMenus.SetFloat(m, "_Metallic", 0f);
            NoReflections(m);
            m.enableInstancing = true;
        });

        static Material Lit(string name, Texture2D tex, Color tint, float metallic, float smoothness) =>
            FinaleMenus.GetMaterial(name, FinaleMenus.LitShader, m =>
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                FinaleMenus.SetColor(m, "_BaseColor", tint);
                FinaleMenus.SetFloat(m, "_Metallic", metallic);
                FinaleMenus.SetFloat(m, "_Smoothness", smoothness);
                FinaleMenus.SetColor(m, "_EmissionColor", Color.black);
                m.DisableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                NoReflections(m);
                m.enableInstancing = true;
            });

        static Material Glow(string name, Color color, float intensity)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(GlowShaderPath);
            if (shader == null) shader = Shader.Find(GlowShaderName);
            bool custom = shader != null;
            if (!custom) Debug.LogWarning($"[Finale] {GlowShaderName} not found; {name} uses URP Unlit (it will fade in the fog).");
            string shaderName = custom ? shader.name : FinaleMenus.UnlitShader;
            return FinaleMenus.GetMaterial(name, shaderName, m =>
            {
                if (m.HasProperty("_Intensity"))
                {
                    m.SetColor("_BaseColor", color);
                    m.SetFloat("_Intensity", intensity);
                }
                else
                {
                    FinaleMenus.SetColor(m, "_BaseColor", color * intensity);
                }
                m.enableInstancing = true;
            });
        }

        static void NoReflections(Material m)
        {
            FinaleMenus.SetFloat(m, "_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        /// <summary>URP Lit, alpha blended (oil stains on the floor).</summary>
        static void MakeTransparent(Material m)
        {
            if (m == null) return;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
        }
    }
}
