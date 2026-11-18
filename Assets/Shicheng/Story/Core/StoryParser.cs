using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using FarmSide.Story.Steps;

namespace FarmSide.Story
{
    public sealed class ParseResult
    {
        public readonly List<StoryTask> Tasks = new List<StoryTask>();
        public readonly List<VarDecl> Vars = new List<VarDecl>();
        public readonly List<StoryError> Errors = new List<StoryError>();

        public bool HasErrors
        {
            get
            {
                foreach (var e in Errors) if (e.IsError) return true;
                return false;
            }
        }
    }

    /// <summary>
    /// Parser for .story files. Line based; indentation is free; '#' starts a comment (outside quotes,
    /// at the start of a word). See Docs/StorySystem.md for the full syntax.
    ///
    ///   var trust 0
    ///   task intro_wake priority=story once cooldown=30
    ///     when !intro_done
    ///     goto bed_side
    ///     if trust >= 30
    ///       say L_warm
    ///     else
    ///       say L_cold
    ///     end
    ///   end
    ///
    /// The parser keeps going after an error so one run reports every problem as "file:line message".
    /// </summary>
    public static class StoryParser
    {
        sealed class Token
        {
            public string Text;     // unquoted text (quotes removed)
            public bool Quoted;     // whole token was a "quoted string"
            public string AttrKey;  // non-null for key=value tokens
            public string AttrValue;
        }

        sealed class IfFrame
        {
            public IfStep If;
            public JumpStep ElseJump;
            public int Line;
        }

        public static ParseResult Parse(string text, string fileName)
        {
            var result = new ParseResult();
            fileName = string.IsNullOrEmpty(fileName) ? "<story>" : fileName;
            if (text == null) return result;

            StoryTask task = null;
            var ifs = new List<IfFrame>();
            bool sawStep = false;

            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int n = 0; n < lines.Length; n++)
            {
                int lineNo = n + 1;
                string raw = lines[n];
                if (n == 0 && raw.Length > 0 && raw[0] == (char)0xFEFF) raw = raw.Substring(1);

                string code = StripComment(raw, out string quoteError).Trim();
                if (code.Length == 0) continue;

                void Error(string msg) => result.Errors.Add(new StoryError(fileName, lineNo, msg));
                void Warn(string msg) => result.Errors.Add(new StoryError(fileName, lineNo, msg, StorySeverity.Warning));

                if (quoteError != null) { Error(quoteError); continue; }

                var tokens = Tokenize(code);
                string keyword = tokens[0].Quoted ? null : tokens[0].Text;
                if (keyword == null) { Error("a line must start with a command"); continue; }
                string rest = code.Substring(Math.Min(code.Length, FirstWordLength(code))).Trim();

                // ------------------------------------------------ top level
                if (task == null)
                {
                    if (keyword == "task")
                    {
                        task = ParseTaskHeader(code, fileName, lineNo, Error);
                        ifs.Clear();
                        sawStep = false;
                    }
                    else if (keyword == "var")
                    {
                        ParseVar(tokens, fileName, lineNo, result, Error, Warn);
                    }
                    else if (keyword == "end")
                    {
                        Error("'end' without an open task or if");
                    }
                    else
                    {
                        Error($"'{keyword}' outside a task (expected 'task <id>' or 'var <key> <value>')");
                    }
                    continue;
                }

                // ------------------------------------------------ inside a task
                switch (keyword)
                {
                    case "task":
                        Error($"task '{task.Id}' (line {task.Line}) is missing 'end' before the next task");
                        CloseTask(task, ifs, result, fileName);
                        task = ParseTaskHeader(code, fileName, lineNo, Error);
                        ifs.Clear();
                        sawStep = false;
                        continue;

                    case "var":
                        Error("'var' must be at the top level, outside tasks");
                        continue;

                    case "when":
                        if (sawStep) Error("'when' must come before the first step of the task");
                        else if (task.When != null) Error("task already has a 'when' (combine conditions with and / or)");
                        else if (rest.Length == 0) Error("'when' needs a condition");
                        else if (Condition.TryParse(rest, out var whenCond, out var whenErr)) { task.When = whenCond; task.WhenLine = lineNo; }
                        else Error(whenErr);
                        continue;

                    case "if":
                    {
                        sawStep = true;
                        if (rest.Length == 0) { Error("'if' needs a condition"); continue; }
                        if (!Condition.TryParse(rest, out var cond, out var condErr)) { Error(condErr); cond = Condition.Parse("false"); }
                        var step = new IfStep { Condition = cond };
                        AddStep(task, step, fileName, lineNo, code);
                        ifs.Add(new IfFrame { If = step, Line = lineNo });
                        continue;
                    }

                    case "else":
                    {
                        if (tokens.Count > 1) Error("'else' takes no arguments (use a nested if)");
                        if (ifs.Count == 0) { Error("'else' without 'if'"); continue; }
                        var frame = ifs[ifs.Count - 1];
                        if (frame.ElseJump != null) { Error($"second 'else' for the if at line {frame.Line}"); continue; }
                        var jump = new JumpStep();
                        AddStep(task, jump, fileName, lineNo, "else");
                        frame.ElseJump = jump;
                        frame.If.ElseIndex = task.Steps.Count;
                        continue;
                    }

                    case "end":
                        if (tokens.Count > 1) Error("'end' takes no arguments");
                        if (ifs.Count > 0)
                        {
                            var frame = ifs[ifs.Count - 1];
                            ifs.RemoveAt(ifs.Count - 1);
                            if (frame.ElseJump != null) frame.ElseJump.Target = task.Steps.Count;
                            else frame.If.ElseIndex = task.Steps.Count;
                        }
                        else
                        {
                            CloseTask(task, ifs, result, fileName);
                            task = null;
                        }
                        continue;
                }

                sawStep = true;
                var parsed = ParseStep(keyword, tokens, rest, Error, Warn);
                if (parsed != null) AddStep(task, parsed, fileName, lineNo, code);
            }

