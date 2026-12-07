using System;
using System.Collections.Generic;
using System.Linq;
using FarmSide.Story.Steps;

namespace FarmSide.Story
{
    /// <summary>DSL references and physical interactions, attributed to the stage containing the task.</summary>
    public sealed class StageDependencies
    {
        public sealed class Use
        {
            public string Key, Task, File;
            public int Line, Order;
            public bool Hard, Header;
        }

        public readonly List<Use> Reads = new List<Use>();
        readonly List<Use> writes = new List<Use>();
        readonly HashSet<string> declared;
        readonly StageTimeline timeline;
        readonly StoryLibrary library;

        public StageDependencies(StageTimeline timeline, StoryLibrary library)
        {
            this.timeline = timeline;
            this.library = library;
            declared = new HashSet<string>(library.Vars.Select(v => v.Key));
            foreach (var task in library.Tasks) Scan(task);
        }

        public StoryStage Owner(StoryTask task)
        {
            var direct = timeline.Rows.FirstOrDefault(s => s.Task == task.Id);
            if (direct != null) return direct;
            int day = StoryNodeTime.DayOfFile(task.File);
            if (day == 1 || day == 2)
            {
                var rows = timeline.Rows.Where(s => s.Day == day);
                return rows.LastOrDefault(s => library.Find(s.Task)?.Line <= task.Line) ?? rows.FirstOrDefault();
            }
            if (task.Id == "d3_basement" || task.Id == "d3_old_key") return timeline.Find("d3_finale");
            if (task.File?.EndsWith("d3_main.story") == true) return timeline.Find("d3_gate");
            return null;
        }

        public IEnumerable<StoryTask> LaterHelpers(StoryStage stage) => library.Tasks.Where(task =>
            task.Priority != TaskPriority.Story && Owner(task) is StoryStage row && row.Order >= stage.Order);

        void Scan(StoryTask task)
        {
            int order = Owner(task)?.Order ?? -1; // shared reactions can read at any stage
            Use Ref(string key, int line, bool hard=false, bool header=false) =>
                new Use { Key=key, File=task.File, Task=task.Id, Order=order, Line=line, Hard=hard, Header=header };
            void RecordSignal(string signal, int line)
            {
                if (string.IsNullOrEmpty(signal)) return;
                string key = SignalMemory.SeenKeyPattern(signal);
                if (key != null) writes.Add(Ref(key,line));
                if (signal.StartsWith(SignalMemory.PickupPrefix))
                    writes.Add(Ref(SignalMemory.HeldKey(signal.Substring(SignalMemory.PickupPrefix.Length)),line));
            }
            if (task.When != null)
                foreach (var key in task.When.Keys) Reads.Add(Ref(key,task.Line,true,true));
            if (task.OnSignal != null)
                foreach (var signal in SignalPattern.Alternatives(task.OnSignal)) RecordSignal(signal,task.Line);
            foreach (var step in task.Steps)
            {
                var refs = new StoryRefs();
                step.CollectRefs(refs);
                bool hard = step is WaitUntilStep until && until.Timeout <= 0 ||
                    step is WaitSignalStep wait && wait.Timeout <= 0 ||
                    step is TeachStep teach && (teach.Must || teach.Timeout <= 0);
                foreach (var r in refs.KeysRead)
                {
                    Reads.Add(Ref(r.Id,step.Line,hard));
                    // An unbounded clue/hand-state wait establishes this record by real interaction.
                    if (hard && EventKey(r.Id)) writes.Add(Ref(r.Id,step.Line));
                }
                if (step is SetStep set) writes.Add(Ref(set.Key,step.Line));
                foreach (var s in refs.SignalsEmitted) RecordSignal(s.Id,step.Line);
                foreach (var s in refs.SignalsWaited)
                {
                    RecordSignal(s.Id,step.Line);
                    if (step is TeachStep || step is WaitSignalStep w && w.AcceptSeen)
                        Reads.Add(Ref(SignalMemory.SeenKeyPattern(s.Id),step.Line,hard));
                }
            }
            RecordSignal("task_done:"+task.Id,task.Line);
        }

        public static bool EventKey(string key) => key != null && (key.StartsWith("seen.") || key.StartsWith("held."));

        public IEnumerable<Use> From(StoryStage target)
        {
            var before = writes.Where(w => w.Order >= 0 && w.Order < target.Order).ToList();
            foreach (var read in Reads)
            {
                if (read.Key == null || read.Order >= 0 && read.Order < target.Order) continue;
                if (!EventKey(read.Key) && !declared.Contains(read.Key)) continue;
                if (before.Any(w => Matches(w.Key,read.Key))) yield return read;
            }
        }

        static bool Matches(string a,string b) => a != null &&
            (a == b || SignalPattern.Match(a,b) || SignalPattern.Match(b,a));

        public IEnumerable<string> Producers(StoryStage target,string key) =>
            writes.Where(w => w.Order >= 0 && w.Order < target.Order && Matches(w.Key,key)).Select(w => w.Task).Distinct();

        public IEnumerable<string> Assumptions(StoryStage stage) => From(stage)
            .Select(u => u.Key).Where(k => !SignalPattern.HasWildcard(k) && (EventKey(k) ||
                library.Vars.Any(v => v.Key == k && v.Default.Kind == StoryValueKind.Bool &&
                    (k.StartsWith("did.found_") || k == "did.sow_both" || k.StartsWith("d1.mirror_")))))
            .Distinct().OrderBy(k => k,StringComparer.Ordinal);
    }
}
