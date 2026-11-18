using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace KuriSubtitle.EditorTools
{
    /// <summary>
    /// 字体相关的菜单（DeskSide/Fonts/…）：导入 TMP 基础资源、从 TTF 生成 TMP 字体资产、把字体资产写进 SubtitleFontSet。
    /// 都可以重复执行。
    /// </summary>
    public static class SubtitleFontTools
    {
        private const string Menu = "DeskSide/Fonts/";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string EssentialsPackage = "Package Resources/TMP Essential Resources.unitypackage";
        private const string ImportTriedKey = "KuriSubtitle.TmpEssentialsImportTried";

        public static bool TmpEssentialsImported => File.Exists(TmpSettingsPath);

        /// <summary>编辑器加载后自动导入一次 TMP Essential Resources（每次打开编辑器最多试一次，避免失败时反复导入）。</summary>
        [InitializeOnLoadMethod]
        private static void AutoImportEssentials()
        {
            if (TmpEssentialsImported || SessionState.GetBool(ImportTriedKey, false)) return;
            SessionState.SetBool(ImportTriedKey, true);
            EditorApplication.delayCall += () => EnsureTmpEssentials();
        }

        [MenuItem(Menu + "Import TMP Essential Resources", priority = 60)]
        private static void ImportEssentialsMenu()
        {
            if (EnsureTmpEssentials()) Debug.Log("[DeskSide] TMP Essential Resources 已经导入过了。");
        }

        /// <summary>没导入过就导入 TMP Essential Resources（TMP Settings、默认字体、着色器）。</summary>
        /// <returns>true = 已经在工程里了；false = 刚开始导入（或找不到资源包）。</returns>
        public static bool EnsureTmpEssentials()
        {
            if (TmpEssentialsImported) return true;

            UnityEditor.PackageManager.PackageInfo package =
                UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
            string path = package != null ? Path.Combine(package.resolvedPath, EssentialsPackage) : null;
            if (path == null || !File.Exists(path))
            {
                Debug.LogError("[DeskSide] 找不到 TMP Essential Resources 资源包，请手动执行 Window > TextMeshPro > Import TMP Essential Resources。");
                return false;
            }

            AssetDatabase.ImportPackage(path, false);
            Debug.Log("[DeskSide] 正在导入 TMP Essential Resources（Assets/TextMesh Pro）。");
            return false;
        }

        [MenuItem(Menu + "Create TMP Font Asset From Selected TTF", priority = 61)]
        private static void CreateFontAssets()
        {
            int created = 0;
            foreach (Object selected in Selection.objects)
            {
                string fontPath = AssetDatabase.GetAssetPath(selected);
                string extension = Path.GetExtension(fontPath).ToLowerInvariant();
                if (!(selected is Font font) || (extension != ".ttf" && extension != ".otf")) continue;

                string assetPath = Path.ChangeExtension(fontPath, null) + " SDF.asset";
                var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
                if (existing != null)
                {
                    Debug.Log($"[DeskSide] 已经有 {assetPath}，没有重新生成（想重做就先删掉它）。", existing);
                    Selection.activeObject = existing;
                    created++;
                    continue;
                }

                // Dynamic 图集、2048、SDF、采样 90、padding 9：字用到才画进图集，中文字体也不用预先烘焙。
                TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
                if (asset == null)
                {
                    Debug.LogError($"[DeskSide] 读不了 {fontPath}：确认字体的 Import Settings 里勾了 Include Font Data。", selected);
                    continue;
                }

                AssetDatabase.CreateAsset(asset, assetPath);
                asset.material.name = asset.name + " Material";
                asset.atlasTexture.name = asset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
                AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();

                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
                Debug.Log($"[DeskSide] 已生成 {assetPath}。下一步：保持它选中，执行 DeskSide/Fonts/Assign Selected Font Asset To Latin（英文字体）"
                    + "或 To CJK（中文字体）；也可以手动拖进 SubtitleFontSet 资产的 latinFont / cjkFont 槽。", asset);
                created++;
            }

            if (created == 0) Debug.LogWarning("[DeskSide] 请先在 Project 窗口选中一个 .ttf / .otf 字体文件。");
        }

        [MenuItem(Menu + "Assign Selected Font Asset To Latin", priority = 62)]
        private static void AssignLatin() => Assign(latin: true);

        [MenuItem(Menu + "Assign Selected Font Asset To CJK", priority = 63)]
        private static void AssignCjk() => Assign(latin: false);

        private static void Assign(bool latin)
        {
            var font = Selection.activeObject as TMP_FontAsset;
            if (font == null)
            {
                Debug.LogWarning("[DeskSide] 请先选中一个 TMP 字体资产（TMP_FontAsset）。");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:" + nameof(SubtitleFontSet));
            if (guids.Length == 0)
            {
                Debug.LogError("[DeskSide] 工程里没有 SubtitleFontSet 资产：先执行 DeskSide/Run All，或用 Create > KuriSubtitle > Font Set 建一个。");
                return;
            }

            string setPath = AssetDatabase.GUIDToAssetPath(guids[0]);
            var set = AssetDatabase.LoadAssetAtPath<SubtitleFontSet>(setPath);
            Undo.RecordObject(set, "Assign subtitle font");
            if (latin) set.latinFont = font;
            else set.cjkFont = font;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DeskSide] {setPath} 的 {(latin ? "latinFont" : "cjkFont")} = {font.name}"
                + (guids.Length > 1 ? $"（工程里有 {guids.Length} 个 FontSet，写的是第一个）" : ""), set);
        }
    }
}
