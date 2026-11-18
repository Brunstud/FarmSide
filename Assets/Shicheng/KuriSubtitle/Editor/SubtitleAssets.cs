using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace KuriSubtitle.EditorTools
{
    /// <summary>
    /// 字幕模块的默认资产：Style_En、Style_Zh、SubtitleFontSet，以及一个让着色器变体进包的材质。
    /// 只创建缺少的，已有的（调过参数的）不动，可以重复执行。
    /// </summary>
    public static class SubtitleAssets
    {
        public const string Root = "Assets/Shicheng/KuriSubtitle";
        public const string StylesDir = Root + "/Styles";
        public const string StyleEnPath = StylesDir + "/Style_En.asset";
        public const string StyleZhPath = StylesDir + "/Style_Zh.asset";
        public const string FontSetPath = StylesDir + "/SubtitleFontSet.asset";
        public const string ResourcesDir = Root + "/Resources";
        public const string ShaderKeeperPath = ResourcesDir + "/KuriSubtitleShaderKeeper.mat";

        [MenuItem("DeskSide/Fonts/Create Default Subtitle Assets", priority = 64)]
        private static void EnsureDefaultsMenu()
        {
            var created = new List<string>();
            bool complete = EnsureDefaults(created);
            Debug.Log("[DeskSide] 字幕默认资产：" + (created.Count > 0 ? "新建了 " + string.Join("、", created) : "都已经在了")
                + (complete ? "" : "；TMP 着色器还没导入（DeskSide/Fonts/Import TMP Essential Resources），导入后再执行一次"));
        }

        /// <summary>创建缺少的默认资产。</summary>
        /// <param name="created">输出：这次新建了哪些。</param>
        /// <returns>false = TMP 的着色器还没导入，着色器材质这次没建成。</returns>
        public static bool EnsureDefaults(List<string> created)
        {
            EnsureFolder(Root, "Styles");
            if (AssetDatabase.LoadAssetAtPath<SubtitleStyle>(StyleEnPath) == null)
            {
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SubtitleStyle>(), StyleEnPath); // 代码默认值 = 英文样式
                created.Add("Style_En");
            }

            if (AssetDatabase.LoadAssetAtPath<SubtitleStyle>(StyleZhPath) == null)
            {
                var zh = ScriptableObject.CreateInstance<SubtitleStyle>();
                zh.ApplyZhPreset();
                AssetDatabase.CreateAsset(zh, StyleZhPath);
                created.Add("Style_Zh");
            }

            if (AssetDatabase.LoadAssetAtPath<SubtitleFontSet>(FontSetPath) == null)
            {
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SubtitleFontSet>(), FontSetPath);
                created.Add("SubtitleFontSet");
            }

            // 字幕在运行时把材质切到完整版 SDF 着色器并按需打开外发光。打包时没有被任何资产用到的着色器 / 变体会被剔掉，
            // 所以在 Resources 里放一个用着它（并开着 GLOW_ON）的材质占位。
            bool complete = true;
            if (AssetDatabase.LoadAssetAtPath<Material>(ShaderKeeperPath) == null)
            {
                Shader shader = Shader.Find("TextMeshPro/Distance Field");
                if (shader == null)
                {
                    complete = false;
                }
                else
                {
                    EnsureFolder(Root, "Resources");
                    var material = new Material(shader);
                    material.EnableKeyword("GLOW_ON");
                    AssetDatabase.CreateAsset(material, ShaderKeeperPath);
                    created.Add("KuriSubtitleShaderKeeper");
                }
            }

            if (created.Count > 0) AssetDatabase.SaveAssets();
            return complete;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
