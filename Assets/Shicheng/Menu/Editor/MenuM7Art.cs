using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;

namespace FarmSide.Menu
{
    // Procedural art for the M7 menu. Textures, fonts and audio are only written when missing, so
    // hand-painted replacements at the same paths are kept. Materials are created once and then
    // only have missing texture slots filled.
    sealed class MenuM7Art
    {
        public const string Root = "Assets/Shicheng/Menu/Generated/M7";
        const string HandFontSource = "Assets/Yunfan/Fonts/PatrickHand-Regular.ttf";
        const string Charset = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·’…—";

        // Palette cells (8 x 8 grid). Keep indices stable: meshes store the UVs.
        public enum Paint
        {
            TomatoRed, TomatoDark, Leaf, Carrot, Honey, LidRed, Porcelain, Tea,
            Wicker, Paper, Twine, FlowerPink, FlowerYellow, FlowerBlue, Glass, Burlap,
            BurlapDark, Label, SeedPrint, Straw, PorcelainBlue, White, Stem, Soil,
        }

        static readonly Color32[] PaintColors =
        {
            new(219, 51, 36, 255), new(158, 31, 23, 255), new(84, 140, 56, 255), new(242, 133, 36, 255),
            new(237, 158, 31, 255), new(199, 56, 46, 255), new(245, 240, 227, 255), new(115, 64, 28, 255),
            new(194, 148, 87, 255), new(247, 237, 209, 255), new(179, 148, 102, 255), new(242, 153, 184, 255),
            new(250, 217, 77, 255), new(140, 158, 235, 255), new(184, 219, 219, 255), new(184, 153, 107, 255),
            new(140, 112, 77, 255), new(242, 224, 158, 255), new(115, 158, 89, 255), new(224, 199, 115, 255),
            new(128, 168, 217, 255), new(255, 255, 255, 255), new(56, 102, 41, 255), new(102, 71, 46, 255),
        };

        public static Vector2 Cell(Paint paint)
        {
            int i = (int)paint;
            return new Vector2((i % 8 + 0.5f) / 8f, (i / 8 + 0.5f) / 8f);
        }

        // Doodle atlas: 4 x 2 cells.
        // V0.2: the story's host is the deer, friend #2 is the hedgehog (three study books, KuriCharacterBible 32).
        public enum Doodle { Rabbit, Hedgehog, Fox, Cat, Sheep, Flower, Circle, Smudge }

        public static Rect DoodleRect(Doodle doodle)
        {
            int i = (int)doodle;
            return new Rect(i % 4 * 0.25f, i / 4 * 0.5f, 0.25f, 0.5f);
        }

        readonly MenuConfig config;
        public Texture2D Wood, Slate, Chalk, Stripes, Palette, Doodles, Strike, TitleStar;
        public Material StandWood, SignRest, SignHover, SignPressed, SignHighlight, SlateMat, Awning, Props, DoodleMat, StrikeMat, StarMat;
        public TMP_FontAsset ChalkFont;
        public Material ChalkText, InkText;
        public AudioClip WoodKnock;

        // Environment (Phase 2).
        public enum Land
        {
            Bark, LeafDark, Leaf, LeafLight, Rope, SeatWood, WallCream, WallStone,
            RoofDark, RoofRed, WindowDark, Timber, Sail, Chimney, Door, Hay,
        }

        static readonly Color32[] LandColors =
        {
            new(92, 64, 42, 255), new(52, 92, 44, 255), new(78, 128, 56, 255), new(118, 160, 72, 255),
            new(196, 170, 120, 255), new(150, 104, 64, 255), new(236, 226, 204, 255), new(150, 142, 132, 255),
            new(64, 58, 66, 255), new(140, 70, 56, 255), new(40, 40, 52, 255), new(110, 80, 56, 255),
            new(232, 222, 198, 255), new(120, 100, 92, 255), new(70, 50, 40, 255), new(214, 190, 120, 255),
        };

        public static Vector2 Cell(Land land)
        {
            int i = (int)land;
            return new Vector2((i % 8 + 0.5f) / 8f, (i / 8 + 0.5f) / 8f);
        }

        public Texture2D MeadowGround, DirtRoad, LandPalette, SeedPuff, FireflyGlow;
        public Material Meadow, Road, Landmarks, WindowGlow, Grass, Dandelion, Firefly;
        public AudioClip AmbienceDay, AmbienceNight;

