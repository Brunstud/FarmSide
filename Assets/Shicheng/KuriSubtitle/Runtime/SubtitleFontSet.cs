using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace KuriSubtitle
{
    /// <summary>
    /// 字幕用的两个字体槽。留空时运行时用系统字体生成占位字体（不进工程、不进 Git）：
    /// 英文按 Arial Rounded MT Bold → Segoe UI → Arial 的顺序找，中文用 Microsoft YaHei。
    /// <para>换字体：选中 .ttf / .otf 执行 DeskSide/Fonts/Create TMP Font Asset From Selected TTF，
    /// 再选中生成的字体资产执行 DeskSide/Fonts/Assign Selected Font Asset To Latin（或 CJK）。</para>
    /// </summary>
    [CreateAssetMenu(menuName = "KuriSubtitle/Font Set", fileName = "SubtitleFontSet")]
    public sealed class SubtitleFontSet : ScriptableObject
    {
        [Tooltip("英文（拉丁字母）字体。留空 = 运行时用系统字体占位。")]
        public TMP_FontAsset latinFont;

        [Tooltip("中文（CJK）字体。留空 = 运行时用 Microsoft YaHei 占位。")]
        public TMP_FontAsset cjkFont;

        /// <summary>槽里填的字体名；空着（用系统字体占位）时是 null。给不引用 TMP 的宿主工具显示用。</summary>
        public string LatinFontName => latinFont != null ? latinFont.name : null;

        public string CjkFontName => cjkFont != null ? cjkFont.name : null;

        /// <summary>要给用户看的错误（占位字体找不到）。本模块不依赖宿主工程，由宿主转给自己的错误提示。</summary>
        public static event Action<string> Error;

        private static readonly string[] LatinFamilies = { "Arial Rounded MT Bold", "Segoe UI", "Arial" };
        private static readonly string[] CjkFamilies = { "Microsoft YaHei" };
        private static readonly string[] Styles = { "Bold", "Regular" };

        private static TMP_FontAsset _latinPlaceholder;
        private static TMP_FontAsset _cjkPlaceholder;
        private static bool _errorReported;

        /// <summary>取某种语言该用的字体：槽里有就用槽里的，没有就用占位；都没有时用 TMP 默认字体。set 可以是 null。</summary>
        public static TMP_FontAsset Resolve(SubtitleFontSet set, SubtitleLanguage language)
        {
            TMP_FontAsset cjk = set != null && set.cjkFont != null ? set.cjkFont : Placeholder(ref _cjkPlaceholder, CjkFamilies);
            if (language == SubtitleLanguage.Zh) return cjk != null ? cjk : TMP_Settings.defaultFontAsset;

            TMP_FontAsset latin = set != null && set.latinFont != null ? set.latinFont : Placeholder(ref _latinPlaceholder, LatinFamilies);
            if (latin == null) return cjk != null ? cjk : TMP_Settings.defaultFontAsset;

            // 英文句子里夹的少量中文：让英文字体回退到中文字体，否则会显示成方块。
            // 只改内存里的回退表（对槽里的资产也是：这正是手动配置时该填的东西）。
            if (cjk != null && cjk != latin)
            {
                latin.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (!latin.fallbackFontAssetTable.Contains(cjk)) latin.fallbackFontAssetTable.Add(cjk);
            }

            return latin;
        }

        private static TMP_FontAsset Placeholder(ref TMP_FontAsset cache, string[] families)
        {
            if (cache != null) return cache;

            var installed = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
            foreach (string family in families)
            {
                if (!installed.Contains(family)) continue;

                foreach (string style in Styles)
                {
                    // 按「字体族 + 字重」直接从系统字体文件生成动态字体资产（Font.CreateDynamicFontFromOSFont 得到的
                    // Font 不带字体数据，TMP 读不了它）。
                    cache = TMP_FontAsset.CreateFontAsset(family, style);
                    if (cache == null) continue;

                    cache.name = family + " (placeholder)";
                    return cache;
                }
            }

            if (!_errorReported)
            {
                _errorReported = true;
                Error?.Invoke("字幕占位字体找不到（" + string.Join(" / ", families) + "），先用 TMP 默认字体");
            }

            return null;
        }
    }
}
