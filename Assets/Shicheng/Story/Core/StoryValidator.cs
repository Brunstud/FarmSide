using System;
using System.Collections.Generic;

namespace FarmSide.Story
{
    /// <summary>
    /// Static checks over a loaded <see cref="StoryLibrary"/>:
    ///   errors   — parse errors, duplicate ids, unknown line ids, unknown NPCPoint ids, unknown call targets, call cycles
    ///   warnings — blackboard keys that are read but never set / added / declared with var,
    ///              missing audio clips, story tasks that would restart immediately, empty tasks
    /// </summary>
    public static class StoryValidator
    {
        /// <param name="pointIds">Known NPCPoint ids, or null to skip the point check.</param>
        /// <param name="audioExists">Returns true if a Resources audio path exists, or null to skip the check.</param>
        /// <param name="externalKeys">Keys written by code outside the scripts (P2 state mirrors etc.).</param>
        public static List<StoryError> Validate(StoryLibrary lib, ICollection<string> pointIds = null,
            Func<string, bool> audioExists = null, IEnumerable<string> externalKeys = null)
        {
            var issues = new List<StoryError>(lib.Issues);
            var refs = new StoryRefs();
            foreach (var task in lib.Tasks)
            {
                refs.Read(task.When, task.File, task.WhenLine > 0 ? task.WhenLine : task.Line);
                foreach (var step in task.Steps) step.CollectRefs(refs);

                if (task.Steps.Count == 0)
                    issues.Add(new StoryError(task.File, task.Line, $"task '{task.Id}' has no steps", StorySeverity.Warning));
                // O1
                foreach (var step in task.Steps)
                    if (step is Steps.OutfitStep outfit && !OutfitKeys.IsKnown(outfit.Key))
                        issues.Add(new StoryError(step.File, step.Line, $"unknown outfit '{outfit.Key}' ({string.Join(" / ", OutfitKeys.All)})"));
                // P0: lead chat=<prefix> must find lines.
                foreach (var step in task.Steps)
                    if (step is Steps.LeadStep lead && !string.IsNullOrEmpty(lead.ChatPrefix))
                    {
                        bool any = false;
                        foreach (var line in lib.Lines.All)
                            if (line.Id.StartsWith(lead.ChatPrefix, StringComparison.Ordinal)) { any = true; break; }
                        if (!any)
                            issues.Add(new StoryError(step.File, step.Line, $"lead chat={lead.ChatPrefix}: no line id starts with it (she will not chat)", StorySeverity.Warning));
                    }
                if (task.Priority == TaskPriority.Story && !task.Once && task.Cooldown <= 0)
                    issues.Add(new StoryError(task.File, task.Line,
                        $"story task '{task.Id}' has neither 'once' nor 'cooldown=': it restarts as soon as it ends while 'when' holds",
                        StorySeverity.Warning));
                if (task.Priority == TaskPriority.Reaction && !task.Once && task.Cooldown <= 0)
                    issues.Add(new StoryError(task.File, task.Line,
                        $"reaction '{task.Id}' has no 'cooldown=': it repeats as soon as it ends while its trigger holds",
                        StorySeverity.Warning));
                if (task.InterruptStory && task.Priority != TaskPriority.Reaction)
                    issues.Add(new StoryError(task.File, task.Line, "'interrupt=story' only has an effect on priority=reaction tasks", StorySeverity.Warning));
                if (task.OnSignal != null && task.Priority == TaskPriority.Routine)
                    issues.Add(new StoryError(task.File, task.Line, "'on=' has no effect on routine tasks (they come from schedule.csv)", StorySeverity.Warning));
                // D3-B: the chase owns her body until it ends; a body step right after chase start fights it for the body.
                for (int i = 0; i < task.Steps.Count; i++)
                {
                    if (!(task.Steps[i] is Steps.ChaseStep chase) || !chase.Begin) continue;
                    if (task.Priority == TaskPriority.Routine)
                        issues.Add(new StoryError(chase.File, chase.Line, "chase start in a routine task: start chases from story / reaction tasks", StorySeverity.Warning));
                    var next = i + 1 < task.Steps.Count ? task.Steps[i + 1] : null;
                    if (next != null && next.UsesBody && !(next is Steps.ChaseStep) && !next.IsControlFlow)
                        issues.Add(new StoryError(next.File, next.Line,
                            $"'{next.Source}' right after chase start moves her body while the chase owns it; wait first (wait_signal chase:end|chase:caught)",
                            StorySeverity.Warning));
                }
            }

            foreach (var r in refs.Lines)
                if (!lib.Lines.Contains(r.Id))
                    issues.Add(new StoryError(r.File, r.Line, $"unknown line id '{r.Id}' (not in the line table)"));

            if (pointIds != null)
                foreach (var r in refs.Points)
                    if (!pointIds.Contains(r.Id))
                        issues.Add(new StoryError(r.File, r.Line, $"unknown NPCPoint '{r.Id}' (not found in the open scenes)"));

            foreach (var r in refs.Calls)
                if (lib.Find(r.Id) == null)
                    issues.Add(new StoryError(r.File, r.Line, $"call to undefined task '{r.Id}'"));

            CheckCallCycles(lib, issues);
            CheckTeammateWaits(lib, refs, issues);

            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in refs.KeysWritten) known.Add(r.Id);
            foreach (var v in lib.Vars) known.Add(v.Key);
            foreach (var k in NpcKeys.All) known.Add(k);   // P2: mirrored NPC state, clock and activity
            if (externalKeys != null) foreach (var k in externalKeys) known.Add(k);
            var reported = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in refs.KeysRead)
                if (!known.Contains(r.Id) && !SignalMemory.IsKnownReadKey(r.Id) && reported.Add(r.Id + "@" + r.File + ":" + r.Line))
                    issues.Add(new StoryError(r.File, r.Line,
                        $"blackboard key '{r.Id}' is never set, added or declared (var); it reads as false / 0 / \"\"",
                        StorySeverity.Warning));