        public MenuM7Art(MenuConfig settings)
        {
            config = settings;
            Folder("Textures");
            Folder("Materials");
            Folder("Meshes");
            Folder("Fonts");
            Folder("Audio");

            Wood = TextureAsset("M7_WoodGrain", 256, 256, WoodPixel, TextureWrapMode.Repeat, true, false);
            Slate = TextureAsset("M7_Slate", 512, 384, SlatePixel, TextureWrapMode.Clamp, true, false);
            Chalk = TextureAsset("M7_ChalkGrain", 128, 128, ChalkPixel, TextureWrapMode.Repeat, true, false);
            Stripes = TextureAsset("M7_AwningStripes", 64, 8, StripePixel, TextureWrapMode.Repeat, true, false);
            Palette = TextureAsset("M7_PropPalette", 64, 64, PalettePixel, TextureWrapMode.Clamp, false, false, FilterMode.Point);
            Doodles = DoodleAtlas();

            var simpleLit = Require("Universal Render Pipeline/Simple Lit");
            var unlit = Require("Universal Render Pipeline/Unlit");
            StandWood = MaterialAsset("M7_StandWood", simpleLit, Wood, config.standWood);
            SignRest = MaterialAsset("M7_Sign_Rest", simpleLit, Wood, config.signWood);
            SignHover = MaterialAsset("M7_Sign_Hover", simpleLit, Wood, config.signWoodHover);
            SignPressed = MaterialAsset("M7_Sign_Pressed", simpleLit, Wood, config.signWoodPressed);
            SignHighlight = MaterialAsset("M7_Sign_Highlight", unlit, null, config.signHighlight);
            // Unlit keeps Settings and Credits contrast constant at night, like the original chalkboard.
            SlateMat = MaterialAsset("M7_Slate", unlit, Slate, Color.white);
            Awning = MaterialAsset("M7_AwningCloth", simpleLit, Stripes, Color.white);
            Props = MaterialAsset("M7_Props", simpleLit, Palette, Color.white);
            DoodleMat = MaterialAsset("M7_ChalkDoodles", unlit, Doodles, config.chalk, transparent: true);
            // Revealed title dressing: a chalk slash through the old title and the twinkling stars around FarmSide.
            Strike = StrikeAtlas();
            StrikeMat = MaterialAsset("M7_ChalkStrike", unlit, Strike, config.chalk, transparent: true);
            TitleStar = TextureAsset("M7_TitleStar", 64, 64, StarPixel, TextureWrapMode.Clamp, false, true);
            StarMat = MaterialAsset("M7_TitleStar", unlit, TitleStar, new Color(1f, 0.90f, 0.96f), transparent: true);

            ChalkFont = config.chalkFont != null ? config.chalkFont : CreateChalkFont();
            ChalkText = TextMaterial("M7_ChalkText", Chalk);
            InkText = TextMaterial("M7_InkText", null);
            WoodKnock = config.buttonPressClip != null ? config.buttonPressClip : AudioAsset("M7_WoodKnock", 0.22f, WoodKnockSample);

            // Signs are interface: keep their ink readable at night, like the unlit slate.
            foreach (var sign in new[] { SignRest, SignHover, SignPressed }) MakeUnlit(sign, unlit);

            MeadowGround = TextureAsset("M7_MeadowGround", 256, 256, MeadowPixel, TextureWrapMode.Repeat, true, false);
            DirtRoad = TextureAsset("M7_DirtRoad", 128, 256, RoadPixel, TextureWrapMode.Repeat, true, false);
            LandPalette = TextureAsset("M7_LandPalette", 64, 64, LandPixel, TextureWrapMode.Clamp, false, false, FilterMode.Point);
            SeedPuff = TextureAsset("M7_SeedPuff", 64, 64, PuffPixel, TextureWrapMode.Clamp, true, true);
            FireflyGlow = TextureAsset("M7_FireflyGlow", 64, 64, GlowPixel, TextureWrapMode.Clamp, true, true);

            Meadow = MeadowMaterial();
            Road = MaterialAsset("M7_DirtRoad", simpleLit, DirtRoad, Color.white);
            Landmarks = MaterialAsset("M7_Landmarks", simpleLit, LandPalette, Color.white);
            WindowGlow = MaterialAsset("M7_WindowGlow", unlit, null, config.windowGlow);
            Grass = GrassMaterial();
            var particles = Require("Universal Render Pipeline/Particles/Unlit");
            Dandelion = ParticleMaterial("M7_DandelionSeeds", particles, SeedPuff, false);
            Firefly = ParticleMaterial("M7_Fireflies", particles, FireflyGlow, true);

            AmbienceDay = config.ambienceDay != null ? config.ambienceDay : AudioLoop("M7_AmbienceDay", 12f, AmbienceDaySamples);
            AmbienceNight = config.ambienceNight != null ? config.ambienceNight : AudioLoop("M7_AmbienceNight", 12f, AmbienceNightSamples);
        }

        static void MakeUnlit(Material material, Shader unlit)
        {
            if (material == null || material.shader == unlit || material.shader.name != "Universal Render Pipeline/Simple Lit") return;
            var texture = material.GetTexture("_BaseMap");
            var colour = material.GetColor("_BaseColor");
            material.shader = unlit;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", colour);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            Debug.Log($"[Menu M7] {material.name} now uses URP Unlit so sign labels stay readable at night.", material);
        }

