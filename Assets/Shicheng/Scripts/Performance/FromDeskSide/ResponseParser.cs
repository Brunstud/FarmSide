using System;
using System.Collections.Generic;
using System.Text;
using DeskSide.Avatar;

namespace DeskSide.Dialogue
{
    /// <summary>
    /// <see cref="IResponseParser"/> 的实现：把大模型的流式文本切成一句一句的 <see cref="ResponseSegment"/>，
    /// 并把方括号标签从正文里剥掉。规则见 docs/ARCHITECTURE.md 第 7 节，这里是全部细则：
    ///
    /// <para><b>标签</b></para>
    /// <list type="bullet">
    /// <item>形如 <c>\[[a-z_]+\]</c>，不区分大小写。情绪标签见 ExpressionController.Tags，动作标签见
    /// AnimationCatalog.TryGetActionForTag；其余的（如 [dance]）直接丢弃。</item>
    /// <item>方括号里出现别的字符（数字、空格、汉字…）就不是标签，按普通文字输出，例如 a[0]。</item>
    /// <item>还没闭合的 <c>[xxx</c> 留在缓冲里等下一段；Flush 时还没闭合就当普通文字输出。</item>
    /// <item>每段的 Emotion = 该段第一个文字出现之前最近的情绪标签；一句话中间出现的情绪标签从<b>下一段</b>开始生效。</item>
    /// <item>动作标签归入它出现时所在的那一段；出现在段的第一个文字之前（包括上一句的句末标点之后）就归入随后开始的那一段。</item>
    /// </list>
    ///
    /// <para><b>切段</b></para>
    /// <list type="bullet">
    /// <item>句末标点：<c>。！？!?…</c>；换行；后面跟空白（或引号、括号）的 <c>.</c>；连续两个以上的 <c>.</c>。标点留在前一段末尾。</item>
    /// <item>连着的句末标点（？！、……、。。。、...）算同一个句末；紧跟其后的右引号 / 右括号也留在前一段。</item>
    /// <item>小数（3.14）和网址里的 <c>.</c> 后面不是空白，不切。<c>.</c> 落在缓冲末尾时先等下一个字符，Flush 时再决定。</item>
    /// <item>因为要看「句末标点后面是什么」，一段要等到下一段的第一个字符（或标签、换行、Flush）到来时才输出。</item>
    /// <item>段首尾的空白会去掉；不产生空文本的段 —— 唯一的例外：Flush 时只剩动作标签、没有文字，
    /// 会产出一个 Text 为空的段来承载这些动作。</item>
    /// </list>
    ///
    /// 有状态、非线程安全：每轮回复 <see cref="Reset"/> → 多次 <see cref="Feed"/> → <see cref="Flush"/>。
    /// </summary>
    public sealed class ResponseParser : IResponseParser
    {
        /// <summary>每轮回复的初始情绪。</summary>
        public const string DefaultEmotion = "neutral";

        /// <summary>标签名的最大长度。超过就不再等它闭合，当普通文字处理（防止一个孤零零的 "[" 把后面的字全憋在缓冲里）。</summary>
        private const int MaxTagNameLength = 24;

        private static readonly IReadOnlyList<ResponseSegment> None = Array.Empty<ResponseSegment>();

        private enum TagScan
        {
            Tag,
            NotATag,
            Incomplete,
        }

        private enum DotKind
        {
            Plain,
            Terminator,
            NeedMore,
        }

        private string _pending = "";
        private readonly StringBuilder _text = new StringBuilder();
        private readonly List<string> _actions = new List<string>();
        private string _currentEmotion = DefaultEmotion;
        private string _segmentEmotion = DefaultEmotion;
        private bool _hasText;
        private bool _terminated;

        /// <inheritdoc />
        public void Reset()
        {
            _pending = "";
            _text.Length = 0;
            _actions.Clear();
            _currentEmotion = DefaultEmotion;
            _segmentEmotion = DefaultEmotion;
            _hasText = false;
            _terminated = false;
        }

        /// <inheritdoc />
        public IReadOnlyList<ResponseSegment> Feed(string delta)
        {
            if (string.IsNullOrEmpty(delta)) return None;

            _pending += delta;
            List<ResponseSegment> output = null;
            Process(false, ref output);
            return output ?? None;
        }

        /// <inheritdoc />
        public IReadOnlyList<ResponseSegment> Flush()
        {
            List<ResponseSegment> output = null;
            Process(true, ref output);

            if (_hasText) Emit(ref output);

            if (_actions.Count > 0)
            {
                // 只剩动作、没有文字：用一个空文本的段把动作带出去。
                var segment = new ResponseSegment { Text = "", Emotion = _currentEmotion };
                segment.Actions.AddRange(_actions);
                _actions.Clear();
                (output ??= new List<ResponseSegment>()).Add(segment);
            }

            return output ?? None;
        }

        // ------------------------------------------------------------------ scanning