            foreach (var r in refs.KeysWritten)
                if (NpcKeys.IsOwned(r.Id) && !NpcKeys.IsScriptWritable(r.Id))
                    issues.Add(new StoryError(r.File, r.Line, $"'{r.Id}' is read-only (NPC state); the write is ignored", StorySeverity.Warning));
                else if (SignalMemory.IsSystemKey(r.Id))
                    issues.Add(new StoryError(r.File, r.Line, $"'{r.Id}' is read-only (recorded from signals by the system); the write is ignored", StorySeverity.Warning));
            foreach (var v in lib.Vars)
                if (SignalMemory.IsSystemKey(v.Key))
                    issues.Add(new StoryError(v.File, v.Line, $"'{v.Key}' is read-only (recorded from signals by the system); remove the var", StorySeverity.Warning));

            if (audioExists != null)
                foreach (var line in lib.Lines.All)
                    if (!string.IsNullOrEmpty(line.Audio) && !audioExists(line.Audio))
                        issues.Add(new StoryError(line.File, line.Line,
                            $"audio '{line.Audio}' for line '{line.Id}' not found under Resources (subtitles only)",
                            StorySeverity.Warning));

            // H Part 0: every line the player sees or hears is English; CJK text in a line is a regression (one warning per id).
            foreach (var line in lib.Lines.All)
                if (TtsScript.HasCjk(TtsScript.CleanText(line.Text)))
                    issues.Add(new StoryError(line.File, line.Line,
                        $"line '{line.Id}' contains Chinese / Japanese / Korean text; player-visible lines must be English (put the original in the note column)",
                        StorySeverity.Warning));

            // R2-P1: a flowing clock window whose talk is estimated to outlast until= (warning: the clock stops there).
            foreach (var est in TalkEstimate.All(lib))
            {
                if (est.PastUntil)
                    issues.Add(new StoryError(est.Flow.File, est.Flow.Line,
                        $"clock flow until={StoryClock.Format(est.UntilHour)}: the talk after it is estimated at {est} — it ends past until=, " +
                        "the clock stops there while the talk goes on", StorySeverity.Warning));
                // D3-A: at 3 game min/s the stargazing window (21:00 -> 23:59) is about 60 real seconds.
                if (est.TooLong)
                    issues.Add(new StoryError(est.Flow.File, est.Flow.Line,
                        $"clock flow until={StoryClock.Format(est.UntilHour)}: the talk is estimated at {est.Seconds:0} s, more than " +
                        $"{TalkEstimate.WarnSeconds:0} s — shorten the lines / pauses", StorySeverity.Warning));
            }

