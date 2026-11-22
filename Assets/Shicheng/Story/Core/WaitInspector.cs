using System;
using System.Collections.Generic;
using System.Globalization;
using FarmSide.Story.Steps;

namespace FarmSide.Story
{
    /// <summary>P0 wrap-up (debug panel): what a debug action does to satisfy a wait.</summary>
    public enum WaitActionKind
    {
        /// <summary>Raise a signal through the normal bus (GameEvents), as gameplay would.</summary>
        Signal,
        /// <summary>Write a blackboard key (script keys through Set; recorded keys that no signal can write through SetSystem).</summary>
        SetKey,
        /// <summary>Move the player to Distance metres in front of her.</summary>
        TeleportPlayer,
        /// <summary>Jump the game clock to Hour.</summary>
        JumpHour,
    }

    public sealed class WaitAction
    {
        public WaitActionKind Kind;
        public string Label;
        public string Signal;
        public string Key;
        public StoryValue Value;
        public float Distance;
        public float Hour;
        /// <summary>The signal came from a wildcard pattern: the panel lets the user edit its parameters.</summary>
        public bool FromPattern;
        /// <summary>SetKey on a recorded key (seen.* = false, mode.free ...): bypasses the read-only rule.</summary>
        public bool SystemWrite;
        /// <summary>P1-b: action performed right after this one (one button, several effects).</summary>
        public WaitAction Then;

        public override string ToString()
        {
            switch (Kind)
            {
                case WaitActionKind.Signal: return "signal " + Signal + (Then != null ? " + " + Then : "");
                case WaitActionKind.SetKey: return $"set {Key} {Value.ToLiteral()}" + (Then != null ? " + " + Then : "");
                case WaitActionKind.TeleportPlayer: return "teleport player " + SignalCatalog.Format(Distance) + " m";
                default: return "clock " + StoryClock.Format(Hour);
            }
        }
    }

    /// <summary>P1-b: Sight = a walk with on_see= (buttons force a sighting; nothing to satisfy), Gaze = wait_gaze.</summary>
    /// <summary>R1: FreeTime = a free_time block (buttons end it early or jump to its end).</summary>
    public enum WaitKind { Signal, Condition, Player, Lead, Hour, Other, Sight, Gaze, FreeTime }

    /// <summary>What one director layer is waiting for right now.</summary>
    public sealed class WaitNeed
    {
        public WaitKind Kind;
        public Layer Layer;
        public bool Paused;
        public string TaskId;
        public string Location;
        public string Source;
        /// <summary>Pattern ("a|b"), condition text, "player within 2.5 m" ...</summary>
        public string What;
        /// <summary>The runner's wait reason (overlay text), may be null.</summary>
        public string Reason;
        /// <summary>Every button the panel can offer (each alternative, each key).</summary>
        public readonly List<WaitAction> Actions = new List<WaitAction>();
        /// <summary>The smallest set of actions that finishes the wait (empty = cannot be satisfied automatically; Skip skips the step).</summary>
        public readonly List<WaitAction> Satisfy = new List<WaitAction>();
        /// <summary>Same value while the same step instance keeps waiting (auto advance timer).</summary>
        public string Identity;

        public bool IsWaiting => Kind != WaitKind.Other;
        public bool CanSatisfy => Satisfy.Count > 0;
    }

    /// <summary>
    /// P0 wrap-up: reads the director's runners and describes their waits (wait_signal / lesson expect / receive,
    /// wait_until, wait_player, lead, wait_hour) with the actions that satisfy them. Pure (tested with FakeActor).
    /// Condition waits: the smallest set of key flips (bool keys only, at most <see cref="MaxSearchKeys"/>) that makes the
    /// condition true, where recorded keys become the signals that write them (seen.x -&gt; signal, held.x -&gt; item_pickup).
    /// </summary>
    public static class WaitInspector
    {
        public const int MaxSearchKeys = 8;
        /// <summary>Teleport distance used for wait_player / lead when nothing tighter is needed.</summary>
        public const float TeleportDistance = 1.5f;

        /// <summary>Every active layer: the body owner first, then the others (paused ones flagged).</summary>
        public static List<WaitNeed> Inspect(Director director, ICollection<string> knownSignals = null)
        {
            var list = new List<WaitNeed>();
            if (director == null) return list;
            var order = new List<Layer> { director.ActiveLayer };
            foreach (var l in new[] { Layer.Story, Layer.Reaction, Layer.Routine })
                if (!order.Contains(l)) order.Add(l);
            foreach (var layer in order)
            {
                var runner = director.RunnerOf(layer);
                if (runner == null || !runner.IsActive) continue;
                var need = InspectRunner(runner, director.Board, knownSignals);
                if (need == null) continue;
                need.Layer = layer;
                need.Paused = runner.State == RunnerState.Paused;
                // A routine "doing <activity>" is not something to satisfy.
                if (layer == Layer.Routine && !need.IsWaiting) continue;
                list.Add(need);
            }
            return list;
        }