        private void Process(bool flush, ref List<ResponseSegment> output)
        {
            string s = _pending;
            int i = 0;

            while (i < s.Length)
            {
                char c = s[i];

                if (c == '[')
                {
                    TagScan scan = ScanTag(s, i, out int close);
                    if (scan == TagScan.Incomplete && !flush) break; // 等下一段把它补全

                    if (scan == TagScan.Tag)
                    {
                        HandleTag(s.Substring(i + 1, close - i - 1), ref output);
                        i = close + 1;
                        continue;
                    }

                    AppendPlain(c, ref output); // 不是标签（或 Flush 时仍未闭合）：当普通文字
                    i++;
                    continue;
                }

                if (c == '.')
                {
                    DotKind kind = ClassifyDot(s, i, flush, out int runEnd);
                    if (kind == DotKind.NeedMore) break;

                    if (kind == DotKind.Terminator)
                    {
                        AppendTerminator(s, i, runEnd - i + 1);
                        i = runEnd + 1;
                        continue;
                    }

                    AppendPlain(c, ref output);
                    i++;
                    continue;
                }

                if (c == '\n' || c == '\r')
                {
                    if (_hasText) Emit(ref output); // 换行是硬边界，不用等后面的字符
                    i++;
                    continue;
                }

                if (IsTerminator(c))
                {
                    AppendTerminator(s, i, 1);
                    i++;
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    // 段首的空白、句末标点之后的空白都不要；句子中间的保留（英文单词之间）。
                    if (_hasText && !_terminated) _text.Append(c);
                    i++;
                    continue;
                }

                if (_terminated && IsCloserHere(c))
                {
                    _text.Append(c); // 「好！」然后… 里的右引号跟着前一句
                    i++;
                    continue;
                }

                AppendPlain(c, ref output);
                i++;
            }

            _pending = i >= s.Length ? "" : s.Substring(i);
        }

        /// <summary>从 s[start] == '[' 开始，看它是不是一个完整的标签。</summary>
        private static TagScan ScanTag(string s, int start, out int close)
        {
            close = -1;
            int j = start + 1;
            while (j < s.Length)
            {
                char c = s[j];
                if (c == ']')
                {
                    close = j;
                    return j > start + 1 ? TagScan.Tag : TagScan.NotATag; // "[]" 不是标签
                }

                bool letter = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';
                if (!letter || j - start > MaxTagNameLength) return TagScan.NotATag;
                j++;
            }

            return TagScan.Incomplete;
        }

        /// <summary>
        /// 判断 s[start] 处的 '.' 是不是句末。runEnd = 这一串连续的 '.' 的最后一个下标。
        /// </summary>
        private static DotKind ClassifyDot(string s, int start, bool flush, out int runEnd)
        {
            int j = start;
            while (j < s.Length && s[j] == '.') j++;
            runEnd = j - 1;

            // 这串点一直到了缓冲末尾：后面可能还有点，也可能是小数，等下一个字符。Flush 时它就是结尾。
            if (j >= s.Length) return flush ? DotKind.Terminator : DotKind.NeedMore;

            if (j - start >= 2) return DotKind.Terminator; // "..." 省略号

            // 单个点：看它后面（跳过紧跟着的标签）是什么。
            int k = j;
            while (true)
            {
                char next = s[k];
                if (char.IsWhiteSpace(next) || IsClosingPunctuation(next)) return DotKind.Terminator;
                if (next != '[') return DotKind.Plain; // 3.14、example.com

                TagScan scan = ScanTag(s, k, out int close);
                if (scan == TagScan.NotATag) return DotKind.Plain;
                if (scan == TagScan.Incomplete) return flush ? DotKind.Plain : DotKind.NeedMore;

                k = close + 1;
                if (k >= s.Length) return flush ? DotKind.Terminator : DotKind.NeedMore;
            }
        }

        // ------------------------------------------------------------------ building segments

        private void HandleTag(string name, ref List<ResponseSegment> output)
        {
            // 句末标点之后的标签属于下一句：先把上一句交出去。
            if (_terminated) Emit(ref output);

            string tag = name.ToLowerInvariant();
            if (Array.IndexOf(ExpressionController.Tags, tag) >= 0)
            {
                _currentEmotion = tag;
            }
            else if (AnimationCatalog.TryGetActionForTag(tag, out _))
            {
                _actions.Add(tag);
            }

            // 其余的是模型自创的标签：丢弃。
        }

        private void AppendPlain(char c, ref List<ResponseSegment> output)
        {
            if (_terminated) Emit(ref output);
            BeginTextIfNeeded();
            _text.Append(c);
        }

        private void AppendTerminator(string s, int start, int count)
        {
            // 一段还没有文字就先来了标点（比如以 "…" 开头）：把它当作这一段的开头，不在这里切。
            bool leading = !_hasText;
            BeginTextIfNeeded();
            _text.Append(s, start, count);
            if (!leading) _terminated = true;
        }

        private void BeginTextIfNeeded()
        {
            if (_hasText) return;
            _hasText = true;
            _segmentEmotion = _currentEmotion; // 这一段的情绪在第一个文字出现时定下来
        }

        private void Emit(ref List<ResponseSegment> output)
        {
            string text = _text.ToString().Trim();
            _text.Length = 0;
            _hasText = false;
            _terminated = false;
            if (text.Length == 0) return; // 不产生空文本的段；攒着的动作留给下一段

            var segment = new ResponseSegment { Text = text, Emotion = _segmentEmotion };
            segment.Actions.AddRange(_actions);
            _actions.Clear();
            (output ??= new List<ResponseSegment>()).Add(segment);
        }

        // ------------------------------------------------------------------ character classes

        private static bool IsTerminator(char c)
        {
            switch (c)
            {
                case '。':
                case '！':
                case '？':
                case '!':
                case '?':
                case '…':
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>可以出现在句末标点后面、仍然属于这一句的右引号 / 右括号。</summary>
        private static bool IsClosingPunctuation(char c)
        {
            switch (c)
            {
                case '"':
                case '\'':
                case '”':
                case '’':
                case '」':
                case '』':
                case '）':
                case ')':
                case '】':
                case '》':
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 当前这一段里，c 是否在收尾。直引号（" 和 '）左右同形：只有这一段里已经出现过奇数个，才算右引号。
        /// </summary>
        private bool IsCloserHere(char c)
        {
            if (!IsClosingPunctuation(c)) return false;
            if (c != '"' && c != '\'') return true;

            int count = 0;
            for (int i = 0; i < _text.Length; i++)
            {
                if (_text[i] == c) count++;
            }

            return (count & 1) == 1;
        }
    }
}
