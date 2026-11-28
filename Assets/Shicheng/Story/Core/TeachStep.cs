using System;
using System.Collections.Generic;
using System.Globalization;

namespace FarmSide.Story.Steps
{
    /// <summary>
    /// K-B: one teaching beat that skips itself when the player already did the thing.
    ///   teach intro=L_a[|L_b...] nudge=L_c[|L_d...] wait=&lt;signal&gt;[&amp;&lt;signal&gt;...] praise=L_e [timeout=s] [nudges=n] [must]
    ///         [act=name:seconds] [all=L_f]
    /// Normal path: say the intro line(s), (act), wait for every <c>wait</c> signal (each may be "a|b" or have '*'), nudging with
    /// the nudge lines in order every <c>timeout</c> seconds (at most <c>nudges</c> times), then say the praise. After the last nudge
    /// the next timeout ends the step without praise, unless <c>must</c> (keep waiting quietly, like "receive ... must").
    /// Already done (the signals are in the permanent seen.* latch when the step starts): no intro, no act, no nudge, only the
    /// praise. When several following <c>teach</c> steps of the same block (same <c>all=</c> line) are already done too, the whole
    /// run gets that one short line instead of one praise each; those steps then pass at once.
    /// </summary>
    public sealed class TeachStep : Step, ISignalWait
    {
        public string[] Intro = new string[0];
        public string[] Nudge = new string[0];
        /// <summary>Every entry must have happened (an entry is a signal pattern, '|' = either).</summary>
        public string[] Needs = new string[0];
        public string Praise;
        /// <summary>Line for a run of already-done steps (null = each step praises on its own).</summary>
        public string Group;
        public float Timeout = DefaultTimeout;
        public int MaxNudges = 2;
        public bool Must;
        public string ActName;
        public float ActSeconds;

        public const float DefaultTimeout = 45f;

        public string WaitPattern => string.Join("|", Needs);

        public override bool WantsSignals => true;

        enum Phase { Intro, Act, Wait, Praise }

        sealed class Run
        {
            public Phase Phase;
            public string[] Queue = new string[0];
            public int Index;
            public int Got;               // bit i = Needs[i] arrived while this step was running
            public double ActStart;
            public bool ActRunning;
        }

        /// <summary>True when every wait signal is already in the seen.* latch (also checks 'a|b' alternatives and renamed signals).</summary>
        public bool IsDone(Blackboard board) => AllSeen(board, 0);

        bool AllSeen(Blackboard board, int got)
        {
            for (int i = 0; i < Needs.Length; i++)
                if ((got & (1 << i)) == 0 && !SignalMemory.AnySeen(board, Needs[i], out _)) return false;
            return true;
        }

        public override StepStatus Enter(StepContext c)
        {
            // An earlier step of the same block already praised for the whole run.
            if (c.Runner.TeachSkip.Remove(this)) return StepStatus.Done;

            var run = new Run();
            c.State = run;
            if (IsDone(c.Board))
            {
                string line = Group != null && AbsorbFollowers(c) ? Group : Praise;
                SpeakThen(run, Phase.Praise, line);
                StoryLog.Info($"[Story] {Location} teach: already done, skipping the lesson" + (line != null ? $" ({line})" : ""));
            }
            else if (c.Runner.TeachIntroDone.Contains(this))
            {
                run.Phase = Phase.Wait;   // resumed after a pause: the intro was said already
                c.TimerStart = c.Now;
            }
            else
            {
                run.Phase = Phase.Intro;
                run.Queue = Intro;
            }
            return Tick(c);
        }

        void SpeakThen(Run run, Phase phase, string line)
        {
            run.Phase = phase;
            run.Queue = string.IsNullOrEmpty(line) ? new string[0] : new[] { line };
            run.Index = 0;
        }

        // The steps right after this one (same block) that are done too; they are marked to pass. True when there are any.
        bool AbsorbFollowers(StepContext c)
        {
            var frame = c.Runner.Top;
            if (frame == null) return false;
            var steps = frame.Task.Steps;
            var follow = new List<TeachStep>();
            for (int i = frame.Index + 1; i < steps.Count; i++)
            {
                if (steps[i] is SetStep) continue;   // a flag written between two beats does not split the block (it still runs)
                if (steps[i] is TeachStep next && next.Group == Group && next.IsDone(c.Board)) follow.Add(next);
                else break;
            }
            foreach (var step in follow) c.Runner.TeachSkip.Add(step);
            return follow.Count > 0;
        }