        /// <summary>The body owner's wait (null when idle).</summary>
        public static WaitNeed Current(Director director, ICollection<string> knownSignals = null)
        {
            var runner = director?.ActiveRunner;
            if (runner == null || !runner.IsActive) return null;
            var need = InspectRunner(runner, director.Board, knownSignals);
            if (need != null) need.Layer = director.ActiveLayer;
            return need;
        }

        public static WaitNeed InspectRunner(TaskRunner runner, Blackboard board, ICollection<string> knownSignals = null)
        {
            var step = runner?.CurrentStep;
            if (step == null) return null;
            var top = runner.Top;
            var need = new WaitNeed
            {
                TaskId = runner.Task?.Id,
                Location = step.Location,
                Source = step.Source,
                Reason = runner.WaitReason,
                Identity = $"{runner.Name}|{runner.Task?.Id}|{top?.Task?.Id}#{top?.Index}|{runner.EnterCount}",
            };

            switch (step)
            {
                case FreeTimeStep ft:
                {
                    // R1: before ISignalWait (the block also listens for npc:click).
                    var ctx = runner.CurrentContext;
                    var window = runner.ClockWindow ?? FreeTimeStep.WindowOf(ctx);
                    if (FreeTimeStep.PhaseOf(ctx) == FreeTimeStep.Phase.Seeking)
                    {
                        need.Kind = WaitKind.Player;
                        need.What = $"free time {ft.Id} is over: she is looking for the player";
                        var near = Teleport(SeekStep.DefaultDistance * 0.8f);
                        need.Actions.Add(near);
                        need.Satisfy.Add(near);
                        break;
                    }
                    need.Kind = WaitKind.FreeTime;
                    need.What = $"free time {ft.Id}: {(window != null ? window.DescribeLeft() : "-")} · player finds her, or time-out";
                    var contact = FreeTimeRequest(FreeTime.RequestContact, "end free time early (she is found)");
                    var timeout = FreeTimeRequest(FreeTime.RequestTimeout, "jump to " + StoryClock.Format(ft.To) + " (time-out, she comes)");
                    var click = new WaitAction { Kind = WaitActionKind.Signal, Signal = FreeTime.ClickSignal, Label = FreeTime.ClickSignal + " (clicked)" };
                    need.Actions.Add(contact);
                    need.Actions.Add(timeout);
                    need.Actions.Add(click);
                    need.Satisfy.Add(contact);
                    break;
                }

                case SeekStep seek:
                {
                    need.Kind = WaitKind.Player;
                    need.What = "she is looking for the player";
                    var near = Teleport(seek.Distance > 0f ? Math.Max(0.5f, seek.Distance * 0.8f) : 1.2f);
                    need.Actions.Add(near);
                    need.Satisfy.Add(near);
                    break;
                }

                case ISignalWait wait:
                {
                    need.Kind = WaitKind.Signal;
                    need.What = wait.WaitPattern;
                    bool first = true;
                    foreach (var alt in SignalPattern.Alternatives(wait.WaitPattern))
                    {
                        var a = new WaitAction
                        {
                            Kind = WaitActionKind.Signal, Signal = SignalCatalog.Example(alt), FromPattern = SignalPattern.HasWildcard(alt),
                        };
                        a.Label = a.Signal;
                        need.Actions.Add(a);
                        if (first) need.Satisfy.Add(a);
                        first = false;
                    }
                    break;
                }

                case WaitUntilStep until:
                    need.Kind = WaitKind.Condition;
                    need.What = until.Condition?.Source ?? "true";
                    AddCondition(need, until.Condition, board, knownSignals);
                    break;

                case WaitPlayerStep wp:
                {
                    need.Kind = WaitKind.Player;
                    need.What = $"player within {SignalCatalog.Format(wp.Distance)} m";
                    float d = wp.Distance >= TeleportDistance ? TeleportDistance : Math.Max(0.3f, wp.Distance * 0.8f);
                    var a = Teleport(d);
                    need.Actions.Add(a);
                    need.Satisfy.Add(a);
                    break;
                }

                case LeadStep lead:
                {
                    var phase = LeadStep.PhaseOf(runner.CurrentContext);
                    need.What = $"lead {lead.PointId} ({(phase.HasValue ? phase.Value.ToString().ToLowerInvariant() : "-")})";
                    bool waiting = phase == LeadStep.Phase.Wait || phase == LeadStep.Phase.Arrived;
                    need.Kind = waiting ? WaitKind.Lead : WaitKind.Other;
                    if (lead.Require != null) AddCondition(need, lead.Require, board, knownSignals);
                    var a = Teleport(Math.Min(TeleportDistance, lead.Near * 0.8f));
                    need.Actions.Add(a);
                    if (waiting) need.Satisfy.Add(a);
                    else need.Satisfy.Clear();   // she is walking: nothing to satisfy yet
                    break;
                }

                case WaitGazeStep gz:
                {
                    need.Kind = WaitKind.Gaze;
                    need.What = $"player looks at her (within {SignalCatalog.Format(gz.Angle)}°)";
                    var a = Teleport(TeleportDistance);   // the teleport turns the player toward her
                    need.Actions.Add(a);
                    need.Satisfy.Add(a);
                    break;
                }

                case GotoStep go when go.OnSee != null:
                    need.Kind = WaitKind.Sight;
                    need.What = $"walking to {go.PointId}; on_see={go.OnSee}";
                    AddSightActions(need);
                    break;

                case ApproachStep ap when ap.OnSee != null:
                    need.Kind = WaitKind.Sight;
                    need.What = $"looking for the player; on_see={ap.OnSee}";
                    AddSightActions(need);
                    break;

                case WaitHourStep wh:
                {
                    need.Kind = WaitKind.Hour;
                    need.What = "hour " + StoryClock.Format(wh.Hour);
                    var a = new WaitAction { Kind = WaitActionKind.JumpHour, Hour = wh.Hour, Label = "clock → " + StoryClock.Format(wh.Hour) };
                    need.Actions.Add(a);
                    need.Satisfy.Add(a);
                    break;
                }

                default:
                    need.Kind = WaitKind.Other;
                    need.What = step.Source;
                    break;
            }
            return need;
        }