        Material GrassMaterial()
        {
            string path = $"{Root}/Materials/M7_MeadowGrass.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Require("FarmSide/MenuGrass")) { name = "M7_MeadowGrass", enableInstancing = true };
                AssetDatabase.CreateAsset(material, path);
            }
            // MenuGrassField copies this at runtime and applies the MenuConfig colours and wind.
            material.SetColor("_BaseColor", config.grassBase);
            material.SetColor("_TipColor", config.grassTip);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        // The ground fades to a low-frequency meadow colour with distance (FarmSide/MenuMeadow), so the
        // mipmapped grass texture never averages to grey. Its far-colour settings follow MenuConfig on every build.
        Material MeadowMaterial()
        {
            var shader = Require("FarmSide/MenuMeadow");
            string path = $"{Root}/Materials/M7_Meadow.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = "M7_Meadow", enableInstancing = true };
                material.SetColor("_BaseColor", config.meadowTint);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader.name == "Universal Render Pipeline/Simple Lit")
            {
                var tint = material.GetColor("_BaseColor");
                material.shader = shader;
                material.SetColor("_BaseColor", tint);
                Debug.Log("[Menu M7] M7_Meadow now uses FarmSide/MenuMeadow (distance colour and saturation).", material);
            }
            if (material.GetTexture("_BaseMap") == null) material.SetTexture("_BaseMap", MeadowGround);
            material.SetColor("_FarColor", config.meadowFarColor);
            material.SetVector("_FarRange", new Vector4(config.meadowFarBlend.x, Mathf.Max(config.meadowFarBlend.x + 1f, config.meadowFarBlend.y), 0f, 0f));
            material.SetFloat("_FarSaturation", config.meadowFarSaturation);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        static Material ParticleMaterial(string name, Shader shader, Texture texture, bool additive)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(shader) { name = name, enableInstancing = true };
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Folder(string name)
        {
            if (!AssetDatabase.IsValidFolder(Root))
                AssetDatabase.CreateFolder("Assets/Shicheng/Menu/Generated", "M7");
            if (!AssetDatabase.IsValidFolder($"{Root}/{name}")) AssetDatabase.CreateFolder(Root, name);
        }

        static Shader Require(string name) =>
            Shader.Find(name) ?? throw new InvalidOperationException($"Missing project shader '{name}'.");

        // ---------- Textures ----------

        static Texture2D TextureAsset(string name, int width, int height, Func<float, float, Color> pixel,
            TextureWrapMode wrap, bool mips, bool alpha, FilterMode filter = FilterMode.Bilinear)
        {
            string path = $"{Root}/Textures/{name}.png";
            if (!File.Exists(path))
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                var pixels = new Color[width * height];
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        pixels[y * width + x] = pixel((x + 0.5f) / width, (y + 0.5f) / height);
                texture.SetPixels(pixels);
                WritePng(texture, path);
            }
            return ImportTexture(path, wrap, mips, alpha, filter);
        }

        static void WritePng(Texture2D texture, string path)
        {
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        static Texture2D ImportTexture(string path, TextureWrapMode wrap, bool mips, bool alpha, FilterMode filter)
        {
            // Palette cells must stay exact, so point-filtered textures are uncompressed.
            var compression = filter == FilterMode.Point ? TextureImporterCompression.Uncompressed
                : TextureImporterCompression.Compressed;
            if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
                (importer.wrapMode != wrap || importer.mipmapEnabled != mips || importer.alphaIsTransparency != alpha ||
                 importer.filterMode != filter || importer.textureCompression != compression))
            {
                importer.wrapMode = wrap;
                importer.mipmapEnabled = mips;
                importer.alphaIsTransparency = alpha;
                importer.filterMode = filter;
                importer.textureCompression = compression;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / (float)uint.MaxValue;
            }
        }

        // Periodic value noise: tiles every `period` cells so the textures repeat seamlessly.
        static float Noise(float x, float y, int periodX, int periodY, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int Wrap(int v, int p) => ((v % p) + p) % p;
            float a = Hash(Wrap(x0, periodX), Wrap(y0, periodY), seed);
            float b = Hash(Wrap(x0 + 1, periodX), Wrap(y0, periodY), seed);
            float c = Hash(Wrap(x0, periodX), Wrap(y0 + 1, periodY), seed);
            float d = Hash(Wrap(x0 + 1, periodX), Wrap(y0 + 1, periodY), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int periodX, int periodY, int octaves, int seed)
        {
            float sum = 0f, amplitude = 0.5f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                int px = periodX << i, py = periodY << i;
                sum += Noise(u * px, v * py, px, py, seed + i * 31) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
            }
            return sum / total;
        }

        // Pale, mostly neutral grain; materials tint it.
        static Color WoodPixel(float u, float v)
        {
            float warp = Fbm(u, v, 3, 2, 3, 11) * 2.2f;
            float rings = Mathf.Sin((v * 9f + warp) * Mathf.PI * 2f) * 0.5f + 0.5f;
            float fibre = Fbm(u, v, 24, 2, 2, 7);
            float knot = Mathf.Pow(Fbm(u, v, 2, 2, 2, 5), 4f) * 0.8f;
            float shade = 0.78f + 0.16f * Mathf.Pow(rings, 2.2f) + 0.10f * fibre - knot;
            return new Color(shade, shade * 0.97f, shade * 0.93f, 1f);
        }

        static Color SlatePixel(float u, float v)
        {
            var baseColor = new Color(0.10f, 0.22f, 0.17f);
            float smear = Fbm(u * 1.4f, v * 0.7f, 3, 2, 4, 21);
            float wipe = Mathf.SmoothStep(0.52f, 0.78f, smear) * 0.07f;
            float speck = Hash(Mathf.FloorToInt(u * 512f), Mathf.FloorToInt(v * 384f), 3) > 0.985f ? 0.05f : 0f;
            float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            float vignette = Mathf.SmoothStep(0f, 0.08f, edge) * 0.04f - 0.04f;
            return baseColor + new Color(1f, 0.97f, 0.88f) * (wipe + speck) + new Color(vignette, vignette, vignette);
        }