        public override StepStatus Tick(StepContext c)
        {
            var run = (Run)c.State;
            for (int guard = 0; guard < 8; guard++)
            {
                switch (run.Phase)
                {
                    case Phase.Intro:
                    case Phase.Praise:
                    {
                        if (c.Handle != 0)
                        {
                            if (c.Actor.IsSpeaking(c.Handle))
                            {
                                c.WaitReason = "speaking";
                                return StepStatus.Running;
                            }
                            c.Handle = 0;
                        }
                        if (run.Index < run.Queue.Length)
                        {
                            if (c.Actor.Say(run.Queue[run.Index++], out int handle)) c.Handle = handle;
                            continue;
                        }
                        if (run.Phase == Phase.Praise) return StepStatus.Done;
                        c.Runner.TeachIntroDone.Add(this);
                        if (string.IsNullOrEmpty(ActName)) BeginWait(c, run);
                        else
                        {
                            c.Actor.BeginActivity(ActName, ActSeconds);
                            run.ActRunning = true;
                            run.ActStart = c.Now;
                            run.Phase = Phase.Act;
                        }
                        continue;
                    }

                    case Phase.Act:
                    {
                        double left = ActSeconds - (c.Now - run.ActStart);
                        if (left > 0)
                        {
                            c.WaitReason = $"act {ActName} {left:0.0} s";
                            return StepStatus.Running;
                        }
                        EndAct(c, run);
                        BeginWait(c, run);
                        continue;
                    }

                    default:
                    {
                        if (c.Flag || AllSeen(c.Board, run.Got))
                        {
                            SpeakThen(run, Phase.Praise, Praise);
                            continue;
                        }
                        if (c.Handle != 0)
                        {
                            // A nudge is playing: the timer restarts when it ends.
                            if (c.Actor.IsSpeaking(c.Handle))
                            {
                                c.WaitReason = $"teach {WaitPattern} (nudge {c.Counter}/{MaxNudges} speaking)";
                                return StepStatus.Running;
                            }
                            c.Handle = 0;
                            c.TimerStart = c.Now;
                        }
                        string clickHint = PickClickHint(c);
                        if (!string.IsNullOrEmpty(clickHint))
                        {
                            ClickHints.MarkReady(clickHint);
                            if (ClickHints.TryTake())
                            {
                                StoryLog.Info($"[Story] {Location} clicked: teach hint {clickHint}");
                                if (c.Actor.Say(clickHint, out int hintHandle)) { c.Handle = hintHandle; return StepStatus.Running; }
                            }
                        }
                        if (Timeout > 0 && c.Now - c.TimerStart >= Timeout)
                        {
                            if (Nudge.Length > 0 && c.Counter < MaxNudges)
                            {
                                string line = Nudge[Math.Min(c.Counter, Nudge.Length - 1)];
                                c.Counter++;
                                StoryLog.Info($"[Story] {Location} teach timeout, nudge {c.Counter}/{MaxNudges}: {line}");
                                if (c.Actor.Say(line, out int handle)) c.Handle = handle;
                                else c.TimerStart = c.Now;
                            }
                            else if (!Must)
                            {
                                StoryLog.Info($"[Story] {Location} teach: not done after {Timeout:0.#} s ({c.Counter} nudges), continuing without praise.");
                                return StepStatus.Done;
                            }
                        }
                        c.WaitReason = Timeout > 0
                            ? $"teach {WaitPattern} ({c.Now - c.TimerStart:0.0}/{Timeout:0.#} s, nudges {c.Counter}/{MaxNudges})"
                            : "teach " + WaitPattern;
                        return StepStatus.Running;
                    }
                }
            }
            return StepStatus.Running;
        }

        string PickClickHint(StepContext c)
        {
            if (Nudge.Length > 0) return Nudge[Math.Min(c.Counter, Nudge.Length - 1)];
            if (Intro.Length > 0) return Intro[Intro.Length - 1];
            return null;
        }

        void BeginWait(StepContext c, Run run)
        {
            run.Phase = Phase.Wait;
            c.TimerStart = c.Now;
        }

        void EndAct(StepContext c, Run run)
        {
            if (!run.ActRunning) return;
            run.ActRunning = false;
            c.Actor.EndActivity();
        }

        public override void OnSignal(StepContext c, string signal)
        {
            if (!(c.State is Run run)) return;
            for (int i = 0; i < Needs.Length; i++)
                if (SignalPattern.Match(Needs[i], signal)) run.Got |= 1 << i;
            if (!c.Flag && run.Got != 0 && AllSeen(c.Board, run.Got)) c.Flag = true;
        }

        public override void Exit(StepContext c, bool interrupted)
        {
            if (c.State is Run run) EndAct(c, run);
            if (interrupted && c.Handle != 0 && c.Actor.IsSpeaking(c.Handle)) c.Actor.StopSpeaking();
        }

        // Let a line finish before a graceful pause.
        public override bool CanPauseNow(StepContext c) => c.Handle == 0 || !c.Actor.IsSpeaking(c.Handle);

        public override bool KeepsSignalBuffer => true;

        public override void CollectRefs(StoryRefs refs)
        {
            foreach (var id in Intro) refs.Line(id, this);
            foreach (var id in Nudge) refs.Line(id, this);
            if (!string.IsNullOrEmpty(Praise)) refs.Line(Praise, this);
            if (!string.IsNullOrEmpty(Group)) refs.Line(Group, this);
            foreach (var need in Needs) refs.WaitSignal(need, this);
        }

        // ---------------------------------------------------------------- parsing helpers

        /// <summary>"L_a|L_b" -> {"L_a","L_b"}; empty parts dropped.</summary>
        public static string[] SplitLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return new string[0];
            var list = new List<string>();
            foreach (var part in text.Split('|'))
                if (part.Trim().Length > 0) list.Add(part.Trim());
            return list.ToArray();
        }

        /// <summary>"a|b&amp;c" -> {"a|b","c"} (every entry must have happened).</summary>
        public static string[] SplitNeeds(string text)
        {
            if (string.IsNullOrEmpty(text)) return new string[0];
            var list = new List<string>();
            foreach (var part in text.Split('&'))
                if (part.Trim().Length > 0) list.Add(part.Trim());
            return list.ToArray();
        }

        /// <summary>"sweep:8" -> ("sweep", 8); false on a bad value.</summary>
        public static bool TryParseAct(string text, out string name, out float seconds)
        {
            name = null;
            seconds = 0f;
            int colon = text.LastIndexOf(':');
            if (colon <= 0 || colon == text.Length - 1) return false;
            name = text.Substring(0, colon);
            return float.TryParse(text.Substring(colon + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) && seconds > 0f;
        }
    }
}