        /// <summary>
        /// P1-b: buttons that make her see the player (one forced sighting, <see cref="SightWatch.DebugKey"/>), optionally
        /// after putting the player in a story zone (enter:/exit: signals) so the on_see task takes that branch. Nothing is
        /// added to Satisfy: not being seen is a valid outcome (auto advance leaves it alone).
        /// </summary>
        static void AddSightActions(WaitNeed need)
        {
            WaitAction See() => new WaitAction
            {
                Kind = WaitActionKind.SetKey, Key = SightWatch.DebugKey, Value = StoryValue.From(true), SystemWrite = true,
                Label = "she sees you",
            };
            need.Actions.Add(See());
            var zones = StoryZoneCatalog.KnownIds();
            // Outside every zone (hallway, yard ...): exit all zones, then the sighting.
            WaitAction chain = See();
            for (int i = zones.Count - 1; i >= 0; i--)
                chain = new WaitAction { Kind = WaitActionKind.Signal, Signal = "exit:" + zones[i], Then = chain };
            chain.Label = "she sees you outside the rooms (hallway)";
            need.Actions.Add(chain);
            foreach (var zone in zones)
            {
                WaitAction inZone = See();
                for (int i = zones.Count - 1; i >= 0; i--)
                    if (zones[i] != zone) inZone = new WaitAction { Kind = WaitActionKind.Signal, Signal = "exit:" + zones[i], Then = inZone };
                inZone = new WaitAction { Kind = WaitActionKind.Signal, Signal = "enter:" + zone, Then = inZone, Label = $"she sees you in the {zone}" };
                need.Actions.Add(inZone);
            }
        }

        /// <summary>R1: a debug request read by the running free_time step (system key free.request).</summary>
        static WaitAction FreeTimeRequest(string request, string label) => new WaitAction
        {
            Kind = WaitActionKind.SetKey, Key = FreeTime.RequestKey, Value = StoryValue.From(request), SystemWrite = true, Label = label,
        };

        static WaitAction Teleport(float distance) => new WaitAction
        {
            Kind = WaitActionKind.TeleportPlayer, Distance = distance,
            Label = "player → " + SignalCatalog.Format(distance) + " m in front of her",
        };

        // ------------------------------------------------------------------ conditions

        static void AddCondition(WaitNeed need, Condition condition, Blackboard board, ICollection<string> knownSignals)
        {
            if (condition == null) return;
            foreach (var key in condition.Keys)
            {
                bool current = board != null && board.GetBool(key);
                var a = ActionFor(key, !current, board, knownSignals);
                if (a != null) need.Actions.Add(a);
            }
            if (board != null && condition.Evaluate(board)) return;
            var flips = SolveCondition(condition, board);
            if (flips == null) return;
            foreach (var kv in flips)
            {
                var a = ActionFor(kv.Key, kv.Value, board, knownSignals);
                if (a == null) { need.Satisfy.Clear(); return; }
                need.Satisfy.Add(a);
            }
        }