        static Color ChalkPixel(float u, float v)
        {
            float grain = Hash(Mathf.FloorToInt(u * 128f), Mathf.FloorToInt(v * 128f), 9);
            float streak = Fbm(u, v, 16, 2, 2, 13);
            float value = Mathf.Clamp01(0.62f + 0.38f * Mathf.SmoothStep(0.15f, 0.85f, grain * 0.6f + streak * 0.6f));
            return new Color(value, value, value, 1f);
        }

        static Color StripePixel(float u, float v)
        {
            var cream = new Color(0.96f, 0.92f, 0.80f);
            var sage = new Color(0.58f, 0.69f, 0.53f);
            float weave = 0.96f + 0.04f * Hash(Mathf.FloorToInt(u * 64f), Mathf.FloorToInt(v * 8f), 17);
            return (u < 0.5f ? cream : sage) * weave;
        }

        static Color PalettePixel(float u, float v)
        {
            int i = Mathf.FloorToInt(v * 8f) * 8 + Mathf.FloorToInt(u * 8f);
            return i < PaintColors.Length ? (Color)PaintColors[i] : Color.magenta;
        }

        static Color MeadowPixel(float u, float v)
        {
            var dark = new Color(0.25f, 0.40f, 0.16f);
            var light = new Color(0.46f, 0.60f, 0.26f);
            float patches = Fbm(u, v, 2, 2, 3, 41);
            float tufts = Fbm(u, v, 16, 16, 2, 43);
            var colour = Color.Lerp(dark, light, Mathf.SmoothStep(0.2f, 0.8f, patches * 0.7f + tufts * 0.5f));
            float speck = Hash(Mathf.FloorToInt(u * 256f), Mathf.FloorToInt(v * 256f), 45);
            if (speck > 0.994f) colour = Color.Lerp(colour, new Color(0.96f, 0.90f, 0.55f), 0.7f);
            else if (speck < 0.004f) colour = Color.Lerp(colour, Color.white, 0.6f);
            return colour;
        }

        // Across the road (u): grassy verges, packed dirt and two worn tracks. Tiles along v.
        static Color RoadPixel(float u, float v)
        {
            var dirt = new Color(0.56f, 0.45f, 0.32f);
            var track = new Color(0.47f, 0.37f, 0.26f);
            var verge = new Color(0.33f, 0.45f, 0.20f);
            float wobble = (Fbm(0.5f, v, 1, 4, 2, 51) - 0.5f) * 0.12f;
            float edge = Mathf.Abs(u - 0.5f) * 2f + wobble;
            float tracks = Mathf.Exp(-Mathf.Pow((Mathf.Abs(u - 0.5f) - 0.2f) / 0.06f, 2f));
            float grain = Fbm(u, v, 8, 16, 3, 53);
            var colour = Color.Lerp(dirt, track, tracks * 0.8f) * (0.88f + grain * 0.24f);
            float pebble = Hash(Mathf.FloorToInt(u * 128f), Mathf.FloorToInt(v * 256f), 55);
            if (pebble > 0.992f) colour = Color.Lerp(colour, new Color(0.78f, 0.74f, 0.68f), 0.7f);
            return Color.Lerp(colour, verge * (0.9f + grain * 0.2f), Mathf.SmoothStep(0.62f, 0.98f, edge));
        }

        static Color LandPixel(float u, float v)
        {
            int i = Mathf.FloorToInt(v * 8f) * 8 + Mathf.FloorToInt(u * 8f);
            return i < LandColors.Length ? (Color)LandColors[i] : Color.magenta;
        }

