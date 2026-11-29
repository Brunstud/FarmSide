using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using FarmSide.Story.Steps;

namespace FarmSide.Story
{
    /// <summary>
    /// R2-P1: rough real duration of the talk inside a flowing clock window ("clock flow &lt;mps&gt; until=&lt;h&gt;" ...
    /// "clock fixed"), used to check where the game clock ends (Day 1 stargazing: 2 game minutes per second, cap 01:00).
    /// Estimate = <see cref="SecondsPerWord"/> per spoken word (say / think, tags like [joy] removed) + every wait's seconds.
    /// S5: "wait_until song.time >= N" (a talk cut to a song) = the talk is at least N seconds in when it goes on.
    /// The start hour is the task's last "clock jump" before the flow step. Steps are counted in order, both branches of
    /// an if included (an upper bound). The validator turns "ends past until=" into a warning (the clock just stops there).
    /// </summary>
    public static class TalkEstimate
    {
        public const double SecondsPerWord = 0.4;

        /// <summary>
        /// D3-A: a flowing talk (the Day 1 stargazing) estimated longer than this many real seconds gets a validator
        /// warning: at 3 game min/s 21:00 -> 03:00 is about 120 s, so the lines should be shortened.
        /// </summary>
        public const double WarnSeconds = 110.0;

        static readonly Regex SongWait = new Regex(@"song\.time\s*>=\s*([0-9.]+)", RegexOptions.Compiled);
        static readonly Regex Tags = new Regex(@"\[[^\]]*\]", RegexOptions.Compiled);

        public sealed class Result
        {
            public StoryTask Task;
            public ClockStep Flow;
            public double Seconds;
            public int Words;
            public double WaitSeconds;
            /// <summary>Hour when the flow starts (last clock jump before it), or NaN when unknown.</summary>
            public float StartHour = float.NaN;
            public float MinutesPerSecond;
            public float UntilHour;

            public bool HasStart => !float.IsNaN(StartHour);
            /// <summary>Game hours the talk lasts at the window speed.</summary>
            public double GameHours => Seconds * MinutesPerSecond / 60.0;
            /// <summary>Estimated hour when the talk ends (0-24), or NaN.</summary>
            public float EndHour => HasStart ? (float)(((StartHour + GameHours) % 24.0 + 24.0) % 24.0) : float.NaN;
            /// <summary>True when the talk outlasts until= (the clock stops at until=, the talk goes on).</summary>
            public bool PastUntil => HasStart && GameHours > StoryClock.Forward(StartHour, UntilHour) + 1e-6;
            /// <summary>D3-A: longer than <see cref="WarnSeconds"/> real seconds (shorten the lines).</summary>
            public bool TooLong => Seconds > WarnSeconds;

            public override string ToString() =>
                $"{Task.Id}: ~{Seconds:0} s talk ({Words} words x {SecondsPerWord:0.#} s + {WaitSeconds:0} s waits) at {MinutesPerSecond:0.##} min/s" +
                (HasStart ? $" = {GameHours * 60:0} game min, {StoryClock.Format(StartHour)} -> {StoryClock.Format(EndHour)} (cap {StoryClock.Format(UntilHour)})" : "");
        }

        /// <summary>Every flow window (clock flow ... until=) in the library with its estimate.</summary>
        public static List<Result> All(StoryLibrary lib)
        {
            var list = new List<Result>();
            foreach (var task in lib.Tasks)
                for (int i = 0; i < task.Steps.Count; i++)
                    if (task.Steps[i] is ClockStep c && c.Mode == ClockStep.Kind.Flow && c.Until.HasValue)
                        list.Add(Estimate(lib, task, i));
            return list;
        }

        public static Result Find(StoryLibrary lib, string taskId)
        {
            foreach (var r in All(lib)) if (r.Task.Id == taskId) return r;
            return null;
        }

        static Result Estimate(StoryLibrary lib, StoryTask task, int flowIndex)
        {
            var flow = (ClockStep)task.Steps[flowIndex];
            var r = new Result
            {
                Task = task, Flow = flow, UntilHour = flow.Until.Value,
                MinutesPerSecond = flow.MinutesPerSecond > 0 ? flow.MinutesPerSecond : StoryClock.FlowMinutesPerSecond,
            };
            for (int i = flowIndex - 1; i >= 0; i--)
                if (task.Steps[i] is ClockStep j && j.Mode == ClockStep.Kind.Jump) { r.StartHour = j.Hour; break; }
            double at = 0;
            for (int i = flowIndex + 1; i < task.Steps.Count; i++)
            {
                var step = task.Steps[i];
                int before = r.Words;
                if (step is ClockStep c && c.Mode != ClockStep.Kind.Jump) break;   // clock fixed / another flow ends it
                if (step is WaitStep w) { r.WaitSeconds += w.Seconds; at += w.Seconds; }
                else if (step is SayStep s) r.Words += Words(LineText(lib, s.LineId, s.InlineText));
                else if (step is ThinkStep t) r.Words += Words(LineText(lib, t.LineId, t.InlineText));
                else if (step is WaitUntilStep u && SongWait.Match(u.Condition?.Source ?? "") is Match m && m.Success &&
                         double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double songTime))
                    at = Math.Max(at, songTime);
                at += (r.Words - before) * SecondsPerWord;
            }
            r.Seconds = at;
            return r;
        }

        static string LineText(StoryLibrary lib, string id, string inline)
        {
            if (!string.IsNullOrEmpty(inline)) return inline;
            return id != null && lib.Lines.TryGet(id, out var entry) ? entry.Text : "";
        }

        /// <summary>Spoken words of a line (tags removed; "…" and dashes are not words).</summary>
        public static int Words(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int n = 0;
            foreach (var part in Tags.Replace(text, " ").Split(new[] { ' ', '\t', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                foreach (char ch in part)
                    if (char.IsLetterOrDigit(ch)) { n++; break; }
            }
            return n;
        }
    }
}