        /// <summary>The action that makes key == value (signal when one records it, otherwise a blackboard write); null for derived keys.</summary>
        public static WaitAction ActionFor(string key, bool value, Blackboard board, ICollection<string> knownSignals)
        {
            if (string.IsNullOrEmpty(key) || key == StoryMode.FreeKey || key == SignalMemory.WaitMatchedKey) return null;
            string signal = SignalCatalog.SignalForKey(key, value, knownSignals);
            if (signal != null)
                return new WaitAction { Kind = WaitActionKind.Signal, Signal = signal, Key = key, Label = signal };
            bool system = SignalMemory.IsSystemKey(key);
            return new WaitAction
            {
                Kind = WaitActionKind.SetKey, Key = key, Value = StoryValue.From(value), SystemWrite = system,
                Label = $"set {key} {(value ? "true" : "false")}{(system ? " (debug)" : "")}",
            };
        }

        /// <summary>
        /// Smallest set of bool key flips that makes the condition true on a copy of the board (null when none of the
        /// subsets of the first <see cref="MaxSearchKeys"/> flippable keys works, e.g. a numeric comparison).
        /// </summary>
        public static List<KeyValuePair<string, bool>> SolveCondition(Condition condition, Blackboard board)
        {
            if (condition == null) return new List<KeyValuePair<string, bool>>();
            var keys = new List<string>();
            foreach (var k in condition.Keys)
            {
                if (keys.Count >= MaxSearchKeys) break;
                if (k == StoryMode.FreeKey || k == SignalMemory.WaitMatchedKey) continue;
                var v = board != null ? board.Get(k) : StoryValue.None;
                if (v.IsNone || v.Kind == StoryValueKind.Bool) keys.Add(k);
            }
            var scratch = Copy(board);
            if (condition.Evaluate(scratch)) return new List<KeyValuePair<string, bool>>();

            int n = keys.Count;
            var best = -1;
            int bestCount = int.MaxValue;
            for (int mask = 1; mask < (1 << n); mask++)
            {
                int count = Bits(mask);
                if (count >= bestCount) continue;
                var trial = Copy(board);
                for (int i = 0; i < n; i++)
                    if ((mask & (1 << i)) != 0) trial.SetSystem(keys[i], StoryValue.From(!trial.GetBool(keys[i])));
                if (!condition.Evaluate(trial)) continue;
                best = mask;
                bestCount = count;
            }
            if (best < 0) return null;
            var flips = new List<KeyValuePair<string, bool>>();
            for (int i = 0; i < n; i++)
                if ((best & (1 << i)) != 0) flips.Add(new KeyValuePair<string, bool>(keys[i], !(board != null && board.GetBool(keys[i]))));
            return flips;
        }

        static int Bits(int mask)
        {
            int c = 0;
            for (; mask != 0; mask &= mask - 1) c++;
            return c;
        }

        static Blackboard Copy(Blackboard board)
        {
            var copy = new Blackboard();
            if (board != null)
                foreach (var kv in board.Snapshot()) copy.SetSystem(kv.Key, kv.Value);
            return copy;
        }

        /// <summary>
        /// Apply the blackboard side of an action (SetKey). Signals, teleports and clock jumps are done by the runtime
        /// (they need the scene). Returns false for other kinds.
        /// </summary>
        public static bool ApplyKey(WaitAction action, Blackboard board)
        {
            if (action == null || board == null || action.Kind != WaitActionKind.SetKey) return false;
            if (action.SystemWrite) board.SetSystem(action.Key, action.Value);
            else board.Set(action.Key, action.Value);
            StoryLog.Info($"[Story] debug: {action.Key} = {action.Value.ToLiteral()}");
            return true;
        }

        internal static string F(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// P0 wrap-up: "Auto Advance" timing. Fires once per wait (identity) after it has been waiting <see cref="Delay"/>
    /// seconds; a new wait restarts the timer.
    /// </summary>
    public sealed class AutoAdvanceTimer
    {
        public float Delay = 2f;
        string identity;
        double since;
        bool fired;

        public double WaitingFor(double now) => identity == null ? 0 : now - since;

        /// <summary>Returns true when the current wait should be satisfied now.</summary>
        public bool Update(WaitNeed need, double now)
        {
            if (need == null || !need.IsWaiting || need.Paused)
            {
                identity = null;
                return false;
            }
            if (need.Identity != identity)
            {
                identity = need.Identity;
                since = now;
                fired = false;
            }
            if (fired || now - since < Delay || !need.CanSatisfy) return false;
            fired = true;
            return true;
        }

        public void Reset() => identity = null;
    }
}