        // A dandelion seed: a soft white tuft of fine radial hairs.
        static Color PuffPixel(float u, float v)
        {
            var p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
            float r = p.magnitude;
            float angle = Mathf.Atan2(p.y, p.x);
            float hairs = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 9f)), 12f) * Mathf.SmoothStep(1f, 0.3f, r);
            float core = Mathf.Exp(-r * r * 40f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(hairs * 0.8f + core + Mathf.SmoothStep(0.9f, 0.2f, r) * 0.15f));
        }

        static Color GlowPixel(float u, float v)
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Exp(-r * r * 6f) - 0.002f));
        }

        // ---------- Chalk doodles ----------

        Texture2D DoodleAtlas()
        {
            string path = $"{Root}/Textures/M7_ChalkDoodles.png";
            if (!File.Exists(path)) PaintDoodles(path);
            return ImportTexture(path, TextureWrapMode.Clamp, true, true, FilterMode.Bilinear);
        }

        /// <summary>Repaint the doodle atlas in place (the scene keeps its meshes and material; nothing to rebuild).</summary>
        [MenuItem("FarmSide/Tools/Build/Menu/Redraw Chalk Doodles", false, 1041)]
        static void RedrawDoodles()
        {
            string path = $"{Root}/Textures/M7_ChalkDoodles.png";
            PaintDoodles(path);
            AssetDatabase.ImportAsset(path);
            Debug.Log($"[Menu M7] Doodles redrawn: {path} (rabbit, hedgehog, fox, cat, sheep).");
        }

        static void PaintDoodles(string path)
        {
            var canvas = new ChalkCanvas(1024, 512);
            DrawRabbit(canvas.Cell(0, 0));
            DrawHedgehog(canvas.Cell(1, 0));
            DrawFox(canvas.Cell(2, 0));
            DrawCat(canvas.Cell(3, 0));
            DrawSheep(canvas.Cell(0, 1));
            DrawFlower(canvas.Cell(1, 1));
            DrawCircle(canvas.Cell(2, 1));
            DrawSmudge(canvas.Cell(3, 1));
            WritePng(canvas.ToTexture(), path);
        }

        // One bold chalk slash (plus a short second pass) across a 4:1 strip: the wiped-out title is crossed out.
        Texture2D StrikeAtlas()
        {
            string path = $"{Root}/Textures/M7_ChalkStrike.png";
            if (!File.Exists(path))
            {
                // The pen's cell is 128 px square, so the 512 x 128 strip spans x 0..4, y 0..1.
                var canvas = new ChalkCanvas(512, 128);
                var pen = new Pen(canvas, 0f, 0f, 128f) { Width = 0.085f };
                pen.Line(V(0.12f, 0.27f), V(1.3f, 0.40f), V(2.5f, 0.57f), V(3.88f, 0.74f));
                pen.Width = 0.06f;
                pen.Strength = 0.8f;
                pen.Line(V(0.55f, 0.20f), V(1.9f, 0.37f), V(3.4f, 0.60f));
                WritePng(canvas.ToTexture(), path);
            }
            return ImportTexture(path, TextureWrapMode.Clamp, true, true, FilterMode.Bilinear);
        }

        // Four-point sparkle with a soft core.
        static Color StarPixel(float u, float v)
        {
            float x = Mathf.Abs(u - 0.5f) * 2f, y = Mathf.Abs(v - 0.5f) * 2f;
            float arms = Mathf.Clamp01((1f - (Mathf.Pow(x, 0.55f) + Mathf.Pow(y, 0.55f))) * 3f);
            float core = Mathf.Exp(-(x * x + y * y) * 22f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(arms, core)));
        }

        sealed class ChalkCanvas
        {
            readonly int width, height;
            readonly float[] alpha;
            public ChalkCanvas(int w, int h)
            {
                width = w;
                height = h;
                alpha = new float[w * h];
            }

            public Pen Cell(int column, int row) => new(this, column * 256, row * 256, 256);

            public void Stamp(float cx, float cy, float radius, float strength)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 1)), x1 = Mathf.Min(width - 1, Mathf.CeilToInt(cx + radius + 1));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 1)), y1 = Mathf.Min(height - 1, Mathf.CeilToInt(cy + radius + 1));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        float edge = Mathf.Clamp01(radius - d + 0.5f);
                        if (edge <= 0f) continue;
                        // Chalk skips over the grain of the board.
                        float grain = 0.45f + 0.55f * Hash(x, y, 77);
                        int i = y * width + x;
                        alpha[i] = Mathf.Max(alpha[i], edge * grain * strength);
                    }
            }

            public Texture2D ToTexture()
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                var pixels = new Color[alpha.Length];
                for (int i = 0; i < alpha.Length; i++) pixels[i] = new Color(1f, 1f, 1f, alpha[i]);
                texture.SetPixels(pixels);
                return texture;
            }
        }

        // Pen draws in normalized cell space (0..1, y up) with a slightly wobbly hand.
        sealed class Pen
        {
            readonly ChalkCanvas canvas;
            readonly float ox, oy, size;
            public float Width = 0.020f;
            public float Strength = 1f;
            int seed;

            public Pen(ChalkCanvas target, float x, float y, float cellSize)
            {
                canvas = target;
                ox = x;
                oy = y;
                size = cellSize;
            }

            public void Line(params Vector2[] points)
            {
                seed++;
                for (int i = 0; i + 1 < points.Length; i++)
                {
                    var a = points[i];
                    var b = points[i + 1];
                    float length = Vector2.Distance(a, b) * size;
                    int steps = Mathf.Max(2, Mathf.CeilToInt(length / Mathf.Max(0.6f, Width * size * 0.35f)));
                    for (int s = 0; s <= steps; s++)
                    {
                        float t = s / (float)steps;
                        var p = Vector2.Lerp(a, b, t);
                        float wobble = Mathf.Sin((i + t) * 5.3f + seed) * 0.12f;
                        canvas.Stamp(ox + p.x * size, oy + p.y * size, Width * size * (0.5f + wobble * 0.5f + 0.06f), Strength);
                    }
                }
            }

            public void Ellipse(Vector2 centre, Vector2 radii, float fromDegrees = 0f, float toDegrees = 360f, float rotation = 0f)
            {
                int count = Mathf.Max(8, Mathf.CeilToInt(Mathf.Abs(toDegrees - fromDegrees) / 7.5f));
                var points = new Vector2[count + 1];
                var turn = Quaternion.Euler(0f, 0f, rotation);
                for (int i = 0; i <= count; i++)
                {
                    float a = Mathf.Lerp(fromDegrees, toDegrees, i / (float)count) * Mathf.Deg2Rad;
                    float jitter = 1f + 0.025f * Mathf.Sin(a * 3f + seed * 1.7f);
                    var local = new Vector2(Mathf.Cos(a) * radii.x, Mathf.Sin(a) * radii.y) * jitter;
                    points[i] = centre + (Vector2)(turn * local);
                }
                Line(points);
            }

            public void Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
            {
                var points = new Vector2[17];
                for (int i = 0; i <= 16; i++)
                {
                    float t = i / 16f, u = 1f - t;
                    points[i] = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
                }
                Line(points);
            }

            public void Dot(Vector2 centre, float radius)
            {
                for (float r = radius; r > 0f; r -= Width * 0.5f) Ellipse(centre, new Vector2(r, r));
                canvas.Stamp(ox + centre.x * size, oy + centre.y * size, Width * size * 0.6f, Strength);
            }
        }

        static Vector2 V(float x, float y) => new(x, y);

        static void DrawRabbit(Pen p)
        {
            p.Ellipse(V(0.50f, 0.33f), V(0.20f, 0.15f));
            p.Ellipse(V(0.50f, 0.58f), V(0.12f, 0.11f));
            p.Ellipse(V(0.44f, 0.80f), V(0.04f, 0.13f), rotation: 10f);
            p.Ellipse(V(0.57f, 0.80f), V(0.04f, 0.13f), rotation: -12f);
            p.Dot(V(0.46f, 0.60f), 0.012f);
            p.Dot(V(0.55f, 0.60f), 0.012f);
            p.Ellipse(V(0.505f, 0.545f), V(0.014f, 0.009f));
            p.Ellipse(V(0.71f, 0.31f), V(0.05f, 0.05f));
            p.Ellipse(V(0.40f, 0.18f), V(0.06f, 0.028f));
            p.Ellipse(V(0.60f, 0.18f), V(0.06f, 0.028f));
        }

        static void DrawHedgehog(Pen p)
        {
            var c = V(0.42f, 0.38f);
            Vector2 Around(float a, float r) => c + V(Mathf.Cos(a) * 0.25f * r, Mathf.Sin(a) * 0.23f * r);
            p.Ellipse(c, V(0.25f, 0.23f), 25f, 180f);
            for (int i = 0; i < 11; i++)
            {
                float a = (28f + i * 14.8f) * Mathf.Deg2Rad;
                p.Line(Around(a, 1f), Around(a + 0.12f, 1.28f));
            }
            for (int i = 0; i < 6; i++)
            {
                float a = (45f + i * 24f) * Mathf.Deg2Rad;
                p.Line(Around(a, 0.5f), Around(a + 0.12f, 0.74f));
            }
            p.Line(V(0.17f, 0.38f), V(0.20f, 0.30f), V(0.64f, 0.28f), V(0.74f, 0.31f), V(0.86f, 0.38f), V(0.72f, 0.45f), V(0.647f, 0.477f));
            p.Dot(V(0.86f, 0.385f), 0.018f);
            p.Dot(V(0.72f, 0.395f), 0.012f);
            p.Ellipse(V(0.645f, 0.44f), V(0.03f, 0.035f));
            p.Ellipse(V(0.32f, 0.26f), V(0.05f, 0.025f));
            p.Ellipse(V(0.56f, 0.25f), V(0.05f, 0.025f));
        }

        static void DrawFox(Pen p)
        {
            p.Ellipse(V(0.47f, 0.36f), V(0.17f, 0.10f));
            p.Ellipse(V(0.67f, 0.56f), V(0.09f, 0.085f));
            p.Line(V(0.61f, 0.62f), V(0.60f, 0.76f), V(0.66f, 0.645f));
            p.Line(V(0.69f, 0.645f), V(0.75f, 0.76f), V(0.75f, 0.61f));
            p.Line(V(0.74f, 0.55f), V(0.82f, 0.52f), V(0.74f, 0.50f));
            p.Dot(V(0.82f, 0.52f), 0.010f);
            p.Dot(V(0.69f, 0.58f), 0.011f);
            p.Curve(V(0.31f, 0.40f), V(0.12f, 0.42f), V(0.06f, 0.62f), V(0.16f, 0.74f));
            p.Curve(V(0.16f, 0.74f), V(0.22f, 0.62f), V(0.26f, 0.52f), V(0.33f, 0.33f));
            p.Line(V(0.12f, 0.67f), V(0.19f, 0.70f));
            foreach (float x in new[] { 0.36f, 0.43f, 0.53f, 0.59f })
                p.Line(V(x, 0.28f), V(x, 0.15f));
        }

        static void DrawCat(Pen p)
        {
            p.Ellipse(V(0.45f, 0.31f), V(0.15f, 0.14f));
            p.Ellipse(V(0.48f, 0.59f), V(0.12f, 0.11f));
            p.Line(V(0.39f, 0.66f), V(0.38f, 0.80f), V(0.46f, 0.70f));
            p.Line(V(0.51f, 0.70f), V(0.59f, 0.80f), V(0.58f, 0.66f));
            p.Dot(V(0.44f, 0.61f), 0.011f);
            p.Dot(V(0.53f, 0.61f), 0.011f);
            p.Line(V(0.475f, 0.565f), V(0.485f, 0.55f), V(0.495f, 0.565f));
            p.Line(V(0.43f, 0.565f), V(0.30f, 0.59f));
            p.Line(V(0.43f, 0.55f), V(0.31f, 0.52f));
            p.Line(V(0.54f, 0.565f), V(0.67f, 0.59f));
            p.Line(V(0.54f, 0.55f), V(0.66f, 0.52f));
            p.Curve(V(0.59f, 0.22f), V(0.80f, 0.18f), V(0.84f, 0.40f), V(0.73f, 0.43f));
            p.Ellipse(V(0.40f, 0.18f), V(0.05f, 0.025f));
            p.Ellipse(V(0.51f, 0.18f), V(0.05f, 0.025f));
        }

        static void DrawSheep(Pen p)
        {
            var centre = V(0.45f, 0.43f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                p.Ellipse(centre + V(Mathf.Cos(a) * 0.19f, Mathf.Sin(a) * 0.12f), V(0.055f, 0.050f));
            }
            p.Ellipse(V(0.71f, 0.48f), V(0.065f, 0.08f), rotation: -10f);
            p.Ellipse(V(0.645f, 0.54f), V(0.035f, 0.015f), rotation: 25f);
            p.Ellipse(V(0.785f, 0.545f), V(0.035f, 0.015f), rotation: -25f);
            p.Dot(V(0.70f, 0.50f), 0.010f);
            p.Dot(V(0.745f, 0.50f), 0.010f);
            foreach (float x in new[] { 0.33f, 0.40f, 0.51f, 0.58f })
                p.Line(V(x, 0.30f), V(x, 0.15f));
        }

        static void DrawFlower(Pen p)
        {
            p.Curve(V(0.50f, 0.10f), V(0.47f, 0.32f), V(0.54f, 0.46f), V(0.50f, 0.60f));
            p.Ellipse(V(0.42f, 0.32f), V(0.065f, 0.025f), rotation: 30f);
            p.Ellipse(V(0.58f, 0.40f), V(0.06f, 0.022f), rotation: -25f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                p.Ellipse(V(0.50f + Mathf.Cos(a) * 0.09f, 0.71f + Mathf.Sin(a) * 0.09f), V(0.055f, 0.055f));
            }
            p.Dot(V(0.50f, 0.71f), 0.035f);
        }

        static void DrawCircle(Pen p)
        {
            p.Width = 0.024f;
            p.Ellipse(V(0.50f, 0.50f), V(0.44f, 0.40f), 25f, 410f, -6f);
        }

        // Wiped-out chalk: broad, faint horizontal strokes used behind an erased title.
        static void DrawSmudge(Pen p)
        {
            p.Width = 0.07f;
            p.Strength = 0.35f;
            for (int i = 0; i < 7; i++)
            {
                float y = 0.30f + i * 0.065f;
                p.Line(V(0.06f, y), V(0.35f, y + 0.02f), V(0.65f, y - 0.015f), V(0.94f, y + 0.01f));
            }
        }

        // ---------- Materials ----------

        static Material MaterialAsset(string name, Shader shader, Texture texture, Color color, bool transparent = false)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name, enableInstancing = true };
                material.SetColor("_BaseColor", color);
                if (transparent) MakeTransparent(material);
                AssetDatabase.CreateAsset(material, path);
            }
            if (texture != null && material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap") == null)
            {
                material.SetTexture("_BaseMap", texture);
                material.SetTexture("_MainTex", texture);
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        static void MakeTransparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        // ---------- Font ----------

        TMP_FontAsset CreateChalkFont()
        {
            string path = $"{Root}/Fonts/M7_Chalk SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;

            var source = AssetDatabase.LoadAssetAtPath<Font>(HandFontSource);
            if (source == null)
            {
                Debug.LogWarning($"[Menu M7] {HandFontSource} is missing. Chalk text uses the menu font.", config);
                return config.font;
            }

            // A static copy, so editing menu text never writes glyphs into the shared dynamic PatrickHand asset.
            var font = TMP_FontAsset.CreateFontAsset(source, 72, 7, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, false);
            font.name = "M7_Chalk SDF";
            if (!font.TryAddCharacters(Charset, out string missing) && !string.IsNullOrEmpty(missing))
                Debug.LogWarning($"[Menu M7] PatrickHand has no glyphs for: {missing}");
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, path);
            font.atlasTexture.name = "M7_Chalk SDF Atlas";
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            font.material.name = "M7_Chalk SDF Material";
            AssetDatabase.AddObjectToAsset(font.material, font);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Menu M7] Created static chalk font {path} from {HandFontSource}.", font);
            return font;
        }

        Material TextMaterial(string name, Texture face)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var atlas = ChalkFont != null ? ChalkFont.material : null;
            if (atlas == null) return null;
            if (material == null)
            {
                material = new Material(Require("TextMeshPro/Distance Field")) { name = name };
                material.CopyPropertiesFromMaterial(atlas);
                if (face != null)
                {
                    material.SetTexture("_FaceTex", face);
                    material.SetTextureScale("_FaceTex", new Vector2(1.5f, 1.5f));
                    material.SetFloat("_FaceDilate", 0.08f);
                }
                AssetDatabase.CreateAsset(material, path);
            }
            // Always follow the font's atlas so a rebuilt font keeps rendering.
            if (material.GetTexture("_MainTex") != atlas.GetTexture("_MainTex"))
            {
                material.SetTexture("_MainTex", atlas.GetTexture("_MainTex"));
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        // ---------- Audio ----------

        static AudioClip AudioAsset(string name, float seconds, Func<float, float> sample)
        {
            string path = $"{Root}/Audio/{name}.wav";
            if (!File.Exists(path))
            {
                const int rate = 44100;
                int count = Mathf.CeilToInt(seconds * rate);
                var data = new float[count];
                for (int i = 0; i < count; i++) data[i] = sample(i / (float)rate);
                WriteWav(path, data, rate);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        // Placeholder knock: two damped wooden modes plus a short click.
        static float WoodKnockSample(float t)
        {
            float body = Mathf.Sin(2f * Mathf.PI * 210f * t) * Mathf.Exp(-t * 38f) * 0.55f
                + Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 60f) * 0.30f
                + Mathf.Sin(2f * Mathf.PI * 1180f * t) * Mathf.Exp(-t * 110f) * 0.15f;
            float click = (Hash(Mathf.FloorToInt(t * 44100f), 0, 3) * 2f - 1f) * Mathf.Exp(-t * 400f) * 0.35f;
            return Mathf.Clamp(body + click, -1f, 1f) * 0.8f;
        }

        // Seamless placeholder ambience loops (22.05 kHz mono). The tail is cross-faded into the head.
        static AudioClip AudioLoop(string name, float seconds, Func<int, int, float[]> generate)
        {
            string path = $"{Root}/Audio/{name}.wav";
            if (!File.Exists(path))
            {
                const int rate = 22050;
                int length = Mathf.CeilToInt(seconds * rate), fade = rate / 2;
                var raw = generate(length + fade, rate);
                var loop = new float[length];
                for (int i = 0; i < length; i++)
                {
                    loop[i] = raw[i];
                    if (i < fade) loop[i] = Mathf.Lerp(raw[length + i], raw[i], i / (float)fade);
                }
                WriteWav(path, loop, rate);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static float[] Wind(int count, int rate, int seed)
        {
            var random = new System.Random(seed);
            var data = new float[count];
            float brown = 0f, smooth = 0f, peak = 0.0001f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                brown = (brown + (float)(random.NextDouble() * 2.0 - 1.0) * 0.02f) / 1.02f;
                smooth += (brown - smooth) * 0.08f;
                // Gusts repeat on divisors of the 12 s loop, so the loop point is not audible.
                float gust = 0.55f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / 12f) + 0.2f * Mathf.Sin(2f * Mathf.PI * t / 4f + 1f);
                data[i] = smooth * gust;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            for (int i = 0; i < count; i++) data[i] /= peak;
            return data;
        }

        static float[] AmbienceDaySamples(int count, int rate)
        {
            var data = Wind(count, rate, 61);
            for (int i = 0; i < count; i++) data[i] *= 0.45f;
            var random = new System.Random(67);
            // Short bursts of two or three chirps every few seconds.
            for (float burst = 0.6f; burst < count / (float)rate; burst += 1.8f + (float)random.NextDouble() * 2.4f)
            {
                int chirps = 2 + random.Next(2);
                float pitch = 2600f + (float)random.NextDouble() * 1800f;
                float gain = 0.10f + (float)random.NextDouble() * 0.10f;
                for (int c = 0; c < chirps; c++)
                {
                    float start = burst + c * 0.16f, length = 0.08f + (float)random.NextDouble() * 0.07f;
                    float phase = 0f;
                    for (int i = Mathf.FloorToInt(start * rate); i < Mathf.Min(count, (start + length) * rate); i++)
                    {
                        float u = (i / (float)rate - start) / length;
                        float frequency = pitch * (1f + 0.35f * u) + 120f * Mathf.Sin(u * 40f);
                        phase += 2f * Mathf.PI * frequency / rate;
                        data[i] += Mathf.Sin(phase) * Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2f) * gain;
                    }
                }
            }
            return data;
        }

        static float[] AmbienceNightSamples(int count, int rate)
        {
            var data = Wind(count, rate, 71);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                data[i] *= 0.35f;
                data[i] += Cricket(t, 4600f, 0.45f, 0f) * 0.07f + Cricket(t, 4150f, 0.62f, 0.21f) * 0.05f
                    + Cricket(t, 5000f, 0.53f, 0.37f) * 0.03f;
            }
            return data;

            // Three quick pulses per call.
            static float Cricket(float t, float pitch, float period, float offset)
            {
                float local = Mathf.Repeat(t + offset, period);
                float pulse = Mathf.Repeat(local, 0.04f);
                bool on = local < 0.12f && pulse < 0.025f;
                return on ? Mathf.Sin(2f * Mathf.PI * pitch * t) * Mathf.Sin(Mathf.PI * pulse / 0.025f) : 0f;
            }
        }

        internal static void WriteWav(string path, IReadOnlyList<float> samples, int rate)
        {
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var writer = new BinaryWriter(stream);
            int bytes = samples.Count * 2;
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + bytes);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(bytes);
            foreach (float sample in samples) writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
        }
    }
}