            return issues;
        }

        /// <summary>
        /// G: a wait_signal / on= for a name a teammate no longer raises (TeammateSignals.Retired), or for a signal whose owner
        /// is Yunfan / Zijian but that their code does not raise (TeammateSignals), would never end: warning.
        /// </summary>
        static void CheckTeammateWaits(StoryLibrary lib, StoryRefs refs, List<StoryError> issues)
        {
            var taskIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in lib.Tasks) taskIds.Add(t.Id);
            var uses = new List<(string Pattern, string File, int Line)>();
            foreach (var r in refs.SignalsWaited) uses.Add((r.Id, r.File, r.Line));
            foreach (var t in lib.Tasks)
                if (!string.IsNullOrEmpty(t.OnSignal)) uses.Add((t.OnSignal, t.File, t.Line));
            var reported = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (pattern, file, line) in uses)
                foreach (var alt in SignalPattern.Alternatives(pattern))
                {
                    string why = null;
                    if (TeammateSignals.IsRetired(alt)) why = "no teammate raises it any more";
                    else
                    {
                        string owner = SignalCatalog.SuggestOwner(alt, SignalUseKind.Wait, taskIds);
                        bool teammate = owner.StartsWith(TeammateSignals.Yunfan, StringComparison.Ordinal) || owner.StartsWith(TeammateSignals.Zijian, StringComparison.Ordinal);
                        if (teammate && !RaisedByTeammate(alt)) why = owner + " does not raise it (TeammateSignals)";
                    }
                    if (why != null && reported.Add(alt + "@" + file + ":" + line))
                        issues.Add(new StoryError(file, line, $"waits for '{alt}': {why} — the wait would never end", StorySeverity.Warning));
                }
        }

        static bool RaisedByTeammate(string pattern)
        {
            string example = SignalCatalog.Example(pattern);
            foreach (var row in TeammateSignals.All)
                foreach (var alt in SignalPattern.Alternatives(row.Pattern))
                    if (SignalPattern.Match(pattern, SignalCatalog.Example(alt)) || SignalPattern.Match(alt, example)) return true;
            return false;
        }

        static void CheckCallCycles(StoryLibrary lib, List<StoryError> issues)
        {
            // 0 = unvisited, 1 = on stack, 2 = done
            var state = new Dictionary<string, int>(StringComparer.Ordinal);
            var path = new List<string>();
            var reported = new HashSet<string>(StringComparer.Ordinal);

            void Visit(StoryTask t)
            {
                state[t.Id] = 1;
                path.Add(t.Id);
                foreach (var step in t.Steps)
                {
                    if (!(step is Steps.CallStep call)) continue;
                    var target = lib.Find(call.TaskId);
                    if (target == null) continue;
                    state.TryGetValue(target.Id, out int s);
                    if (s == 1)
                    {
                        int from = path.IndexOf(target.Id);
                        string cycle = string.Join(" -> ", path.GetRange(from, path.Count - from)) + " -> " + target.Id;
                        if (reported.Add(cycle))
                            issues.Add(new StoryError(call.File, call.Line, "recursive call: " + cycle));
                    }
                    else if (s == 0)
                    {
                        Visit(target);
                    }
                }
                path.RemoveAt(path.Count - 1);
                state[t.Id] = 2;
            }

            foreach (var t in lib.Tasks)
            {
                state.TryGetValue(t.Id, out int s);
                if (s == 0) Visit(t);
            }
        }

        public static int CountErrors(IEnumerable<StoryError> issues)
        {
            int n = 0;
            foreach (var e in issues) if (e.IsError) n++;
            return n;
        }
    }
}