            if (task != null)
            {
                result.Errors.Add(new StoryError(fileName, task.Line, $"task '{task.Id}' is missing 'end'"));
                CloseTask(task, ifs, result, fileName);
            }
            return result;
        }

        static void CloseTask(StoryTask task, List<IfFrame> ifs, ParseResult result, string fileName)
        {
            foreach (var f in ifs)
            {
                result.Errors.Add(new StoryError(fileName, f.Line, "'if' is missing 'end'"));
                if (f.ElseJump != null) f.ElseJump.Target = task.Steps.Count;
                else f.If.ElseIndex = task.Steps.Count;
            }
            ifs.Clear();
            if (task.Id != null) result.Tasks.Add(task);
        }

        static void AddStep(StoryTask task, Step step, string file, int line, string source)
        {
            step.File = file;
            step.Line = line;
            step.Source = source;
            task.Steps.Add(step);
        }

        // ------------------------------------------------------------------ headers

        /// <summary>Header line, optionally with an inline condition: "task id options... when &lt;condition&gt;".</summary>
        static StoryTask ParseTaskHeader(string code, string file, int line, Action<string> error)
        {
            string whenText = null;
            int w = IndexOfWord(code, "when");
            if (w > 0)
            {
                whenText = code.Substring(w + 4).Trim();
                code = code.Substring(0, w).TrimEnd();
            }
            var task = ParseTaskHeader(Tokenize(code), file, line, error);
            if (whenText != null)
            {
                if (whenText.Length == 0) error("'when' needs a condition");
                else if (Condition.TryParse(whenText, out var cond, out var condError)) { task.When = cond; task.WhenLine = line; }
                else error(condError);
            }
            return task;
        }

        /// <summary>Index of a whole word outside quotes, or -1.</summary>
        static int IndexOfWord(string s, string word)
        {
            bool inQuotes = false;
            for (int i = 0; i + word.Length <= s.Length; i++)
            {
                if (s[i] == '"') { inQuotes = !inQuotes; continue; }
                if (inQuotes || string.CompareOrdinal(s, i, word, 0, word.Length) != 0) continue;
                bool startOk = i == 0 || char.IsWhiteSpace(s[i - 1]);
                bool endOk = i + word.Length == s.Length || char.IsWhiteSpace(s[i + word.Length]);
                if (startOk && endOk) return i;
            }
            return -1;
        }

