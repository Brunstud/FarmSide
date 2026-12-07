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
        /// <summary>P3a: lines defined inline (say &lt;id&gt; "text" / say "text").</summary>
        public readonly List<LineEntry> InlineLines = new List<LineEntry>();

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
            LessonBuilder lesson = null;   // P3b: set while inside "lesson ... end"
            var ifs = new List<IfFrame>();
            bool sawStep = false;
            int draftCount = 0;   // P3a: draft lines (say "text") per task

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
                        draftCount = 0;
                    }
                    else if (keyword == "lesson")
                    {
                        task = ParseLessonHeader(code, fileName, lineNo, result, Error, out lesson);
                        ifs.Clear();
                        sawStep = false;
                        draftCount = 0;
                    }
                    else if (keyword == "var")
                    {
                        ParseVar(tokens, fileName, lineNo, result, Error, Warn);
                    }
                    else if (keyword == "line")
                    {
                        ParseLineDef(tokens, fileName, lineNo, result, Error);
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

                // ------------------------------------------------ inside a task / lesson
                switch (keyword)
                {
                    case "task":
                    case "lesson":
                        Error($"{(lesson != null ? "lesson" : "task")} '{task.Id}' (line {task.Line}) is missing 'end' before the next {keyword}");
                        CloseTask(task, ifs, result, fileName);
                        lesson = null;
                        task = keyword == "task"
                            ? ParseTaskHeader(code, fileName, lineNo, Error)
                            : ParseLessonHeader(code, fileName, lineNo, result, Error, out lesson);
                        ifs.Clear();
                        sawStep = false;
                        draftCount = 0;
                        continue;

                    case "var":
                        Error("'var' must be at the top level, outside tasks");
                        continue;

                    case "line":
                        ParseLineDef(tokens, fileName, lineNo, result, Error);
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
                        if (lesson != null) { Error("'if' is not supported inside a lesson (put the branch in a task and 'call' it)"); continue; }
                        if (rest.Length == 0) { Error("'if' needs a condition"); continue; }
                        if (!Condition.TryParse(rest, out var cond, out var condErr)) { Error(condErr); cond = Condition.Parse("false"); }
                        var step = new IfStep { Condition = cond };
                        AddStep(task, step, fileName, lineNo, code);
                        ifs.Add(new IfFrame { If = step, Line = lineNo });
                        continue;
                    }

                    case "else":
                    {
                        if (lesson != null) { Error("'else' is not supported inside a lesson"); continue; }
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
                        if (lesson != null)
                        {
                            AssembleLesson(task, lesson, fileName, result);
                            CloseTask(task, ifs, result, fileName);
                            task = null;
                            lesson = null;
                        }
                        else if (ifs.Count > 0)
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

                // P3b: lesson directives (intro, demo, stay_near, expect, on_wrong, praise, fail_soft).
                if (LessonDirectives.Contains(keyword))
                {
                    if (lesson == null) Error($"'{keyword}' is only valid inside a lesson (lesson <id> ... end)");
                    else ParseLessonDirective(keyword, tokens, lesson, fileName, lineNo, code, result, Error, Warn, () => ++draftCount);
                    continue;
                }

                var parsed = ParseStep(keyword, tokens, rest, Error, Warn);
                if (parsed == null) continue;
                if (lesson != null) Stamp(parsed, fileName, lineNo, code, lesson.Current);
                else AddStep(task, parsed, fileName, lineNo, code);

                // P3a: inline line definitions.
                if (parsed is SayStep say) RegisterSay(say, fileName, lineNo, task.Id, result, Warn, () => ++draftCount);
                // P0: inline inner-voice lines (speaker player_voice, never voiced).
                if (parsed is ThinkStep think && think.InlineText != null)
                {
                    if (think.Draft)
                    {
                        think.LineId = DraftId(fileName, task.Id, ++draftCount);
                        Warn($"draft inner-voice line without a stable id (auto id '{think.LineId}'); write think L_<id> \"...\"");
                    }
                    AddInline(result, think.LineId, think.InlineText, fileName, lineNo, think.Draft, null, LineTable.PlayerVoiceSpeaker);
                }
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
                error("'task' needs an id: task <id> [priority=story|reaction|routine] [once] [cooldown=seconds] [interrupt=story] [on=signal] [time=frozen|free]");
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
                    case "time":
                        if (t.AttrValue == "frozen") task.Time = TaskTime.Frozen;
                        else if (t.AttrValue == "free") task.Time = TaskTime.Free;
                        else error($"time=frozen|free (got '{t.AttrValue}')");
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
                {
                    // R2-P1: [optional] = skip when the point is not placed yet (she stays where she is)
                    const string usage = "goto <pointId> [run] [optional] [on_see=<taskId>]";
                    if (!Args(1, 3, usage)) return null;
                    bool run = false, optional = false;
                    for (int i = 1; i < args.Count; i++)
                    {
                        if (args[i].Text == "run" && !run) run = true;
                        else if (args[i].Text == "optional" && !optional) optional = true;
                        else { error($"{usage} (got '{args[i].Text}')"); return null; }
                    }
                    if (!TakeOnSee(attrs, usage, error, out string onSee) || !NoAttrs()) return null;
                    return new GotoStep { PointId = args[0].Text, Run = run, Optional = optional, OnSee = onSee };
                }

                case "offstage":
                    // P1-b: she hides as soon as the player cannot see her (after her current walk).
                    if (!Args(0, 0, "offstage") || !NoAttrs()) return null;
                    return new OffstageStep();

                case "outfit":
                    // O1: change clothes out of sight and wait for it (unknown keys: StoryValidator).
                    if (!Args(1, 1, "outfit <key>") || !NoAttrs()) return null;
                    return new OutfitStep { Key = args[0].Text };

                case "subtitle":
                {
                    // Q3: subtitle auto|npc|sky (where her subtitles appear; auto = sky while the player is on the stargaze anchor)
                    if (!Args(1, 1, "subtitle auto|npc|sky") || !NoAttrs()) return null;
                    if (!SubtitleSpotRules.TryParse(args[0].Text, out var mode)) { error($"subtitle auto|npc|sky (got '{args[0].Text}')"); return null; }
                    return new SubtitleStep { Mode = mode };
                }

                case "onstage":
                {
                    // P1-b: onstage <pointId> [face=player|point] [onlyUnseen=true|false]
                    const string usage = "onstage <pointId> [face=player|point] [onlyUnseen=true|false]";
                    if (!Args(1, 1, usage)) return null;
                    var step = new OnstageStep { PointId = args[0].Text };
                    foreach (var kv in attrs)
                    {
                        if (kv.Key == "face" && (kv.Value == "player" || kv.Value == "point")) step.FacePlayer = kv.Value == "player";
                        else if (kv.Key == "onlyUnseen" && (kv.Value == "true" || kv.Value == "false")) step.OnlyUnseen = kv.Value == "true";
                        else { error($"bad option '{kv.Key}={kv.Value}' — usage: {usage}"); return null; }
                    }
                    return step;
                }

                case "wait_gaze":
                {
                    // P1-b: wait_gaze [angle=20] [hold=0.5] [timeout=s] [else=lineId] [nudges=n]
                    const string usage = "wait_gaze [angle=20] [hold=0.5] [timeout=s] [else=lineId] [nudges=n]";
                    if (!Args(0, 0, usage)) return null;
                    var step = new WaitGazeStep();
                    foreach (var key in new[] { "angle", "hold" })
                    {
                        if (!attrs.TryGetValue(key, out string text)) continue;
                        attrs.Remove(key);
                        if (!TryFloat(text, out float value) || value < 0f || (key == "angle" && (value <= 0f || value > 180f)))
                        {
                            error($"bad {key}= '{text}' — usage: {usage}");
                            return null;
                        }
                        if (key == "angle") step.Angle = value;
                        else step.Hold = value;
                    }
                    return ReadNudgeAttrs(step, attrs, error) ? step : null;
                }

                case "lead":
                    return ParseLead(args, attrs, error);

                case "free_time":
                    return ParseFreeTime(args, attrs, error);

                case "seek":
                {
                    // R1: seek player [distance]; R2-P1: [dist=<m>] [call=<lineId>] [timeout=<s>] (no distance = talk distance); S-D: [wait=<s>]
                    const string usage = "seek player [dist=<m>] [call=<lineId>] [timeout=<s>] [wait=<s>] [max=<s>] [silent=true|false]";
                    if (!Args(1, 2, usage)) return null;
                    if (args[0].Text != TargetNames.Player) { error($"seek only supports 'player' (got '{args[0].Text}') — usage: {usage}"); return null; }
                    var seek = new SeekStep();
                    if (args.Count == 2 && (!TryFloat(args[1].Text, out seek.Distance) || seek.Distance < 0.3f)) { error($"bad distance '{args[1].Text}' (at least 0.3)"); return null; }
                    foreach (var kv in attrs)
                    {
                        if (kv.Key == "dist" && args.Count == 1 && TryFloat(kv.Value, out float dist) && dist >= 0.3f) seek.Distance = dist;
                        else if (kv.Key == "call" && LineTable.IsValidId(kv.Value)) seek.CallLine = kv.Value;
                        else if (kv.Key == "timeout" && TryFloat(kv.Value, out float t) && t >= 1f) seek.Timeout = t;
                        else if (kv.Key == "wait" && TryFloat(kv.Value, out float w) && w >= 0f) seek.WaitLimit = w;
                        else if (kv.Key == "max" && TryFloat(kv.Value, out float max) && max >= 0f) seek.MaxSeconds = max;
                        else if (kv.Key == "silent" && (kv.Value == "true" || kv.Value == "false")) seek.Silent = kv.Value == "true";
                        else { error($"bad option '{kv.Key}={kv.Value}' — usage: {usage} (dist >= 0.3, timeout >= 1, wait >= 0, max >= 0)"); return null; }
                    }
                    return seek;
                }

                case "warp":
                {
                    // B1 patch: warp <pointId> [face=player|point] [onlyUnseen=true|false]
                    const string usage = "warp <pointId> [face=player|point] [onlyUnseen=true|false] [reason=Day1Morning|Day2Morning|EndingB|BeforeFinalRoom|DeathReset|OldDoorFlash|FinaleReset]";
                    if (!Args(1, 1, usage)) return null;
                    var warp = new WarpStep { PointId = args[0].Text };
                    foreach (var kv in attrs)
                    {
                        if (kv.Key == "face" && (kv.Value == "player" || kv.Value == "point")) warp.FacePlayer = kv.Value == "player";
                        else if (kv.Key == "onlyUnseen" && (kv.Value == "true" || kv.Value == "false")) warp.OnlyUnseen = kv.Value == "true";
                        else if (kv.Key == "reason" && WarpRules.TryParse(kv.Value, out var reason)) warp.Reason = reason;
                        else { error($"bad option '{kv.Key}={kv.Value}' — usage: {usage}"); return null; }
                    }
                    return warp;
                }

                case "think":
                {
                    // P0: the player's inner voice. Same forms as say (no tone: inner voice is not voiced).
                    if (!NoAttrs()) return null;
                    var say = ParseSay(args, error, "think <lineId> [\"text\"] [nowait]  or  think \"text\" [nowait]");
                    if (say == null) return null;
                    return new ThinkStep { LineId = say.LineId, InlineText = say.InlineText, Draft = say.Draft, NoWait = say.NoWait };
                }

                case "gait":
                {
                    if (!Args(1, 2, "gait run|walk [speed 0.8-1.25]") || !NoAttrs()) return null;
                    NpcGait gait;
                    if (args[0].Text == "run") gait = NpcGait.Run;
                    else if (args[0].Text == "walk") gait = NpcGait.Walk;
                    else { error($"gait run|walk (got '{args[0].Text}')"); return null; }
                    float speed = -1f;
                    if (args.Count == 2)
                    {
                        if (gait != NpcGait.Run) { error("gait walk takes no speed (the walk rate follows the distance to the goal)"); return null; }
                        if (!TryFloat(args[1].Text, out speed) || speed < GaitLimits.MinRunSpeed - 1e-4f || speed > GaitLimits.MaxRunSpeed + 1e-4f)
                        {
                            error($"bad run speed '{args[1].Text}' ({GaitLimits.MinRunSpeed.ToString(CultureInfo.InvariantCulture)}-{GaitLimits.MaxRunSpeed.ToString(CultureInfo.InvariantCulture)}, a playback multiplier)");
                            return null;
                        }
                    }
                    return new GaitStep { Gait = gait, Speed = speed };
                }

                case "face":
                    if (!Args(1, 1, "face player|none|<pointId>") || !NoAttrs()) return null;
                    return new FaceStep { Target = args[0].Text };

                case "look":
                    if (!Args(1, 1, "look player|none|<pointId>") || !NoAttrs()) return null;
                    return new LookStep { Target = args[0].Text };

                case "approach":
                {
                    if (!Args(1, 3, "approach player [distance] [run] [on_see=<taskId>]")) return null;
                    if (!TakeOnSee(attrs, "approach player [distance] [run] [on_see=<taskId>]", error, out string onSee) || !NoAttrs()) return null;
                    if (args[0].Text != TargetNames.Player) { error($"approach only supports 'player' for now (got '{args[0].Text}'); use goto for points"); return null; }
                    bool run = args.Count > 1 && args[args.Count - 1].Text == "run";
                    if (run) args.RemoveAt(args.Count - 1);
                    if (args.Count > 2) { error("too many arguments — usage: approach player [distance] [run]"); return null; }
                    float dist = -1f;   // omitted: the NPC's talk distance (P2)
                    if (args.Count == 2 && (!TryFloat(args[1].Text, out dist) || dist < 0)) { error($"bad distance '{args[1].Text}'"); return null; }
                    return new ApproachStep { Target = args[0].Text, Distance = dist, Run = run, OnSee = onSee };
                }

                case "say":
                {
                    string tone = TakeTone(attrs);
                    if (!NoAttrs()) return null;
                    var say = ParseSay(args, error, SayUsage);
                    return ApplyTone(say, tone, error) ? say : null;
                }

                case "appear":
                {
                    // appear behind player [meters]
                    if (!Args(2, 3, "appear behind player [meters]") || !NoAttrs()) return null;
                    if (args[0].Text != "behind" || args[1].Text != TargetNames.Player)
                    {
                        error("only 'appear behind player [meters]' is supported");
                        return null;
                    }
                    float dist = AppearStep.DefaultDistance;
                    if (args.Count == 3 && (!TryFloat(args[2].Text, out dist) || dist < 0.3f)) { error($"bad distance '{args[2].Text}' (at least 0.3)"); return null; }
                    return new AppearStep { Distance = dist };
                }

                case "clock":
                {
                    const string usage = "clock jump <hour> [blendSeconds]  |  clock flow [minutesPerSecond] [until=<hour>]  |  clock fixed";
                    if (args.Count == 0) { error("missing argument — usage: " + usage); return null; }
                    string mode = args[0].Text;
                    if (mode == "jump")
                    {
                        float blend = ClockStep.DefaultBlend;
                        if (args.Count < 2 || args.Count > 3) { error("usage: clock jump <hour> [blendSeconds]"); return null; }
                        if (!TryHour(args[1].Text, out float hour)) { error($"bad hour '{args[1].Text}' (0-24)"); return null; }
                        if (args.Count == 3 && (!TryFloat(args[2].Text, out blend) || blend < 0)) { error($"bad blend seconds '{args[2].Text}'"); return null; }
                        foreach (var kv in attrs)
                        {
                            if ((kv.Key == "blend" || kv.Key == "blendSeconds") && TryFloat(kv.Value, out float b) && b >= 0) blend = b;
                            else { error($"unknown option '{kv.Key}={kv.Value}' (blend=seconds)"); return null; }
                        }
                        return new ClockStep { Mode = ClockStep.Kind.Jump, Hour = hour, Blend = blend };
                    }
                    if (mode == "flow")
                    {
                        // R1: clock flow [minutesPerSecond] [until=<hour>]
                        float? until = null;
                        if (attrs.TryGetValue("until", out string untilText))
                        {
                            attrs.Remove("until");
                            if (!TryHour(untilText, out float u)) { error($"bad until= hour '{untilText}' (0-24)"); return null; }
                            until = u;
                        }
                        if (!NoAttrs()) return null;
                        if (args.Count > 2) { error("usage: clock flow [minutesPerSecond] [until=<hour>]"); return null; }
                        float mps = -1f;
                        if (args.Count == 2 && (!TryFloat(args[1].Text, out mps) || mps <= 0)) { error($"bad minutesPerSecond '{args[1].Text}'"); return null; }
                        return new ClockStep { Mode = ClockStep.Kind.Flow, MinutesPerSecond = mps, Until = until };
                    }
                    if (!NoAttrs()) return null;
                    if (mode == "fixed")
                    {
                        if (args.Count > 1) { error("usage: clock fixed"); return null; }
                        return new ClockStep { Mode = ClockStep.Kind.Fixed };
                    }
                    error($"unknown clock mode '{mode}' — usage: {usage}");
                    return null;
                }

                case "wait_hour":
                {
                    if (!Args(1, 1, "wait_hour <hour> [timeout=seconds]")) return null;
                    if (!TryHour(args[0].Text, out float hour)) { error($"bad hour '{args[0].Text}' (0-24)"); return null; }
                    var step = new WaitHourStep { Hour = hour };
                    foreach (var kv in attrs)
                    {
                        if (kv.Key == "timeout" && TryFloat(kv.Value, out float t) && t >= 0) step.Timeout = t;
                        else { error($"unknown option '{kv.Key}={kv.Value}' (timeout=seconds)"); return null; }
                    }
                    return step;
                }

                case "reward":
                {
                    if (!Args(2, 2, "reward <key> <number>") || !NoAttrs()) return null;
                    string key = args[0].Text;
                    if (!Blackboard.IsValidKey(key)) warn($"blackboard key '{key}' does not follow the naming rule (lowercase, digits, '_' or '.')");
                    if (!double.TryParse(args[1].Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double amount)) { error($"bad number '{args[1].Text}'"); return null; }
                    return new RewardStep { Key = key, Amount = amount };
                }

                case "wait":
                {
                    if (!Args(1, 1, "wait <seconds>") || !NoAttrs()) return null;
                    if (!TryFloat(args[0].Text, out float s) || s < 0) { error($"bad seconds '{args[0].Text}'"); return null; }
                    return new WaitStep { Seconds = s };
                }

                case "wait_player":
                {
                    bool must = args.Count > 1 && args[args.Count - 1].Text == "must" && !args[args.Count - 1].Quoted;   // S5
                    if (must) args.RemoveAt(args.Count - 1);
                    if (!Args(1, 1, "wait_player <distance> [timeout=s] [else=lineId] [nudges=n] [must]")) return null;
                    if (!TryFloat(args[0].Text, out float d) || d < 0) { error($"bad distance '{args[0].Text}'"); return null; }
                    var step = new WaitPlayerStep { Distance = d, Must = must };
                    return ReadNudgeAttrs(step, attrs, error) ? step : null;
                }

                case "wait_signal":
                {
                    // G: a bare "seen" after the pattern = a signal recorded before the step counts too
                    bool acceptSeen = false;
                    for (int i = args.Count - 1; i >= 1; i--)
                        if (args[i].Text == "seen" && !args[i].Quoted) { acceptSeen = true; args.RemoveAt(i); }
                    if (!Args(1, 1, "wait_signal <signal pattern>[|<pattern>...] [seen] [timeout=s] [else=lineId] [nudges=n]")) return null;
                    if (SignalPattern.Alternatives(args[0].Text).Length == 0) { error("wait_signal needs a signal pattern"); return null; }
                    var step = new WaitSignalStep { Pattern = args[0].Text, AcceptSeen = acceptSeen };
                    return ReadNudgeAttrs(step, attrs, error) ? step : null;
                }

                case "teach":
                {
                    // K-B: a teaching beat that skips itself (and its nudges) when the player already did it; see TeachStep.
                    const string usage = "teach intro=<lineId>[|<lineId>...] nudge=<lineId>[|...] wait=<signal>[&<signal>...] praise=<lineId> [timeout=s] [nudges=n] [must] [act=name:seconds] [all=<lineId>]";
                    bool must = false;
                    for (int i = args.Count - 1; i >= 0; i--)
                        if (args[i].Text == "must" && !args[i].Quoted) { must = true; args.RemoveAt(i); }
                    if (!Args(0, 0, usage)) return null;
                    var step = new TeachStep { Must = must };
                    foreach (var kv in attrs)
                    {
                        switch (kv.Key)
                        {
                            case "intro": step.Intro = TeachStep.SplitLines(kv.Value); break;
                            case "nudge": step.Nudge = TeachStep.SplitLines(kv.Value); break;
                            case "wait": step.Needs = TeachStep.SplitNeeds(kv.Value); break;
                            case "praise": step.Praise = kv.Value.Length > 0 ? kv.Value : null; break;
                            case "all": step.Group = kv.Value.Length > 0 ? kv.Value : null; break;
                            case "timeout":
                                if (TryFloat(kv.Value, out float t) && t >= 0) step.Timeout = t;
                                else { error($"bad timeout '{kv.Value}'"); return null; }
                                break;
                            case "nudges":
                                if (int.TryParse(kv.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= 0) step.MaxNudges = n;
                                else { error($"bad nudges '{kv.Value}'"); return null; }
                                break;
                            case "act":
                                if (!TeachStep.TryParseAct(kv.Value, out string actName, out float actSeconds)) { error($"bad act '{kv.Value}' (name:seconds)"); return null; }
                                step.ActName = actName;
                                step.ActSeconds = actSeconds;
                                break;
                            default:
                                error($"unknown option '{kv.Key}=' — usage: {usage}");
                                return null;
                        }
                    }
                    if (step.Needs.Length == 0) { error("teach needs wait=<signal> — usage: " + usage); return null; }
                    foreach (var need in step.Needs)
                        if (SignalPattern.Alternatives(need).Length == 0) { error("teach needs a signal pattern in wait="); return null; }
                    return step;
                }

                case "wait_until":
                {
                    // P0: the condition is free text (it may contain '==' or quotes); only trailing timeout= / else= / nudges= are options.
                    const string usage = "wait_until <condition> [timeout=s] [else=lineId] [nudges=n]";
                    string condText = SplitTrailingOptions(rest, NudgeOptions, out var options);
                    if (condText.Length == 0) { error("missing condition — usage: " + usage); return null; }
                    if (!Condition.TryParse(condText, out var cond, out var condError)) { error(condError); return null; }
                    var step = new WaitUntilStep { Condition = cond };
                    return ReadNudgeAttrs(step, options, error) ? step : null;
                }

                case "pose":
                {
                    // B2: pose sit|lie|stand [at=<pointId>]
                    const string usage = "pose sit|lie|stand [at=<pointId>]";
                    if (!Args(1, 1, usage)) return null;
                    NpcPose pose;
                    switch (args[0].Text)
                    {
                        case "sit": pose = NpcPose.Sit; break;
                        case "lie": pose = NpcPose.Lie; break;
                        case "stand": pose = NpcPose.Stand; break;
                        default: error($"pose sit|lie|stand (got '{args[0].Text}')"); return null;
                    }
                    var step = new PoseStep { Pose = pose };
                    foreach (var kv in attrs)
                    {
                        if (kv.Key == "at" && kv.Value.Length > 0 && pose != NpcPose.Stand) step.PointId = kv.Value;
                        else if (kv.Key == "at" && pose == NpcPose.Stand) { error("pose stand has no at= (she stands up where she is)"); return null; }
                        else { error($"bad option '{kv.Key}={kv.Value}' — usage: {usage}"); return null; }
                    }
                    return step;
                }

                case "hold":
                {
                    // B2: hold <propPrefabOrId> [hand=right|left]
                    const string usage = "hold <propPrefabOrId> [hand=right|left]";
                    if (!Args(1, 1, usage)) return null;
                    var step = new HoldStep { Prop = args[0].Text };
                    foreach (var kv in attrs)
                    {
                        if (kv.Key == "hand" && TryHand(kv.Value, out var hand)) step.Hand = hand;
                        else { error($"bad option '{kv.Key}={kv.Value}' — usage: {usage}"); return null; }
                    }
                    return step;
                }

                case "release":
                {
                    // B2: release [hand=right|left|both]
                    const string usage = "release [hand=right|left|both]";
                    if (!Args(0, 0, usage)) return null;
                    var step = new ReleaseStep();
                    foreach (var kv in attrs)
                    {
                        if (kv.Key == "hand" && kv.Value == "both") step.Hand = null;
                        else if (kv.Key == "hand" && TryHand(kv.Value, out var hand)) step.Hand = hand;
                        else { error($"bad option '{kv.Key}={kv.Value}' — usage: {usage}"); return null; }
                    }
                    return step;
                }

                case "receive":
                {
                    // B2: receive <itemId> [timeout] [elseLine] [hand=right|left] [timeout=s] [else=lineId] [nudges=n] [must]
                    const string usage = "receive <itemId> [hand=right|left] [timeout=s] [else=lineId] [nudges=n] [must]";
                    var step = new ReceiveStep();
                    var rest2 = new List<Token>();
                    foreach (var a in args)
                        if (a.Text == "must" && !a.Quoted) step.Must = true;
                        else rest2.Add(a);
                    if (rest2.Count < 1 || rest2.Count > 3) { error((rest2.Count < 1 ? "missing argument" : "too many arguments") + " — usage: " + usage); return null; }
                    step.ItemId = rest2[0].Text;
                    if (!Blackboard.IsValidKey(step.ItemId)) warn($"item id '{step.ItemId}' should be lowercase with '_' (it becomes gift:{step.ItemId} and held.{step.ItemId})");
                    if (rest2.Count >= 2)
                    {
                        if (attrs.ContainsKey("timeout")) { error("timeout given twice"); return null; }
                        attrs["timeout"] = rest2[1].Text;
                    }
                    if (rest2.Count == 3)
                    {
                        if (attrs.ContainsKey("else")) { error("else given twice"); return null; }
                        attrs["else"] = rest2[2].Text;
                    }
                    if (attrs.TryGetValue("hand", out var handText))
                    {
                        if (!TryHand(handText, out var hand)) { error($"bad hand '{handText}' (right|left)"); return null; }
                        step.Hand = hand;
                        attrs.Remove("hand");
                    }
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

                case "chase":
                {
                    // D3-B: chase start cause=Tea|Chase1 [from=seen|<pointId>]  /  chase stop
                    const string usage = "chase start cause=Tea|Chase1 [from=seen|<pointId>]  or  chase stop";
                    if (!Args(1, 1, usage)) return null;
                    if (args[0].Text == "stop") return NoAttrs() ? new ChaseStep { Begin = false } : null;
                    if (args[0].Text != "start") { error($"chase start|stop (got '{args[0].Text}') — usage: {usage}"); return null; }
                    var chase = new ChaseStep { Begin = true };
                    if (!attrs.TryGetValue("cause", out string cause)) { error("chase start needs cause=Tea|Chase1 — usage: " + usage); return null; }
                    attrs.Remove("cause");
                    if (string.Equals(cause, "tea", StringComparison.OrdinalIgnoreCase)) chase.Cause = FarmSide.Story.Identity.DeathCause.Tea;
                    else if (string.Equals(cause, "chase1", StringComparison.OrdinalIgnoreCase)) chase.Cause = FarmSide.Story.Identity.DeathCause.Chase1;
                    else { error($"bad cause '{cause}' (Tea or Chase1) — usage: {usage}"); return null; }
                    if (attrs.TryGetValue("from", out string from))
                    {
                        attrs.Remove("from");
                        if (string.IsNullOrWhiteSpace(from)) { error("from= needs 'seen' or a point id — usage: " + usage); return null; }
                        chase.From = from;
                    }
                    return NoAttrs() ? chase : null;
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

        // ------------------------------------------------------------------ P1-b: on_see=

        /// <summary>Removes on_see=&lt;taskId&gt; from attrs (false = bad value, error reported).</summary>
        static bool TakeOnSee(Dictionary<string, string> attrs, string usage, Action<string> error, out string taskId)
        {
            taskId = null;
            if (!attrs.TryGetValue("on_see", out string value)) return true;
            attrs.Remove("on_see");
            if (string.IsNullOrEmpty(value) || !IsIdentifier(value))
            {
                error($"on_see= needs a task id (got '{value}') — usage: {usage}");
                return false;
            }
            taskId = value;
            return true;
        }

        // ------------------------------------------------------------------ P0: lead

        const string LeadUsage = "lead <pointId> [near=3] [wait=5] [back=12] [chat=<lineId prefix | id,id,...>] " +
                                 "[require=\"<condition>\"] [else=lineId] [missing=lineId] [catchup=lineId] [run] [via] [timeout=s]";

        static Step ParseLead(List<Token> args, Dictionary<string, string> attrs, Action<string> error)
        {
            if (args.Count < 1 || args.Count > 3 || args[0].Quoted) { error("usage: " + LeadUsage); return null; }
            var step = new LeadStep { PointId = args[0].Text };
            // R1: "via" = a waypoint she walks through without stopping; "run" as before (either order, each once).
            for (int i = 1; i < args.Count; i++)
            {
                string flag = args[i].Quoted ? null : args[i].Text;
                if (flag == "run" && !step.Run) step.Run = true;
                else if (flag == "via" && !step.Via) step.Via = true;
                else { error($"unexpected '{args[i].Text}' — usage: {LeadUsage}"); return null; }
            }
            bool ok = true;
            foreach (var kv in attrs)
            {
                switch (kv.Key)
                {
                    case "near":
                    case "wait":
                    case "back":
                        if (!TryFloat(kv.Value, out float meters) || meters <= 0f) { error($"bad {kv.Key}= '{kv.Value}' (metres > 0)"); ok = false; break; }
                        if (kv.Key == "near") step.Near = meters;
                        else if (kv.Key == "wait") step.Wait = meters;
                        else step.Back = meters;
                        break;
                    case "chat":
                        if (string.IsNullOrEmpty(kv.Value)) { error("chat= needs a line id prefix or a list id,id,..."); ok = false; break; }
                        if (kv.Value.IndexOf(',') >= 0)
                        {
                            step.ChatIds = new List<string>();
                            foreach (var part in kv.Value.Split(','))
                            {
                                string id = part.Trim();
                                if (id.Length == 0) continue;
                                if (!LineTable.IsValidId(id)) { error($"bad line id '{id}' in chat="); ok = false; continue; }
                                step.ChatIds.Add(id);
                            }
                        }
                        else if (!LineTable.IsValidId(kv.Value)) { error($"bad chat= prefix '{kv.Value}' (letters, digits and '_')"); ok = false; }
                        else step.ChatPrefix = kv.Value;
                        break;
                    case "require":
                        if (!Condition.TryParse(kv.Value, out var cond, out var condError)) { error("require=: " + condError); ok = false; }
                        else step.Require = cond;
                        break;
                    case "timeout":
                        // R2-P1: give up on a player who does not follow (lead.gave_up)
                        if (!TryFloat(kv.Value, out float giveUp) || giveUp < 1f) { error($"bad timeout= '{kv.Value}' (seconds >= 1)"); ok = false; break; }
                        step.Timeout = giveUp;
                        break;
                    case "else":
                    case "catchup":
                    case "missing":
                        if (!LineTable.IsValidId(kv.Value)) { error($"bad line id '{kv.Value}' in {kv.Key}="); ok = false; break; }
                        if (kv.Key == "else") step.ElseLine = kv.Value;
                        else if (kv.Key == "catchup") step.CatchUpLine = kv.Value;
                        else step.MissingLine = kv.Value;
                        break;
                    default:
                        error($"unknown option '{kv.Key}=' — usage: {LeadUsage}");
                        ok = false;
                        break;
                }
            }
            if (ok && !(step.Near <= step.Wait && step.Wait < step.Back))
            {
                error($"lead needs near <= wait < back (got near={step.Near.ToString(CultureInfo.InvariantCulture)} wait={step.Wait.ToString(CultureInfo.InvariantCulture)} back={step.Back.ToString(CultureInfo.InvariantCulture)})");
                ok = false;
            }
            return ok ? step : null;
        }

        // ------------------------------------------------------------------ R1: free_time

        const string FreeTimeUsage = "free_time <id> from=<hour> to=<hour> at=<pointId> act=<activity> [pose=sit|lie] " +
                                     "[on_contact=<taskId>] [on_timeout=<taskId>] [via=<pointId>] [contact=2.5] [seen=1] [no_contact_in=<zoneId>] [contact_on=<signal>] [contact_from=<hour>] [blend=3] [outfit=<key>]";

        static Step ParseFreeTime(List<Token> args, Dictionary<string, string> attrs, Action<string> error)
        {
            if (args.Count != 1 || args[0].Quoted || !IsIdentifier(args[0].Text)) { error("usage: " + FreeTimeUsage); return null; }
            var step = new FreeTimeStep { Id = args[0].Text };
            bool ok = true, hasFrom = false, hasTo = false;
            foreach (var kv in attrs)
            {
                switch (kv.Key)
                {
                    case "from":
                    case "to":
                        if (!TryHour(kv.Value, out float h)) { error($"bad {kv.Key}= hour '{kv.Value}' (0-24)"); ok = false; break; }
                        if (kv.Key == "from") { step.From = h; hasFrom = true; }
                        else { step.To = h; hasTo = true; }
                        break;
                    case "via":
                        if (string.IsNullOrEmpty(kv.Value)) { error($"via= needs a point id — usage: {FreeTimeUsage}"); ok = false; break; }
                        step.Via = kv.Value;
                        break;
                    case "at":
                    case "act":
                        if (string.IsNullOrEmpty(kv.Value)) { error($"{kv.Key}= needs a value — usage: {FreeTimeUsage}"); ok = false; break; }
                        if (kv.Key == "at") step.At = kv.Value;
                        else step.Activity = kv.Value;
                        break;
                    case "pose":
                        if (kv.Value == "sit") step.Pose = NpcPose.Sit;
                        else if (kv.Value == "lie") step.Pose = NpcPose.Lie;
                        else { error($"pose= sit|lie (got '{kv.Value}')"); ok = false; }
                        break;
                    case "on_contact":
                    case "on_timeout":
                        if (!IsIdentifier(kv.Value)) { error($"{kv.Key}= needs a task id (got '{kv.Value}')"); ok = false; break; }
                        if (kv.Key == "on_contact") step.OnContact = kv.Value;
                        else step.OnTimeout = kv.Value;
                        break;
                    case "contact":
                    case "seen":
                    case "blend":
                        if (!TryFloat(kv.Value, out float f) || f < 0f || (kv.Key == "contact" && f <= 0f)) { error($"bad {kv.Key}= '{kv.Value}'"); ok = false; break; }
                        if (kv.Key == "contact") step.ContactDistance = f;
                        else if (kv.Key == "seen") step.SeenSeconds = f;
                        else step.Blend = f;
                        break;
                    case "contact_on":
                        if (SignalPattern.Alternatives(kv.Value).Length == 0) { error("contact_on= needs a signal pattern"); ok = false; break; }
                        step.ContactOn = kv.Value;
                        break;
                    case "contact_from":
                        if (!TryHour(kv.Value, out float contactFrom)) { error($"bad contact_from= hour '{kv.Value}' (0-24)"); ok = false; break; }
                        step.ContactFrom = contactFrom;
                        break;
                    case "no_contact_in":
                        if (!Blackboard.IsValidKey(kv.Value)) { error($"bad zone id '{kv.Value}' in no_contact_in="); ok = false; break; }
                        step.NoContactZone = kv.Value;
                        break;
                    case "outfit":
                        // O2: asked for when she arrives at her spot (non-blocking)
                        if (!OutfitKeys.IsKnown(kv.Value)) { error($"unknown outfit '{kv.Value}' in outfit= ({string.Join(" / ", OutfitKeys.All)})"); ok = false; break; }
                        step.OutfitKey = kv.Value;
                        break;
                    default:
                        error($"unknown option '{kv.Key}=' — usage: {FreeTimeUsage}");
                        ok = false;
                        break;
                }
            }
            if (ok && (!hasFrom || !hasTo || step.At == null || step.Activity == null))
            {
                error("free_time needs from=, to=, at= and act= — usage: " + FreeTimeUsage);
                ok = false;
            }
            if (ok && StoryClock.Forward(step.From, step.To) < 1f / 60f)
            {
                error($"free_time '{step.Id}': to= must be later than from=");
                ok = false;
            }
            return ok ? step : null;
        }

        // ------------------------------------------------------------------ P0: options at the end of free text

        static readonly string[] NudgeOptions = { "timeout", "else", "nudges" };

        /// <summary>
        /// P0: split "a == 1 and b timeout=30 else=L_x" into the leading text and trailing key=value options whose key
        /// is in <paramref name="keys"/>. Quotes are respected; options must come last.
        /// </summary>
        static string SplitTrailingOptions(string text, string[] keys, out Dictionary<string, string> options)
        {
            options = new Dictionary<string, string>(StringComparer.Ordinal);
            text = text ?? "";
            var starts = new List<int>();
            var words = new List<string>();
            int i = 0;
            while (i < text.Length)
            {
                if (char.IsWhiteSpace(text[i])) { i++; continue; }
                int start = i;
                bool quoted = false;
                while (i < text.Length && (quoted || !char.IsWhiteSpace(text[i])))
                {
                    if (text[i] == '\\' && quoted && i + 1 < text.Length) { i += 2; continue; }
                    if (text[i] == '"') quoted = !quoted;
                    i++;
                }
                starts.Add(start);
                words.Add(text.Substring(start, i - start));
            }
            int cut = text.Length;
            for (int w = words.Count - 1; w >= 0; w--)
            {
                string word = words[w];
                int eq = word.IndexOf('=');
                if (eq <= 0 || eq + 1 < word.Length && word[eq + 1] == '=') break;
                string key = word.Substring(0, eq);
                if (Array.IndexOf(keys, key) < 0 || options.ContainsKey(key)) break;
                string value = word.Substring(eq + 1);
                if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"') value = value.Substring(1, value.Length - 2);
                options[key] = value;
                cut = starts[w];
            }
            return text.Substring(0, cut).Trim();
        }

        // ------------------------------------------------------------------ P3a/P3b: say, inline lines

        const string SayUsage = "say <lineId> [\"text\"] [nowait] [tone=\"...\"]  or  say \"text\" [nowait] [tone=\"...\"]";

        /// <summary>P0: removes and returns the tone= option (null when absent).</summary>
        static string TakeTone(Dictionary<string, string> attrs)
        {
            if (!attrs.TryGetValue("tone", out string tone)) return null;
            attrs.Remove("tone");
            return tone;
        }

        /// <summary>P0: tone="..." belongs to a line defined here (inline text); an empty tone is an error.</summary>
        static bool ApplyTone(SayStep say, string tone, Action<string> error)
        {
            if (say == null) return false;
            if (tone == null) return true;
            tone = tone.Trim();
            if (tone.Length == 0) { error("tone= is empty (write tone=\"softly\" or leave it out)"); return false; }
            if (say.InlineText == null)
            {
                error($"tone= needs the line text here (say {say.LineId} \"...\" tone=\"...\"); for lines.csv rows use its tone column");
                return false;
            }
            if (tone.IndexOf('[') >= 0 || tone.IndexOf(']') >= 0) { error("tone= must not contain '[' or ']' (it becomes the [tone] prompt)"); return false; }
            say.Tone = tone;
            return true;
        }

        /// <summary>
        /// say &lt;lineId&gt; [nowait] | say &lt;lineId&gt; "text" [nowait] (inline) | say "text" [nowait] (draft).
        /// Also the argument form of intro / praise / fail_soft.
        /// </summary>
        static SayStep ParseSay(List<Token> args, Action<string> error, string usage)
        {
            if (args.Count < 1 || args.Count > 3)
            {
                error($"{(args.Count < 1 ? "missing argument" : "too many arguments")} — usage: {usage}");
                return null;
            }
            var step = new SayStep();
            int i;
            if (args[0].Quoted)
            {
                step.InlineText = args[0].Text;
                step.Draft = true;
                i = 1;
            }
            else
            {
                step.LineId = args[0].Text;
                i = 1;
                if (i < args.Count && args[i].Quoted)
                {
                    step.InlineText = args[i].Text;
                    i++;
                    if (!LineTable.IsValidId(step.LineId))
                    {
                        error($"bad line id '{step.LineId}' (letters, digits and '_', starting with a letter or '_'; it is also the voice file name)");
                        return null;
                    }
                }
            }
            for (; i < args.Count; i++)
            {
                if (args[i].Text == "nowait" && !args[i].Quoted) step.NoWait = true;
                else { error($"unexpected '{args[i].Text}' — usage: {usage}"); return null; }
            }
            if (step.InlineText != null && step.InlineText.Trim().Length == 0) { error("inline line text is empty"); return null; }
            return step;
        }

        /// <summary>Record the inline line of a say step (and give drafts their generated id).</summary>
        static void RegisterSay(SayStep say, string file, int line, string taskId, ParseResult result, Action<string> warn, Func<int> nextDraft)
        {
            if (say == null || say.InlineText == null) return;
            if (say.Draft)
            {
                say.LineId = DraftId(file, taskId, nextDraft());
                warn($"draft line without a stable id (auto id '{say.LineId}'), it cannot be voiced " +
                     "(草稿台词无稳定 id，不能配音); write say L_<id> \"...\"");
            }
            AddInline(result, say.LineId, say.InlineText, file, line, say.Draft, say.Tone);
        }

        /// <summary>P3b: line &lt;lineId&gt; "text" — defines an inline line without playing it (for else= / hint= references).</summary>
        static void ParseLineDef(List<Token> tokens, string file, int line, ParseResult result, Action<string> error)
        {
            const string usage = "line <lineId> \"text\" [tone=\"...\"] (defines a line without playing it)";
            string tone = null;
            if (tokens.Count == 4 && tokens[3].AttrKey == "tone")
            {
                tone = tokens[3].AttrValue.Trim();
                tokens = tokens.GetRange(0, 3);
                if (tone.Length == 0 || tone.IndexOf('[') >= 0 || tone.IndexOf(']') >= 0) { error("tone= must be a non-empty text without '[' or ']'"); return; }
            }
            if (tokens.Count != 3 || tokens[1].Quoted || tokens[1].AttrKey != null || !tokens[2].Quoted) { error("usage: " + usage); return; }
            string id = tokens[1].Text;
            if (!LineTable.IsValidId(id)) { error($"bad line id '{id}' (letters, digits and '_', starting with a letter or '_')"); return; }
            if (tokens[2].Text.Trim().Length == 0) { error("inline line text is empty"); return; }
            AddInline(result, id, tokens[2].Text, file, line, false, tone);
        }

        static void AddInline(ParseResult result, string id, string text, string file, int line, bool draft, string tone = null, string speaker = null)
        {
            result.InlineLines.Add(new LineEntry
            {
                Id = id,
                Speaker = speaker ?? LineTable.DefaultSpeaker,
                Text = text,
                Audio = "",
                Note = draft ? "draft" : "inline",
                File = file,
                Line = line,
                Inline = true,
                Draft = draft,
                Tone = tone ?? "",
            });
        }

        // ------------------------------------------------------------------ P3b: lesson

        static readonly HashSet<string> LessonDirectives = new HashSet<string>(StringComparer.Ordinal)
        {
            "intro", "demo", "stay_near", "expect", "on_wrong", "praise", "fail_soft",
        };

        /// <summary>Collects the parts of a "lesson ... end" block; <see cref="AssembleLesson"/> compiles them into task steps.</summary>
        sealed class LessonBuilder
        {
            public string Id;
            public int Line;
            /// <summary>Steps before the expect line (intro, demo and ordinary steps).</summary>
            public readonly List<Step> Pre = new List<Step>();
            /// <summary>Ordinary steps written after the expect line (run after the praise / fail_soft branch).</summary>
            public readonly List<Step> Post = new List<Step>();
            public LessonExpectStep Expect;
            public SayStep Praise, FailSoft;
            public bool HasDemo;
            public string DemoActivity, DemoPoint;
            public float DemoSeconds;
            public int DemoLine;
            public float StayNear = -1f;
            public readonly List<WrongRule> Wrongs = new List<WrongRule>();

            /// <summary>Where an ordinary step goes: before expect -> Pre, after -> Post.</summary>
            public List<Step> Current => Expect == null ? Pre : Post;
        }

        static StoryTask ParseLessonHeader(string code, string file, int line, ParseResult result, Action<string> error, out LessonBuilder lesson)
        {
            var task = ParseTaskHeader(code, file, line, error);
            task.IsLesson = true;
            task.Once = true;   // a lesson is taught once; lesson.<id>.done also guards the 'when'
            lesson = new LessonBuilder { Id = task.Id, Line = line };
            if (!Blackboard.IsValidKey("lesson." + task.Id))
                error($"lesson id '{task.Id}' must be lowercase letters, digits, '_' and '.' (it becomes the key lesson.{task.Id}.done)");

            void Declare(string key, StoryValue value) =>
                result.Vars.Add(new VarDecl { Key = key, Default = value, File = file, Line = line });
            Declare(LessonKeys.Done(task.Id), StoryValue.From(false));
            Declare(LessonKeys.Hints(task.Id), StoryValue.From(0));
            Declare(LessonKeys.Wrong(task.Id), StoryValue.From(0));
            Declare(LessonKeys.Seconds(task.Id), StoryValue.From(0.0));
            Declare(LessonKeys.Helped(task.Id), StoryValue.From(false));
            return task;
        }

        static void Stamp(Step step, string file, int line, string source, List<Step> into)
        {
            step.File = file;
            step.Line = line;
            step.Source = source;
            if (into != null) into.Add(step);
        }

        static void SplitArgs(List<Token> tokens, Action<string> error, out List<Token> args, out Dictionary<string, string> attrs)
        {
            args = new List<Token>();
            attrs = new Dictionary<string, string>(StringComparer.Ordinal);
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
        }

        static void ParseLessonDirective(string keyword, List<Token> tokens, LessonBuilder lb, string file, int line, string code,
            ParseResult result, Action<string> error, Action<string> warn, Func<int> nextDraft)
        {
            SplitArgs(tokens, error, out var args, out var attrs);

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

            bool BeforeExpect()
            {
                if (lb.Expect == null) return true;
                error($"'{keyword}' must come before 'expect'");
                return false;
            }

            switch (keyword)
            {
                case "intro":
                {
                    string tone = TakeTone(attrs);
                    if (!BeforeExpect() || !NoAttrs()) return;
                    var say = ParseSay(args, error, "intro <lineId> [\"text\"] [tone=\"...\"]");
                    if (!ApplyTone(say, tone, error)) return;
                    Stamp(say, file, line, code, lb.Pre);
                    RegisterSay(say, file, line, lb.Id, result, warn, nextDraft);
                    return;
                }

                case "demo":
                {
                    if (!BeforeExpect() || !Args(3, 3, "demo <activity> <pointId> <seconds>") || !NoAttrs()) return;
                    if (!TryFloat(args[2].Text, out float seconds) || seconds < 0) { error($"bad seconds '{args[2].Text}'"); return; }
                    if (lb.HasDemo) { error("a lesson has one 'demo'"); return; }
                    lb.HasDemo = true;
                    lb.DemoActivity = args[0].Text;
                    lb.DemoPoint = args[1].Text;
                    lb.DemoSeconds = seconds;
                    lb.DemoLine = line;
                    Stamp(new GotoStep { PointId = lb.DemoPoint }, file, line, $"goto {lb.DemoPoint}  [demo]", lb.Pre);
                    Stamp(new ActStep { Activity = lb.DemoActivity, Seconds = seconds }, file, line, $"act {lb.DemoActivity} {seconds.ToString("0.##", CultureInfo.InvariantCulture)}  [demo]", lb.Pre);
                    return;
                }

                case "stay_near":
                {
                    if (!Args(2, 2, "stay_near player <meters>") || !NoAttrs()) return;
                    if (args[0].Text != TargetNames.Player) { error($"stay_near only supports 'player' (got '{args[0].Text}')"); return; }
                    if (!TryFloat(args[1].Text, out float meters) || meters < 1f) { error($"bad distance '{args[1].Text}' (at least 1 m)"); return; }
                    lb.StayNear = meters;
                    return;
                }

                case "expect":
                {
                    if (!Args(1, 2, "expect <signal> [timeout=seconds] [hint=lineId [\"text\"]] [max_hints=n]")) return;
                    if (lb.Expect != null) { error("a lesson has one 'expect'"); return; }
                    var step = new LessonExpectStep { LessonId = lb.Id, Pattern = args[0].Text };
                    bool ok = true;
                    foreach (var kv in attrs)
                    {
                        switch (kv.Key)
                        {
                            case "timeout":
                                if (TryFloat(kv.Value, out float t) && t >= 0) step.Timeout = t;
                                else { error($"bad timeout '{kv.Value}'"); ok = false; }
                                break;
                            case "hint":
                                if (string.IsNullOrEmpty(kv.Value)) { error("hint= needs a line id"); ok = false; }
                                else step.HintLine = kv.Value;
                                break;
                            case "max_hints":
                                if (int.TryParse(kv.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= 0) step.MaxHints = n;
                                else { error($"bad max_hints '{kv.Value}'"); ok = false; }
                                break;
                            default:
                                error($"unknown option '{kv.Key}=' (timeout=, hint=, max_hints=)");
                                ok = false;
                                break;
                        }
                    }
                    if (args.Count == 2)
                    {
                        if (!args[1].Quoted || step.HintLine == null) { error("expect <signal> hint=<lineId> \"hint text\": the quoted text defines the hint line"); ok = false; }
                        else if (!LineTable.IsValidId(step.HintLine)) { error($"bad line id '{step.HintLine}'"); ok = false; }
                        else AddInline(result, step.HintLine, args[1].Text, file, line, false);
                    }
                    // Keep the lesson well formed even after an error, so one run reports every problem.
                    Stamp(step, file, line, code, null);
                    lb.Expect = step;
                    return;
                }

                case "on_wrong":
                {
                    if (!Args(1, 2, "on_wrong <signal> say=<lineId> [\"text\"]")) return;
                    attrs.TryGetValue("say", out string lineId);
                    foreach (var k in attrs.Keys) if (k != "say") { error($"unknown option '{k}=' (say=)"); return; }
                    if (string.IsNullOrEmpty(lineId)) { error("on_wrong needs say=<lineId>"); return; }
                    if (args.Count == 2)
                    {
                        if (!args[1].Quoted) { error("on_wrong <signal> say=<lineId> \"text\": the second argument must be quoted text"); return; }
                        if (!LineTable.IsValidId(lineId)) { error($"bad line id '{lineId}'"); return; }
                        AddInline(result, lineId, args[1].Text, file, line, false);
                    }
                    lb.Wrongs.Add(new WrongRule { Pattern = args[0].Text, LineId = lineId, Line = line });
                    return;
                }

                case "praise":
                case "fail_soft":
                {
                    string tone = TakeTone(attrs);
                    if (!NoAttrs()) return;
                    var say = ParseSay(args, error, keyword + " <lineId> [\"text\"] [tone=\"...\"]");
                    if (!ApplyTone(say, tone, error)) return;
                    Stamp(say, file, line, code, null);
                    RegisterSay(say, file, line, lb.Id, result, warn, nextDraft);
                    if (keyword == "praise") lb.Praise = say;
                    else lb.FailSoft = say;
                    return;
                }
            }
        }

        /// <summary>
        /// Compile a lesson into an ordinary task:
        ///   LessonBegin, intro / demo / other steps, expect, [if helped: fail_soft + demo again | else: praise],
        ///   steps written after expect, LessonDone (lesson.&lt;id&gt;.done, emit lesson_done:&lt;id&gt;).
        /// </summary>
        static void AssembleLesson(StoryTask task, LessonBuilder lb, string file, ParseResult result)
        {
            if (lb.Expect == null)
            {
                result.Errors.Add(new StoryError(file, lb.Line, $"lesson '{lb.Id}' needs an 'expect <signal>' line"));
                return;
            }
            var steps = task.Steps;
            lb.Expect.StayNear = lb.StayNear;
            lb.Expect.Wrongs.AddRange(lb.Wrongs);

            Stamp(new LessonBeginStep { LessonId = lb.Id }, file, lb.Line, "lesson " + lb.Id, steps);
            steps.AddRange(lb.Pre);
            steps.Add(lb.Expect);

            var helped = new List<Step>();
            if (lb.FailSoft != null) helped.Add(lb.FailSoft);
            if (lb.HasDemo)
            {
                string secs = lb.DemoSeconds.ToString("0.##", CultureInfo.InvariantCulture);
                Stamp(new GotoStep { PointId = lb.DemoPoint }, file, lb.DemoLine, $"goto {lb.DemoPoint}  [demo, fail_soft]", helped);
                Stamp(new ActStep { Activity = lb.DemoActivity, Seconds = lb.DemoSeconds }, file, lb.DemoLine,
                    $"act {lb.DemoActivity} {secs}  [demo, fail_soft]", helped);
            }
            var good = new List<Step>();
            if (lb.Praise != null) good.Add(lb.Praise);

            if (helped.Count > 0 || good.Count > 0)
            {
                if (!Condition.TryParse(LessonKeys.Helped(lb.Id), out var helpedCondition, out _)) helpedCondition = Condition.Parse("false");
                var branch = new IfStep { Condition = helpedCondition };
                Stamp(branch, file, lb.Line, "if " + LessonKeys.Helped(lb.Id) + "  [lesson]", steps);
                steps.AddRange(helped);
                var jump = new JumpStep();
                Stamp(jump, file, lb.Line, "else", steps);
                branch.ElseIndex = steps.Count;
                steps.AddRange(good);
                jump.Target = steps.Count;
            }

            steps.AddRange(lb.Post);
            Stamp(new LessonDoneStep { LessonId = lb.Id }, file, lb.Line, "lesson done " + lb.Id, steps);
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

        /// <summary>B2: hand=right|left.</summary>
        static bool TryHand(string s, out NpcHand hand)
        {
            hand = s == "left" ? NpcHand.Left : NpcHand.Right;
            return s == "left" || s == "right";
        }

        static bool TryFloat(string s, out float value) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        /// <summary>Hour 0-24 (24 = 0).</summary>
        static bool TryHour(string s, out float hour)
        {
            if (!TryFloat(s, out hour) || hour < 0f || hour > 24f) return false;
            if (hour >= 24f) hour = 0f;
            return true;
        }

        /// <summary>P3a: id of a draft line: draft_&lt;file&gt;_&lt;task&gt;_&lt;n&gt; (only [A-Za-z0-9_]).</summary>
        public static string DraftId(string fileName, string taskId, int index)
        {
            string file = fileName ?? "story";
            int slash = Math.Max(file.LastIndexOf('/'), file.LastIndexOf('\\'));
            if (slash >= 0) file = file.Substring(slash + 1);
            if (file.EndsWith(".story", StringComparison.OrdinalIgnoreCase)) file = file.Substring(0, file.Length - 6);
            return "draft_" + Sanitize(file) + "_" + Sanitize(taskId) + "_" + index.ToString(CultureInfo.InvariantCulture);
        }

        static string Sanitize(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "")
                sb.Append((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' ? c : '_');
            return sb.ToString();
        }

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
