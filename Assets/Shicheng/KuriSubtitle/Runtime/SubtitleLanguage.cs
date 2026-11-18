namespace KuriSubtitle
{
    /// <summary>一段字幕用哪一套样式和字体。</summary>
    public enum SubtitleLanguage
    {
        En,
        Zh,
    }

    /// <summary>
    /// 语言判定（纯逻辑，不依赖引擎）：按一段文本里 CJK 字符占「字母 + 数字」的比例决定，
    /// ≥ <see cref="CjkThreshold"/> 视为中文。标点和空白不参与统计。
    /// </summary>
    public static class LanguageDetector
    {
        public const float CjkThreshold = 0.3f;

        public static bool IsCjk(char c)
        {
            return (c >= 0x4E00 && c <= 0x9FFF)   // 常用汉字
                || (c >= 0x3400 && c <= 0x4DBF)   // 扩展 A
                || (c >= 0xF900 && c <= 0xFAFF)   // 兼容汉字
                || (c >= 0x3040 && c <= 0x30FF)   // 假名
                || (c >= 0xAC00 && c <= 0xD7AF)   // 谚文
                || (c >= 0xD840 && c <= 0xD87F);  // 扩展 B 及以后（代理对的高位）
        }

        /// <summary>CJK 字符占比（0–1）；没有可统计的字符时是 0。</summary>
        public static float CjkRatio(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0f;

            int total = 0;
            int cjk = 0;
            foreach (char c in text)
            {
                if (IsCjk(c))
                {
                    total++;
                    cjk++;
                }
                else if (char.IsLetterOrDigit(c))
                {
                    total++;
                }
            }

            return total == 0 ? 0f : (float)cjk / total;
        }

        public static SubtitleLanguage Detect(string text)
        {
            return CjkRatio(text) >= CjkThreshold ? SubtitleLanguage.Zh : SubtitleLanguage.En;
        }
    }
}