        static StoryTask ParseTaskHeader(List<Token> tokens, string file, int line, Action<string> error)
        {
            var task = new StoryTask { File = file, Line = line };
            if (tokens.Count < 2 || tokens[1].AttrKey != null || tokens[1].Quoted)
            {
                error("'task' needs an id: task <id> [priority=story|reaction|routine] [once] [cooldown=seconds] [interrupt=story] [on=signal]");
                task.Id = "<unnamed@" + line + ">";
                return task;
            }
            task.Id = tokens[1].Text;
            if (!IsIdentifier(task.Id)) error($"bad task id '{task.Id}' (letters, digits, '_' and '.')");

            for (int i = 2; i < tokens.Count; i++)
            {
                var t = tokens[i];
                if (t.AttrKey == null)
                {
                    if (t.Text == "once") task.Once = true;
                    else error($"unknown task option '{t.Text}'");
                    continue;
                }
                switch (t.AttrKey)
                {
                    case "priority":
                        switch (t.AttrValue)
                        {
                            case "story": task.Priority = TaskPriority.Story; break;
                            case "reaction": task.Priority = TaskPriority.Reaction; break;
                            case "routine": task.Priority = TaskPriority.Routine; break;
                            default: error($"priority must be story, reaction or routine (got '{t.AttrValue}')"); break;
                        }
                        break;
                    case "cooldown":
                        if (TryFloat(t.AttrValue, out float cd) && cd >= 0) task.Cooldown = cd;
                        else error($"cooldown must be a number of seconds (got '{t.AttrValue}')");
                        break;
                    case "once":
                        if (t.AttrValue == "true") task.Once = true;
                        else if (t.AttrValue == "false") task.Once = false;
                        else error("once=true|false");
                        break;
                    case "interrupt":
                        if (t.AttrValue == "story") task.InterruptStory = true;
                        else if (t.AttrValue == "none") task.InterruptStory = false;
                        else error($"interrupt=story|none (got '{t.AttrValue}')");
                        break;
                    case "on":
                        if (string.IsNullOrEmpty(t.AttrValue)) error("on= needs a signal pattern, e.g. on=gift:*");
                        else task.OnSignal = t.AttrValue;
                        break;
                    default:
                        error($"unknown task option '{t.AttrKey}='");
                        break;
                }
            }
            return task;
        }

        static void ParseVar(List<Token> tokens, string file, int line, ParseResult result, Action<string> error, Action<string> warn)
        {
            if (tokens.Count != 3) { error("usage: var <key> <default value>"); return; }
            string key = tokens[1].Text;
            if (!Blackboard.IsValidKey(key)) warn($"blackboard key '{key}' does not follow the naming rule (lowercase, digits, '_' or '.')");
            if (!TryValue(tokens[2], out var v, out bool bare)) { error($"bad value '{tokens[2].Text}'"); return; }
            if (bare) warn($"unquoted string \"{tokens[2].Text}\" (write strings in quotes)");
            result.Vars.Add(new VarDecl { Key = key, Default = v, File = file, Line = line });
        }

        // ------------------------------------------------------------------ steps

        static Step ParseStep(string keyword, List<Token> tokens, string rest, Action<string> error, Action<string> warn)
        {
            // Split positional arguments and key=value attributes.
            var args = new List<Token>();
            var attrs = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 1; i < tokens.Count; i++)
            {
                var t = tokens[i];
                if (t.AttrKey != null)
                {
                    if (attrs.ContainsKey(t.AttrKey)) error($"option '{t.AttrKey}' given twice");
                    attrs[t.AttrKey] = t.AttrValue;
                }
                else args.Add(t);
            }

            bool Args(int min, int max, string usage)
            {
                if (args.Count >= min && args.Count <= max) return true;
                error($"{(args.Count < min ? "missing argument" : "too many arguments")} — usage: {usage}");
                return false;
            }

            bool NoAttrs()
            {
                if (attrs.Count == 0) return true;
                foreach (var k in attrs.Keys) error($"'{keyword}' has no option '{k}='");
                return false;
            }

