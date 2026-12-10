using System.Text;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// IMGUI debug panel for the story system (Editor and Development Builds only).
    ///   F1 show / hide      F2 skip step      F3 restart task      F4 next task
    ///   1-6 raise the test signals below      F6 GameClock flow x10 on / off
    /// Shows: task, step and source line, wait reason, every blackboard key, last 10 signals, GameClock time.
    /// P2 (with an NpcDirector): the three layers, 8 stat bars, 8 flags, current activity and time left, and
    /// P1: the KuriStateSystem v1.1 stats, the derived mood, the check-in pressure P, the control tier and the identity,
    ///   F7 select a stat · [ / ] stat -10 / +10 · F8 jump to the next schedule slot · Shift+1-8 flag override
    ///   (none -> forced true -> forced false -> none).
    /// P3a: F10 hot reload (Editor) · F11 satisfy the current wait; panel shows the clock rules, recent rewards and
    ///   signals buffered by paused layers.
    /// </summary>
    public class StoryDebugOverlay : MonoBehaviour
    {
        public StoryRunner runner;
        [Tooltip("P2: when set (or found), the panel shows the director instead of the StoryRunner.")]
        public NpcDirector director;
        public bool visible = true;

        [Tooltip("Signals raised by keys 1-6 (through GameEvents, like real gameplay).")]
        public string[] testSignals = (string[])DefaultTestSignals.Clone();

        [Tooltip("P3b: signals raised by Ctrl+1-6 (wrong answers for the lessons, forbidden zone enter / exit, a gift).")]
        public string[] altSignals = (string[])DefaultAltSignals.Clone();

        public static readonly string[] DefaultAltSignals =
        {
            "watered:field_a", "fed:rooster", "item_drop:watering_can", "gift:flower", "enter:basement", "exit:basement",
        };

        /// <summary>P1-a patch: the guessed area ids were replaced by StoryZones (basement).</summary>
        static readonly (string Old, string New)[] RenamedSignals =
        {
            ("enter:forbidden_cellar", "enter:basement"), ("exit:forbidden_cellar", "exit:basement"),
        };

        /// <summary>P3a defaults for keys 1-6.</summary>
        public static readonly string[] DefaultTestSignals =
        {
            "watered:field_b", "fed:chicken_1", "task_done:indoor_dishes", "item_pickup:knife", "noise", "door_tamper:cellar",
        };

        /// <summary>P2 defaults: scenes saved with exactly these get the P3a defaults (Awake / OnValidate).</summary>
        static readonly string[] P2TestSignals =
        {
            "enter:field_a", "enter:kitchen", "noise", "gift:flower", "item_pickup:key", "door_tamper:door_cellar",
        };

        void MigrateTestSignals()
        {
            foreach (var list in new[] { testSignals, altSignals })
                if (list != null)
                    for (int i = 0; i < list.Length; i++)
                        foreach (var (oldId, newId) in RenamedSignals)
                            if (list[i] == oldId) list[i] = newId;
            if (testSignals == null || testSignals.Length != P2TestSignals.Length) return;
            for (int i = 0; i < P2TestSignals.Length; i++)
                if (testSignals[i] != P2TestSignals[i]) return;
            testSignals = (string[])DefaultTestSignals.Clone();
        }

        void OnValidate() => MigrateTestSignals();

        [Tooltip("GameClock speed multiplier for F6.")]
        public float fastFactor = 10f;
        public int fontSize = 14;
        public float width = 520f;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool fast;
        DeskSide.Avatar.LipSyncDriver lipSync;
        bool savedFlowing;
        float savedSpeed;
        GUIStyle style, header;
        readonly StringBuilder sb = new StringBuilder();
        Vector2 scroll;

        static readonly DebugKey[] DigitKeys =
        {
            DebugKey.Digit1, DebugKey.Digit2, DebugKey.Digit3, DebugKey.Digit4, DebugKey.Digit5, DebugKey.Digit6,
        };

        static readonly DebugKey[] FlagKeys =
        {
            DebugKey.Digit1, DebugKey.Digit2, DebugKey.Digit3, DebugKey.Digit4,
            DebugKey.Digit5, DebugKey.Digit6, DebugKey.Digit7, DebugKey.Digit8,
        };

        int selectedStat;
        bool HasDirector => director != null && director.Core != null;

        void Awake()
        {
            MigrateTestSignals();
            if (runner == null) runner = GetComponent<StoryRunner>();
            if (runner == null) runner = FindAnyObjectByType<StoryRunner>();
            if (director == null) director = GetComponent<NpcDirector>();
            if (director == null) director = FindAnyObjectByType<NpcDirector>();
        }

        void Update()
        {
            if (DebugKeys.Down(DebugKey.F1)) visible = !visible;
            if (HasDirector)
            {
                UpdateDirectorKeys();
            }
            else if (runner != null && runner.Scheduler != null)
            {
                if (DebugKeys.Down(DebugKey.F2)) runner.SkipStep();
                if (DebugKeys.Down(DebugKey.F3)) runner.RestartTask();
                if (DebugKeys.Down(DebugKey.F4)) runner.NextTask();
            }
            for (int i = 0; i < DigitKeys.Length; i++)
            {
                if (DebugKeys.ShiftHeld) break;   // Shift+digit = flag override (P2)
                if (!DebugKeys.Down(DigitKeys[i])) continue;
                var set = DebugKeys.CtrlHeld ? altSignals : testSignals;   // P3b: Ctrl+1-6 = alternative signals
                if (set != null && i < set.Length && !string.IsNullOrEmpty(set[i]))
                    StoryBus.Raise(set[i]);
            }
            if (DebugKeys.Down(DebugKey.F6)) ToggleFastClock();
        }

        void UpdateDirectorKeys()
        {
            if (DebugKeys.Down(DebugKey.F2)) director.SkipStep();
            if (DebugKeys.Down(DebugKey.F3)) director.RestartTask();
            if (DebugKeys.Down(DebugKey.F4)) director.NextTask();
            if (DebugKeys.Down(DebugKey.F7)) selectedStat = (selectedStat + 1) % NpcStateModel.StatCount;
            if (DebugKeys.Down(DebugKey.LeftBracket)) director.AdjustStat((NpcStat)selectedStat, -10f);
            if (DebugKeys.Down(DebugKey.RightBracket)) director.AdjustStat((NpcStat)selectedStat, 10f);
            if (DebugKeys.Down(DebugKey.F8)) director.JumpToNextSlot();
            if (DebugKeys.Down(DebugKey.F10)) director.HotReload();
            if (DebugKeys.Down(DebugKey.F11)) director.SatisfyCurrentWait();
            if (DebugKeys.Down(DebugKey.F5)) director.SaveGame();
            if (DebugKeys.Down(DebugKey.F9))
            {
                if (DebugKeys.ShiftHeld) director.DeleteSave();
                else director.LoadGame();
            }
            if (DebugKeys.ShiftHeld)
                for (int i = 0; i < FlagKeys.Length; i++)
                    if (DebugKeys.Down(FlagKeys[i])) director.CycleFlagOverride((NpcFlag)i);
        }

        void ToggleFastClock()
        {
            var clock = GameClock.I;
            if (clock == null)
            {
                Debug.LogWarning("[Story] F6: no GameClock in the scene.");
                return;
            }
            fast = !fast;
            if (fast)
            {
                savedFlowing = clock.flowing;
                savedSpeed = clock.gameMinutesPerSecond;
                clock.StartFlow(Mathf.Max(0.01f, savedSpeed) * fastFactor);
            }
            else
            {
                clock.gameMinutesPerSecond = savedSpeed;
                clock.flowing = savedFlowing;
            }
            Debug.Log($"[Story] GameClock {(fast ? "x" + fastFactor : "normal")} ({clock.gameMinutesPerSecond:0.##} min/s, flowing {clock.flowing}).");
        }

        void EnsureStyles()
        {
            if (style != null && style.fontSize == fontSize) return;
            style = new GUIStyle(GUI.skin.label) { fontSize = fontSize, richText = true, wordWrap = true };
            style.normal.textColor = Color.white;
            header = new GUIStyle(style) { fontStyle = FontStyle.Bold };
        }

        void OnGUI()
        {
            EnsureStyles();
            if (!visible)
            {
                GUI.Label(new Rect(8, 4, 300, 24), "<color=#aaa>Story: F1</color>", style);
                return;
            }

            float h = Mathf.Min(Screen.height - 16f, HasDirector ? 1100f : 720f);
            var area = new Rect(8, 8, width, h);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(area.x + 8, area.y + 6, area.width - 16, area.height - 12));
            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.Label("STORY  <color=#aaa>F1 hide · F2 skip · F3 restart · F4 next · 1-6 signals · F6 clock x" + fastFactor + "</color>", header);
            var faceActor = HasDirector ? director.actor : runner != null ? runner.actor : null;
            if (faceActor != null)
                GUILayout.Label(faceActor.TryGetComponent<NpcFaceLightGuard>(out var guard) ? guard.DebugStatus : "Face light: unavailable", style);

            if (HasDirector)
            {
                DrawDirector();
            }
            else if (runner == null || runner.Scheduler == null)
            {
                GUILayout.Label("<color=#f88>No running StoryRunner.</color>", style);
            }
            else
            {
                var r = runner.Runner;
                sb.Clear();
                sb.Append("State: <b>").Append(r.State).Append("</b>");
                if (runner.Issues.Count > 0)
                    sb.Append("   <color=#fc6>").Append(StoryValidator.CountErrors(runner.Issues))
                      .Append(" errors / ").Append(runner.Issues.Count).Append(" issues (Console)</color>");
                sb.Append('\n');
                sb.Append("Task: <b>").Append(r.Task != null ? r.Task.Id : "-").Append("</b>");
                if (r.CallStack.Count > 1)
                {
                    sb.Append("   stack: ");
                    for (int i = 0; i < r.CallStack.Count; i++) sb.Append(i > 0 ? " > " : "").Append(r.CallStack[i].Task.Id);
                }
                sb.Append('\n');
                var top = r.Top;
                var step = r.CurrentStep;
                if (top != null && step != null)
                    sb.Append("Step: #").Append(top.Index).Append("  <color=#8cf>").Append(step.Location).Append("</color>  ").Append(step.Source).Append('\n');
                else
                    sb.Append("Step: -\n");
                sb.Append("Wait: ").Append(r.WaitReason ?? "-").Append('\n');
                var actor = runner.actor;
                if (actor != null)
                {
                    float d = actor.PlayerDistance;
                    sb.Append("NPC: move ").Append(actor.MoveStatus)
                      .Append(" · follow ").Append(actor.IsFollowing ? "on" : "off")
                      .Append(" · player ").Append(float.IsInfinity(d) ? "-" : d.ToString("0.0") + " m");
                    if (actor.CurrentActivity != null) sb.Append(" · act ").Append(actor.CurrentActivity);
                    sb.Append('\n');
                    // Patch J: global lead wait distance and the one in force for the running lead step.
                    sb.Append("Lead wait: global ").Append(actor is ILeadTuningActor lt ? lt.LeadWaitDistance.ToString("0.0") : "-").Append(" m");
                    if (step is FarmSide.Story.Steps.LeadStep leadStep)
                        sb.Append(" · this lead ").Append(leadStep.EffectiveWait(actor).ToString("0.0")).Append(" m")
                          .Append(leadStep.HasWaitOverride ? " (wait=)" : " (default)");
                    sb.Append('\n');
                }
                GUILayout.Label(sb.ToString(), style);

                sb.Clear();
                var snapshot = runner.Board.Snapshot();
                sb.Append("<b>Blackboard</b> (").Append(snapshot.Count).Append(")\n");
                foreach (var kv in snapshot) sb.Append("  ").Append(kv.Key).Append(" = <color=#bfb>").Append(kv.Value.ToLiteral()).Append("</color>\n");
                GUILayout.Label(sb.ToString(), style);
            }

            sb.Clear();
            sb.Append("<b>Signals</b> (last ").Append(StoryBus.RecentCapacity).Append(")\n");
            var recent = StoryBus.Recent;
            for (int i = recent.Count - 1; i >= 0; i--)
                sb.Append("  <color=#aaa>").Append(recent[i].Time.ToString("0.0")).Append("s</color>  ").Append(recent[i].Id).Append('\n');
            if (testSignals != null)
            {
                sb.Append("<color=#aaa>keys: ");
                for (int i = 0; i < testSignals.Length && i < 6; i++) sb.Append(i + 1).Append('=').Append(testSignals[i]).Append("  ");
                sb.Append("</color>\n");
            }
            if (altSignals != null && altSignals.Length > 0)
            {
                sb.Append("<color=#aaa>Ctrl+: ");
                for (int i = 0; i < altSignals.Length && i < 6; i++) sb.Append(i + 1).Append('=').Append(altSignals[i]).Append("  ");
                sb.Append("</color>\n");
            }
            GUILayout.Label(sb.ToString(), style);

            var clock = GameClock.I;
            if (clock != null)
            {
                int hh = Mathf.FloorToInt(clock.hour);
                int mm = Mathf.FloorToInt((clock.hour - hh) * 60f);
                GUILayout.Label($"<b>Clock</b> {hh:00}:{mm:00}  {(clock.flowing ? "flowing" : "paused")}  {clock.gameMinutesPerSecond:0.##} min/s{(fast ? "  (F6 x" + fastFactor + ")" : "")}", style);
            }
            else
            {
                GUILayout.Label("<b>Clock</b> <color=#aaa>no GameClock</color>", style);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // ------------------------------------------------------------------ P2 director view

        static readonly Layer[] Layers = { Layer.Story, Layer.Reaction, Layer.Routine };

        void DrawDirector()
        {
            var d = director;
            var core = d.Core;
            GUILayout.Label("<color=#aaa>F7 select stat · [ ] -10/+10 · F8 next slot · Shift+1-8 force flag · F10 reload · F11 satisfy wait · F5 save · F9 load · Shift+F9 delete save</color>", style);
            GUILayout.Label("<color=#aaa>Save: " + d.LastSaveInfo + "</color>", style);

            sb.Clear();
            int errors = StoryValidator.CountErrors(d.Issues);
            sb.Append("Owner: <b>").Append(core.ActiveLayer).Append("</b>");
            if (core.SwitchingTo != Layer.None) sb.Append("  <color=#fc6>-> ").Append(core.SwitchingTo).Append(" (finishing line)</color>");
            if (d.Issues.Count > 0) sb.Append("   <color=#fc6>").Append(errors).Append(" errors / ").Append(d.Issues.Count).Append(" issues</color>");
            sb.Append('\n');
            foreach (var layer in Layers)
            {
                var r = core.RunnerOf(layer);
                bool owner = layer == core.ActiveLayer;
                string state = r.IsActive ? r.State.ToString() : "Idle";
                string color = !r.IsActive ? "#888" : r.State == RunnerState.Paused ? "#fc6" : "#8f8";
                sb.Append(owner ? "> " : "   ").Append("<b>").Append(layer).Append("</b>  <color=").Append(color).Append('>').Append(state).Append("</color>");
                if (r.IsActive && r.Task != null)
                {
                    sb.Append("  ").Append(r.Task.Id);
                    var top = r.Top;
                    var step = r.CurrentStep;
                    if (top != null && step != null) sb.Append("  #").Append(top.Index).Append(" <color=#8cf>").Append(step.Location).Append("</color> ").Append(step.Source);
                    if (owner && r.WaitReason != null) sb.Append("\n      wait: ").Append(r.WaitReason);
                    if (r.BufferedSignalCount > 0) sb.Append("\n      <color=#fc6>buffered signals: ").Append(r.BufferedSignalCount).Append("</color>");
                }
                sb.Append('\n');
            }

            // H: voice — current line, clip length, subtitle speed, mouth opening, pacing multiplier.
            var lp = d.actor != null ? d.actor.linePlayer : null;
            if (lp != null)
            {
                if (lipSync == null && d.actor != null) lipSync = d.actor.GetComponentInChildren<DeskSide.Avatar.LipSyncDriver>(true);
                float mouth = lipSync != null ? Mathf.Max(lipSync.GetWeight(0), lipSync.GetWeight(4)) : 0f;
                sb.Append("Voice: ").Append(lp.IsPlaying ? "<b>" + lp.CurrentLineId + "</b>" : "<color=#888>idle</color>")
                  .Append("  clip ").Append(lp.CurrentAudioSeconds.ToString("0.0")).Append(" s  subs ")
                  .Append(lp.CurrentCharsPerSecond.ToString("0.0")).Append(" c/s  mouth ").Append(mouth.ToString("0.00"))
                  .Append("  pace x").Append(DialoguePacing.Current.speed.ToString("0.0#")).Append('\n');
            }

            // P3a: clock rules
            var clock = d.Clock;
            if (clock != null)
            {
                sb.Append("Clock rule: ").Append(clock.IsFrozen ? "<color=#f88>" : "<color=#8f8>").Append(clock.Describe()).Append("</color>")
                  .Append("  <color=#aaa>last: ").Append(clock.LastAction).Append("</color>\n");
            }
            // R2-P1: bedtime count (Day 1-2) and the wrist band's time source.
            if (d.Core != null && d.Core.Bedtime.Current != BedtimeCurfew.Phase.Off)
                sb.Append("Bedtime: <color=#fc6>").Append(d.Core.Bedtime.Describe()).Append("</color>\n");
            sb.Append("Wrist: <color=#aaa>").Append(FarmSide.Finale.WristTag.TimeSource).Append("</color>\n");

            var planner = d.Planner;
            var actor = d.actor;
            var daily = d.Daily;
            bool useDaily = d.RoutineMode == "daily" && daily != null;
            sb.Append("Activity: <b>").Append(actor.CurrentActivity ?? "-").Append("</b>   routine <color=#aaa>[").Append(d.RoutineMode).Append("]</color>: ")
              .Append(useDaily ? daily.CurrentActivity ?? "-" : planner.CurrentActivity ?? "-")
              .Append(" (").Append(useDaily ? daily.Reason : planner.Reason).Append(')');
            if (useDaily && daily.Inviting) sb.Append(" <color=#fc6>inviting</color>");
            if (useDaily && daily.LastCandidates.Length > 0) sb.Append("\n  <color=#aaa>picked from: ").Append(daily.LastCandidates).Append("</color>");
            if (!useDaily && planner.CurrentEntry != null)
            {
                sb.Append("\n  slot ").Append(planner.CurrentEntry);
                float left = d.SlotSecondsLeft;
                if (!float.IsNaN(left)) sb.Append("  left ").Append(Mathf.FloorToInt(left / 60f)).Append(':').Append(Mathf.FloorToInt(left % 60f).ToString("00"));
            }
            float dist = actor.PlayerDistance;
            sb.Append("\nNPC: move ").Append(actor.MoveStatus).Append(" · follow ").Append(actor.IsFollowing ? "on" : "off")
              .Append(" · player ").Append(float.IsInfinity(dist) ? "-" : dist.ToString("0.0") + " m")
              .Append(" · sees ").Append(d.SeesPlayerRaw ? "yes" : "no")
              .Append(" · sees her ").Append(d.PlayerSeesNpc ? "yes" : "no")
              .Append("\nFace: ").Append(d.Face.Current).Append(" · talk d <b>").Append(d.State.TalkDistance.ToString("0.00"))
              .Append(" m</b> <color=#aaa>(affection + control; frontal ").Append(d.State.TalkFrontal.ToString("0.00")).Append(")</color>")
              .Append(" · humming ").Append(d.State.Humming ? "yes" : "no")
              .Append("\nZones: ").Append(d.State.PlayerZones.Count == 0 ? "-" : string.Join(", ", d.State.PlayerZones))
              .Append(" · holding: ").Append(d.HeldItems.Count == 0 ? "-" : string.Join(", ", d.HeldItems));
            AppendChase(d);
            AppendMainLine(d);
            AppendSocial(d);
            GUILayout.Label(sb.ToString(), style);

            // P1: phase, identity, derived values
            var st = d.State;
            var run = FarmSide.Story.Identity.SunshineRegistry.Instance;
            sb.Clear();
            sb.Append("<b>State</b> <color=#aaa>phase</color> ").Append(st.Phase)
              .Append("   <color=#aaa>you are</color> #").Append(run.CurrentIndex).Append(' ').Append(run.CurrentName)
              .Append(" <color=#aaa>(deaths tea ").Append(run.TeaDeaths).Append(" / chase ").Append(run.Chase1Deaths)
              .Append(" / finale ").Append(run.FinaleDeaths).Append(")</color>\n")
              .Append("mood <b>").Append(st.Mood.ToString("0.0")).Append("</b> (").Append(st.MoodExpression).Append(")")
              .Append(" · P <b>").Append(st.CheckP.ToString("0.00")).Append("</b>")
              .Append(" · control tier <b>").Append((int)st.Tier).Append(' ').Append(NpcKeys.TierName(st.Tier)).Append("</b>")
              .Append(" <color=#aaa>(death caps ").Append(d.Settings.controlCapOnDeath.ToString("0")).Append(" / ").Append(d.Settings.anxietyCapOnDeath.ToString("0")).Append(")</color>")
              .Append(" · sleep ").Append(st.WantsSleep ? "<color=#8cf>wanted</color>" : "no")
              .Append(" · caught ").Append(st.CaughtCount);
            GUILayout.Label(sb.ToString(), style);

            // Stat bars
            GUILayout.Label("<b>Stats</b>", style);
            for (int i = 0; i < NpcStateModel.StatCount; i++)
            {
                var stat = (NpcStat)i;
                float v = d.State.Get(stat);
                GUILayout.BeginHorizontal();
                GUILayout.Label((i == selectedStat ? "<color=#ff8>> " : "   ") + NpcKeys.Stats[i] + (i == selectedStat ? "</color>" : ""), style, GUILayout.Width(130));
                var rect = GUILayoutUtility.GetRect(220f, fontSize + 2f, GUILayout.Width(220));
                GUI.color = new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = BarColor(stat, v);
                GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(v / 100f), rect.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUILayout.Label(v.ToString("0.0"), style, GUILayout.Width(50));
                GUILayout.EndHorizontal();
            }

            // Flags
            sb.Clear();
            sb.Append("<b>Flags</b> <color=#aaa>(Shift+n)</color>\n");
            for (int i = 0; i < NpcStateModel.FlagCount; i++)
            {
                var flag = (NpcFlag)i;
                bool on = d.State.GetFlag(flag);
                bool? forced = d.State.GetOverride(flag);
                sb.Append("  ").Append(i + 1).Append(' ').Append(NpcKeys.Flags[i]).Append("  ")
                  .Append(on ? "<color=#8f8>ON</color>" : "<color=#888>off</color>");
                if (forced != null) sb.Append("  <color=#fc6>(forced)</color>");
                sb.Append('\n');
            }
            GUILayout.Label(sb.ToString(), style);

            // P3a: recent rewards
            if (d.Rewards != null)
            {
                sb.Clear();
                sb.Append("<b>Rewards</b> <color=#aaa>(last ").Append(RewardBook.RecentCapacity).Append(")</color>\n");
                var recent = d.Rewards.Recent;
                if (recent.Count == 0) sb.Append("  <color=#888>-</color>\n");
                for (int i = recent.Count - 1; i >= 0; i--)
                    sb.Append("  <color=#aaa>").Append(recent[i].Time.ToString("0.0")).Append("s</color>  ").Append(recent[i].Source)
                      .Append(" -> <color=#bfb>").Append(recent[i].Change).Append("</color>\n");
                GUILayout.Label(sb.ToString(), style);
            }

            // Other blackboard keys (the mirrored ones are shown above)
            sb.Clear();
            sb.Append("<b>Blackboard</b> <color=#aaa>(script keys)</color>\n");
            foreach (var kv in d.Board.Snapshot())
            {
                if (NpcKeys.IsOwned(kv.Key) && kv.Key != NpcKeys.Hour) continue;
                sb.Append("  ").Append(kv.Key).Append(" = <color=#bfb>").Append(kv.Value.ToLiteral()).Append("</color>\n");
            }
            GUILayout.Label(sb.ToString(), style);
        }

        /// <summary>D3-D: find / check timers (real s), the task board lines, the current social session (stalk seen timer).</summary>
        void AppendSocial(NpcDirector d)
        {
            if (d.Social == null) return;
            sb.Append("\nSocial: ").Append(d.Social.Describe());
        }

        /// <summary>D3-C: danger tea stage and the 10 s offer countdown, did.alarm / did.chase1_done, pending Chase 1 restart.</summary>
        void AppendMainLine(NpcDirector d)
        {
            if (d.MainLine == null) return;
            sb.Append("\nMain line: ").Append(d.MainLine.Describe());
        }

        /// <summary>D3-B: chase state, last seen, Anxiety tier / gait, real speeds, catch timer, estate.</summary>
        void AppendChase(NpcDirector d)
        {
            var world = d.Chase;
            if (world == null) return;
            var chase = d.Core.Chase;
            var s = world.Settings;
            sb.Append("\nSpeed: her <b>").Append(world.MeasuredSpeed.ToString("0.00")).Append("</b> m/s · player <b>")
              .Append(world.PlayerSpeed.ToString("0.00")).Append("</b> m/s <color=#aaa>(playerRefSpeed ")
              .Append(s.playerRefSpeed.ToString("0.0#")).Append(")</color>");
            if (!chase.IsActive)
            {
                sb.Append("\nChase: <color=#888>off</color>");
                return;
            }
            float anxiety = world.Anxiety;
            sb.Append("\nChase: <color=#f88><b>").Append(chase.State).Append("</b></color> ").Append(chase.StateSeconds.ToString("0.0"))
              .Append(" s · cause ").Append(chase.Cause).Append(" · to ").Append(chase.TargetLabel)
              .Append(chase.Looking ? " <color=#fc6>(looking around)</color>" : "")
              .Append("\n  sees ").Append(chase.SeesPlayer ? "<color=#8f8>yes</color>" : "no")
              .Append(" · unseen ").Append(chase.Unseen.ToString("0.0")).Append('/').Append(s.loseSightSeconds.ToString("0.#"))
              .Append(" s · catch <b>").Append(chase.CatchHeld.ToString("0.00")).Append('/').Append(chase.CatchHold.ToString("0.00"))
              .Append("</b> s · in estate ").Append(world.PlayerInEstate ? "yes" : "<color=#fc6>no</color>")
              .Append("\n  last seen ").Append(chase.HasLastSeen ? chase.LastSeenPos.ToString("F1") : "-")
              .Append("\n  anxiety ").Append(anxiety.ToString("0")).Append(" -> tier ").Append(ChaseGaitTable.Describe(chase.Tier))
              .Append(" · gait <b>").Append(chase.Gait).Append("</b>")
              .Append(chase.TargetSpeed > 0f ? " target " + chase.TargetSpeed.ToString("0.00") + " m/s · rate x" + world.Rate.ToString("0.00") : "")
              .Append(" <color=#aaa>(clip est jog ").Append(world.JogClipEstimate.ToString("0.0")).Append(" / run ")
              .Append(world.RunClipEstimate.ToString("0.0")).Append(d.actor.motor != null && !d.actor.motor.CanJog ? ", no Jog state: Run" : "")
              .Append(")</color>");
            if (chase.Pacing)
            {
                var pacer = chase.Pacer;
                var p = s.pacing;
                sb.Append("\n  pace <b>").Append(pacer.Mode).Append("</b> x").Append(pacer.Ratio.ToString("0.00"))
                  .Append(" · ").Append(p.difficulty)
                  .Append(" · dist ").Append(world.PlayerDistance.ToString("0.0")).Append(" m")
                  .Append(" · near ").Append(pacer.NearTime.ToString("0.0")).Append('/').Append(p.MercyAfter.ToString("0.#"))
                  .Append(" s · burst in ").Append(chase.NextBurstIn.ToString("0.0")).Append(" s");
            }
        }

        static Color BarColor(NpcStat stat, float v)
        {
            switch (stat)
            {
                case NpcStat.Suspicion:
                case NpcStat.Detection:
                case NpcStat.Control:
                    return Color.Lerp(new Color(0.9f, 0.8f, 0.3f), new Color(0.95f, 0.25f, 0.2f), v / 100f);
                case NpcStat.Affection:
                case NpcStat.Anxiety:
                    return Color.Lerp(new Color(1f, 0.7f, 0.8f), new Color(0.9f, 0.3f, 0.55f), v / 100f);
                case NpcStat.Hunger:
                    return Color.Lerp(new Color(0.5f, 0.8f, 0.4f), new Color(0.95f, 0.5f, 0.2f), v / 100f);
                default:
                    return new Color(0.35f, 0.7f, 1f);
            }
        }
#endif

    }
}
