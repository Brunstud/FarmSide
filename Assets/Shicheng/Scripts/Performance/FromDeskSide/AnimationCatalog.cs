using System;

namespace DeskSide.Avatar
{
    /// <summary>
    /// 动画相关的名字表：片段名、Animator 参数名、层名，以及「Mixamo 文件名 → 片段名」的映射规则。
    /// 运行时（ActionController）和 Editor 工具（Configure Animations / Build Animator / Validate Assets）共用这一份，
    /// 改名只需要改这里。
    /// </summary>
    public static class AnimationCatalog
    {
        // ---- 循环片段 ----
        public const string Idle = "Idle";
        public const string IdleHappy = "IdleHappy";
        public const string Talk = "Talk";

        // ---- Animator 层 / 状态 / 参数 ----
        public const string LayerBase = "Base";
        public const string LayerTalk = "Talk";
        public const string LayerAction = "Action";
        public const string EmptyState = "Empty";
        public const string ParamHappyIdle = "HappyIdle";
        public const string ParamTalking = "Talking";

        /// <summary>
        /// 一次性动作。名字同时是：动画片段名、Action 层的状态名、Animator 的 Trigger 参数名、
        /// ActionController.PlayAction 的参数。
        /// </summary>
        public static readonly string[] Actions =
        {
            "Wave", "Nod", "Shake", "Bow", "Clap", "Think", "Shy", "LookAround", "Stretch",
        };

        /// <summary>一条映射规则：文件名里包含 FilePattern（不区分大小写）→ 片段命名为 ClipName。</summary>
        public readonly struct ClipRule
        {
            public readonly string FilePattern;
            public readonly string ClipName;
            public readonly bool Loop;

            public ClipRule(string filePattern, string clipName, bool loop)
            {
                FilePattern = filePattern;
                ClipName = clipName;
                Loop = loop;
            }
        }

        /// <summary>
        /// 12 条映射规则。匹配时按 FilePattern 从长到短尝试（见 <see cref="TryMatchFile"/>），
        /// 所以 "Happy Idle" 不会被 "@Idle" / "Idle" 抢走。
        /// </summary>
        public static readonly ClipRule[] ClipRules =
        {
            new ClipRule("@Idle", Idle, true),
            new ClipRule("Happy Idle", IdleHappy, true),
            new ClipRule("Talking", Talk, true),
            new ClipRule("Waving", "Wave", false),
            new ClipRule("Head Nod Yes", "Nod", false),
            new ClipRule("Shaking Head No", "Shake", false),
            new ClipRule("Quick Formal Bow", "Bow", false),
            new ClipRule("Clapping", "Clap", false),
            new ClipRule("Thinking", "Think", false),
            new ClipRule("Bashful", "Shy", false),
            new ClipRule("Looking Around", "LookAround", false),
            new ClipRule("Arm Stretching", "Stretch", false),
        };

        private static ClipRule[] _rulesLongestFirst;

        /// <summary>
        /// 按文件名（可以带路径和扩展名）找到对应的规则。先匹配更长的模式，不区分大小写。
        /// </summary>
        public static bool TryMatchFile(string fileName, out ClipRule rule)
        {
            if (_rulesLongestFirst == null)
            {
                var sorted = (ClipRule[])ClipRules.Clone();
                Array.Sort(sorted, (a, b) => b.FilePattern.Length.CompareTo(a.FilePattern.Length));
                _rulesLongestFirst = sorted;
            }

            if (!string.IsNullOrEmpty(fileName))
            {
                foreach (var candidate in _rulesLongestFirst)
                {
                    if (fileName.IndexOf(candidate.FilePattern, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        rule = candidate;
                        return true;
                    }
                }
            }

            rule = default;
            return false;
        }

        /// <summary>
        /// 把任意大小写的动作名规范成 <see cref="Actions"/> 里的写法；不认识则返回 null。
        /// </summary>
        public static string NormalizeAction(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            name = name.Trim();
            foreach (var action in Actions)
            {
                if (string.Equals(action, name, StringComparison.OrdinalIgnoreCase)) return action;
            }

            return null;
        }

        /// <summary>
        /// 标签协议里的动作标签 → 动作名：
        /// wave→Wave，nod→Nod，shake→Shake，bow→Bow，clap→Clap，think_pose→Think。
        /// 标签可以带或不带方括号，不区分大小写。
        /// </summary>
        public static bool TryGetActionForTag(string tag, out string action)
        {
            action = null;
            if (string.IsNullOrWhiteSpace(tag)) return false;

            switch (tag.Trim().Trim('[', ']').ToLowerInvariant())
            {
                case "wave": action = "Wave"; return true;
                case "nod": action = "Nod"; return true;
                case "shake": action = "Shake"; return true;
                case "bow": action = "Bow"; return true;
                case "clap": action = "Clap"; return true;
                case "think_pose": action = "Think"; return true;
                default: return false;
            }
        }
    }
}