            switch (keyword)
            {
                case "goto":
                    if (!Args(1, 1, "goto <pointId>") || !NoAttrs()) return null;
                    return new GotoStep { PointId = args[0].Text };

                case "face":
                    if (!Args(1, 1, "face player|none|<pointId>") || !NoAttrs()) return null;
                    return new FaceStep { Target = args[0].Text };

                case "look":
                    if (!Args(1, 1, "look player|none|<pointId>") || !NoAttrs()) return null;
                    return new LookStep { Target = args[0].Text };

                case "approach":
                {
                    if (!Args(1, 2, "approach player [distance]") || !NoAttrs()) return null;
                    if (args[0].Text != TargetNames.Player) { error($"approach only supports 'player' for now (got '{args[0].Text}'); use goto for points"); return null; }
                    float dist = -1f;   // omitted: the NPC's talk distance (P2)
                    if (args.Count == 2 && (!TryFloat(args[1].Text, out dist) || dist < 0)) { error($"bad distance '{args[1].Text}'"); return null; }
                    return new ApproachStep { Target = args[0].Text, Distance = dist };
                }

                case "say":
                {
                    if (!Args(1, 2, "say <lineId> [nowait]") || !NoAttrs()) return null;
                    bool noWait = false;
                    if (args.Count == 2)
                    {
                        if (args[1].Text == "nowait") noWait = true;
                        else { error($"unknown say option '{args[1].Text}' (only 'nowait')"); return null; }
                    }
                    return new SayStep { LineId = args[0].Text, NoWait = noWait };
                }

                case "wait":
                {
                    if (!Args(1, 1, "wait <seconds>") || !NoAttrs()) return null;
                    if (!TryFloat(args[0].Text, out float s) || s < 0) { error($"bad seconds '{args[0].Text}'"); return null; }
                    return new WaitStep { Seconds = s };
                }

                case "wait_player":
                {
                    if (!Args(1, 1, "wait_player <distance> [timeout=s] [else=lineId] [nudges=n]")) return null;
                    if (!TryFloat(args[0].Text, out float d) || d < 0) { error($"bad distance '{args[0].Text}'"); return null; }
                    var step = new WaitPlayerStep { Distance = d };
                    return ReadNudgeAttrs(step, attrs, error) ? step : null;
                }

                case "wait_signal":
                {
                    if (!Args(1, 1, "wait_signal <signal pattern> [timeout=s] [else=lineId] [nudges=n]")) return null;
                    var step = new WaitSignalStep { Pattern = args[0].Text };
                    return ReadNudgeAttrs(step, attrs, error) ? step : null;
                }

                case "anim":
                    if (!Args(1, 1, "anim <tag>") || !NoAttrs()) return null;
                    return new AnimStep { Tag = args[0].Text.Trim('[', ']') };

                case "act":
                {
                    if (!Args(2, 2, "act <activity> <seconds>") || !NoAttrs()) return null;
                    if (!TryFloat(args[1].Text, out float s) || s < 0) { error($"bad seconds '{args[1].Text}'"); return null; }
                    return new ActStep { Activity = args[0].Text, Seconds = s };
                }

                case "follow":
                    if (!Args(1, 1, "follow on|off") || !NoAttrs()) return null;
                    if (args[0].Text == "on") return new FollowStep { On = true };
                    if (args[0].Text == "off") return new FollowStep { On = false };
                    error($"follow on|off (got '{args[0].Text}')");
                    return null;

                case "set":
                {
                    if (!Args(2, 2, "set <key> <value>") || !NoAttrs()) return null;
                    string key = args[0].Text;
                    if (!Blackboard.IsValidKey(key)) warn($"blackboard key '{key}' does not follow the naming rule (lowercase, digits, '_' or '.')");
                    if (!TryValue(args[1], out var v, out bool bare)) { error($"bad value '{args[1].Text}'"); return null; }
                    if (bare) warn($"unquoted string \"{args[1].Text}\" (write strings in quotes)");
                    return new SetStep { Key = key, Value = v };
                }

                case "add":
                {
                    if (!Args(2, 2, "add <key> <number>") || !NoAttrs()) return null;
                    string key = args[0].Text;
                    if (!Blackboard.IsValidKey(key)) warn($"blackboard key '{key}' does not follow the naming rule (lowercase, digits, '_' or '.')");
                    if (!double.TryParse(args[1].Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double amount)) { error($"bad number '{args[1].Text}'"); return null; }
                    return new AddStep { Key = key, Amount = amount };
                }

                case "emit":
                    if (!Args(1, 1, "emit <signal>") || !NoAttrs()) return null;
                    return new EmitStep { Signal = args[0].Text };

                case "unlock":
                    if (!Args(1, 1, "unlock <id>") || !NoAttrs()) return null;
                    return new EmitStep { Signal = "unlock:" + args[0].Text };

                case "hint":
                {
                    string text = args.Count == 1 && args[0].Quoted && attrs.Count == 0 ? args[0].Text : rest.Trim();
                    if (text.Length == 0) { error("hint needs a text: hint \"...\""); return null; }
                    return new EmitStep { Signal = "hint:" + text, LogMessage = "[Story] hint: " + text };
                }

                case "call":
                    if (!Args(1, 1, "call <taskId>") || !NoAttrs()) return null;
                    return new CallStep { TaskId = args[0].Text };

                default:
                    error($"unknown command '{keyword}'");
                    return null;
            }
        }

        static bool ReadNudgeAttrs(NudgeWaitStep step, Dictionary<string, string> attrs, Action<string> error)
        {
            bool ok = true;
            foreach (var kv in attrs)
            {
                switch (kv.Key)
                {
                    case "timeout":
                        if (TryFloat(kv.Value, out float t) && t >= 0) step.Timeout = t;
                        else { error($"bad timeout '{kv.Value}'"); ok = false; }
                        break;
                    case "else":
                        if (string.IsNullOrEmpty(kv.Value)) { error("else= needs a line id"); ok = false; }
                        else step.ElseLine = kv.Value;
                        break;
                    case "nudges":
                        if (int.TryParse(kv.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= 0) step.MaxNudges = n;
                        else { error($"bad nudges '{kv.Value}'"); ok = false; }
                        break;
                    default:
                        error($"unknown option '{kv.Key}=' (timeout=, else=, nudges=)");
                        ok = false;
                        break;
                }
            }
            if (ok && step.ElseLine != null && step.Timeout <= 0)
            {
                error("else= needs timeout= as well");
                ok = false;
            }
            return ok;
        }

        // ------------------------------------------------------------------ lexing helpers

        /// <summary>Remove a '#' comment (only outside quotes and at the start of a word).</summary>
        public static string StripComment(string line, out string error)
        {
            error = null;
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '\\' && i + 1 < line.Length) { i++; continue; }
                    if (c == '"') inQuotes = false;
                    continue;
                }
                if (c == '"') { inQuotes = true; continue; }
                if (c == '#' && (i == 0 || char.IsWhiteSpace(line[i - 1]))) return line.Substring(0, i);
            }
            if (inQuotes) error = "unterminated quote";
            return line;
        }

        static int FirstWordLength(string code)
        {
            int i = 0;
            while (i < code.Length && !char.IsWhiteSpace(code[i])) i++;
            return i;
        }

        /// <summary>Split on whitespace; "quoted strings" (with \" escapes) stay one token; key=value and key="v w" become attributes.</summary>
        static List<Token> Tokenize(string code)
        {
            var list = new List<Token>();
            int i = 0;
            while (i < code.Length)
            {
                if (char.IsWhiteSpace(code[i])) { i++; continue; }
                var sb = new StringBuilder();
                bool wholeQuoted = code[i] == '"';
                bool anyQuote = false;
                int eq = -1;
                while (i < code.Length && !char.IsWhiteSpace(code[i]))
                {
                    char c = code[i];
                    if (c == '"')
                    {
                        anyQuote = true;
                        i++;
                        while (i < code.Length && code[i] != '"')
                        {
                            if (code[i] == '\\' && i + 1 < code.Length) i++;
                            sb.Append(code[i++]);
                        }
                        i++;   // closing quote (StripComment already rejected unterminated ones)
                        continue;
                    }
                    if (c == '=' && eq < 0 && !anyQuote) eq = sb.Length;
                    sb.Append(c);
                    i++;
                }

                string text = sb.ToString();
                var token = new Token { Text = text, Quoted = wholeQuoted };
                if (!wholeQuoted && eq > 0)
                {
                    token.AttrKey = text.Substring(0, eq);
                    token.AttrValue = text.Substring(eq + 1);
                }
                list.Add(token);
            }
            return list;
        }

        static bool TryFloat(string s, out float value) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        /// <summary>Literal value of a token: true/false/number/"string"; a bare word becomes a string (bare = true).</summary>
        static bool TryValue(Token t, out StoryValue value, out bool bare)
        {
            bare = false;
            if (t.Quoted) { value = StoryValue.From(t.Text); return true; }
            if (StoryValue.TryParseLiteral(t.Text, out value)) return true;
            if (t.Text.Length == 0) return false;
            bare = true;
            value = StoryValue.From(t.Text);
            return true;
        }

        static bool IsIdentifier(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '.')) return false;
            return true;
        }
    }
}
