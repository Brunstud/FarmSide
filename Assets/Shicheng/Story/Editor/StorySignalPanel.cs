using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmSide.Story.Identity;
using FarmSide.Story.Runtime;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// P0 wrap-up: FarmSide/Debug/Story Signal Panel. Walk Day 1 / Day 2 by hand before the teammates' signals exist.
    /// Works in Play mode (StoryGameplay and SandboxGameplay) through <see cref="StoryDebugController"/>:
    ///   Waiting   - what each director layer waits for (wait_signal / lesson expect / receive patterns incl. a|b,
    ///               wait_until conditions, lead require, wait_player, wait_hour) with one button per way to satisfy it;
    ///               wildcard parameters are editable; seen.* / held.* keys become the signals that record them.
    ///   Advance   - Skip Current Step (satisfy and continue), Auto Advance after N s, Jump To Task.
    ///   Held      - held.* check boxes (item_pickup / item_drop).
    ///   Signals   - every signal of every .story (file -> task), searchable, one click to send.
    ///   Log       - last 50 signals with their source (panel / scene / system).
    ///   State     - P1: one slider per stat (direct, forced write), mood / P / control tier, the identity run and
    ///               "simulate death" buttons (Tea / Chase1 / Finale -&gt; DeathCoordinator.Die, D3-A).
    /// </summary>
    public sealed class StorySignalPanel : EditorWindow
    {
        const string StoryRoot = "Assets/Shicheng";

        [MenuItem("FarmSide/Debug/Story Signal Panel", false, 2000)]
        static void Open() => GetWindow<StorySignalPanel>("Story Signals").Show();

        Vector2 scroll;
        string search = "";
        bool showWaiting = true, showAdvance = true, showHeld = true, showSignals = true, showLog = true, showState = true, showMainLine = true, showSocial = true;
        string setKey = "day", setValue = "3";
        int dayIndex;
        double refreshCheckpoints;
        string checkpointNotice;
        List<CheckpointLibrary.Entry> checkpointEntries = new List<CheckpointLibrary.Entry>();
        HashSet<string> checkpointStars = new HashSet<string>();
        bool prepareJump = true;
        int jumpIndex;
        int chaseCause;   // D3-B: 0 = Tea, 1 = Chase1
        string customSignal = "";
        SignalCatalog diskCatalog;
        double scannedAt;
        readonly Dictionary<string, string> edits = new Dictionary<string, string>();
        readonly HashSet<string> collapsedFiles = new HashSet<string>();
        GUIStyle wrap, small;

        void OnEnable() => Rescan();

        void OnInspectorUpdate()
        {
            if (Application.isPlaying) Repaint();
        }

        void Rescan()
        {
            var files = new List<KeyValuePair<string, string>>();
            if (Directory.Exists(TtsDisk.ScriptDirectory))
                foreach (var f in Directory.GetFiles(TtsDisk.ScriptDirectory, "*.story").OrderBy(x => x, StringComparer.Ordinal))
                {
                    string path = f.Replace('\\', '/');
                    files.Add(new KeyValuePair<string, string>(Path.GetFileName(path), File.ReadAllText(path)));
                }
            diskCatalog = SignalCatalog.Scan(files);
            scannedAt = EditorApplication.timeSinceStartup;
        }

        NpcDirector probedDirector;
        double nextProbe;

        /// <summary>
        /// The controller to drive. StoryDebugController.Instance is a static set in OnEnable and cleared in OnDisable, so it is
        /// null whenever the controller was disabled / re-enabled or another one took over. Fall back to the NpcDirector in the
        /// scene (probed every 0.5 s, inactive ones included) and attach a controller if it has none (Editor / Development Build only).
        /// </summary>
        StoryDebugController Resolve(out string why)
        {
            why = "";
            if (!Application.isPlaying) return null;
            var c = StoryDebugController.Instance;
            if (c != null && c.Ready) return c;
            if (probedDirector == null || EditorApplication.timeSinceStartup >= nextProbe)
            {
                probedDirector = UnityEngine.Object.FindFirstObjectByType<NpcDirector>(FindObjectsInactive.Include);
                nextProbe = EditorApplication.timeSinceStartup + 0.5;
            }
            var d = probedDirector;
            if (d == null)
            {
                bool npc = UnityEngine.Object.FindFirstObjectByType<NPCMotor>(FindObjectsInactive.Include) != null;
                why = npc ? "NPC found but no NpcDirector yet (waiting for the menu / sandbox start; SandboxAutoDirector binds one after 3 frames when there is no menu flow)"
                          : "No NPC in scene (open Shicheng_NPC, or use Open All Scenes)";
                return null;
            }
            if (!d.gameObject.activeInHierarchy) { why = $"NpcDirector '{d.name}' found but its GameObject is inactive"; return null; }
            if (d.Core == null) { why = $"Director '{d.name}' found but Core is null (the director has not started: enabled = {d.enabled})"; return null; }
            var found = d.GetComponent<StoryDebugController>();
            if (found == null) found = StoryDebugController.Attach(d);
            if (found == null || !found.isActiveAndEnabled) { why = $"Director '{d.name}' found but its StoryDebugController is disabled"; return null; }
            return found;
        }

        void Styles()
        {
            if (wrap != null) return;
            wrap = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true };
            small = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, richText = true };
        }

        void OnGUI()
        {
            Styles();
            var c = Resolve(out string why);
            bool live = Application.isPlaying && c != null && c.Ready;

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(live ? $"Director: {c.director.name} · layer {c.Core.ActiveLayer}" : Application.isPlaying ? "Play mode: " + why : "Enter Play mode (Story or Sandbox) to send signals.", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Rescan .story", EditorStyles.toolbarButton)) Rescan();
            }
            if (live && !string.IsNullOrEmpty(c.LastNotice)) EditorGUILayout.LabelField(c.LastNotice, small);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            showWaiting = Section(showWaiting, "正在等待 Waiting");
            if (showWaiting) DrawWaiting(c, live);
            showAdvance = Section(showAdvance, "推进 Advance");
            if (showAdvance) DrawAdvance(c, live);
            showHeld = Section(showHeld, "手持物 Held");
            if (showHeld) DrawHeld(c, live);
            showState = Section(showState, "状态 State");
            if (showState) DrawState(c, live);
            showMainLine = Section(showMainLine, "主线 Main Line (D3-C)");
            if (showMainLine) DrawMainLine(c, live);
            showSocial = Section(showSocial, "找人 / 委托 Day 3 Social (D3-D)");
            if (showSocial) DrawSocial(c, live);
            showSignals = Section(showSignals, "全部信号 All signals");
            if (showSignals) DrawSignals(c, live);
            showLog = Section(showLog, "Signal Log（最近 30 条 · 来源）");
            if (showLog) DrawLog();
            EditorGUILayout.EndScrollView();
        }

        static bool Section(bool open, string title)
        {
            EditorGUILayout.Space(4);
            return EditorGUILayout.BeginFoldoutHeaderGroup(open, title) & EndHeader();
        }

        static bool EndHeader()
        {
            EditorGUILayout.EndFoldoutHeaderGroup();
            return true;
        }

        // ------------------------------------------------------------------ waiting

        void DrawWaiting(StoryDebugController c, bool live)
        {
            if (!live) { EditorGUILayout.HelpBox("Not playing.", MessageType.None); return; }
            var needs = c.Needs();
            if (needs.Count == 0) EditorGUILayout.LabelField("No active task.", small);
            foreach (var n in needs)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    string head = $"<b>[{n.Layer.ToString().ToLowerInvariant()}{(n.Paused ? ", paused" : "")}] {n.TaskId}</b>  <color=#888888>{n.Location}</color>";
                    EditorGUILayout.LabelField(head, wrap);
                    EditorGUILayout.LabelField($"<i>{Escape(n.Source)}</i>", small);
                    if (n.IsWaiting) EditorGUILayout.LabelField($"waits for: <b>{Escape(n.What)}</b>", wrap);
                    if (!string.IsNullOrEmpty(n.Reason)) EditorGUILayout.LabelField(Escape(n.Reason), small);

                    for (int i = 0; i < n.Actions.Count; i++) DrawAction(c, n.Actions[i], n.Satisfy.Contains(n.Actions[i]));

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUI.enabled = n.CanSatisfy;
                        if (GUILayout.Button(n.CanSatisfy ? "Satisfy all (" + n.Satisfy.Count + ")" : "Satisfy all (n/a)", GUILayout.Width(150)))
                            foreach (var a in n.Satisfy) c.Perform(a, Edited(a));
                        GUI.enabled = true;
                        if (!n.IsWaiting) EditorGUILayout.LabelField("not a wait (walking / talking / timer): use Skip", small);
                    }
                }
            }
        }

        void DrawAction(StoryDebugController c, WaitAction a, bool needed)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                string mark = needed ? "★ " : "   ";
                if (a.Kind == WaitActionKind.Signal && a.FromPattern)
                {
                    string key = a.Signal;
                    if (!edits.TryGetValue(key, out var text)) text = a.Signal;
                    GUILayout.Label(mark, GUILayout.Width(18));
                    edits[key] = EditorGUILayout.TextField(text);
                    if (GUILayout.Button("Send", GUILayout.Width(60))) c.Perform(a, edits[key]);
                    GUILayout.Label(RealTag(a.Signal), small, GUILayout.Width(90));
                }
                else
                {
                    GUILayout.Label(mark, GUILayout.Width(18));
                    if (GUILayout.Button(a.Label, EditorStyles.miniButtonLeft)) c.Perform(a);
                    GUILayout.Label(Kind(a), small, GUILayout.Width(70));
                    GUILayout.Label(RealTag(a.Signal), small, GUILayout.Width(90));
                }
            }
        }

        /// <summary>G: "real: Yunfan" when a teammate's code raises the signal (the button is only a debug shortcut then).</summary>
        static string RealTag(string signal)
        {
            if (string.IsNullOrEmpty(signal)) return "";
            string owner = TeammateSignals.OwnerOf(signal);
            return owner != null ? "real: " + owner : "";
        }

        string Edited(WaitAction a) => a.Kind == WaitActionKind.Signal && a.FromPattern && edits.TryGetValue(a.Signal, out var s) ? s : null;

        static string Kind(WaitAction a)
        {
            switch (a.Kind)
            {
                case WaitActionKind.Signal: return a.Key != null ? "← " + a.Key : "signal";
                case WaitActionKind.SetKey: return a.SystemWrite ? "debug write" : "set key";
                case WaitActionKind.TeleportPlayer: return "teleport";
                default: return "clock";
            }
        }

        // ------------------------------------------------------------------ advance

        int seekDay = 1, stageIndex;
        string seekTime = "08:30", stageNotice;
        readonly HashSet<string> assumedStages = new HashSet<string>();

        void DrawStages(Director core)
        {
            var rows = core.Timeline?.Rows;
            if (rows == null || rows.Count == 0) return;
            EditorGUILayout.LabelField("Set Time", EditorStyles.boldLabel);
            seekDay = Mathf.Max(1, EditorGUILayout.IntField("Day",seekDay));
            seekTime = EditorGUILayout.TextField("HH:MM",seekTime);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!StageTimeline.TryMinute(seekTime, out int minute)))
                    if (GUILayout.Button("Set Time")) stageNotice = core.SeekToTime(seekDay, minute / 60f, TimeSource.Debug);
                if (GUILayout.Button("Skip Today")) stageNotice = core.SkipToNextMorning();
            }
            stageIndex = EditorGUILayout.Popup("Stage",Mathf.Clamp(stageIndex,0,rows.Count-1),rows.Select(s =>
                $"D{s.Day} {StoryClock.Format(s.Hour)}  {s.Label}" + (s.WorldDeps.Length>0 ? " ⚠" : "")).ToArray());
            var stage = rows[stageIndex];
            bool exact = checkpointEntries.Any(e => e.taskId == stage.Task && e.hasSnapshot && !e.expired);
            EditorGUILayout.LabelField(exact ? "exact" : "approx", stage.WorldDeps.Length>0 ? "⚠ "+stage.WorldDeps : "");
            bool assume = EditorGUILayout.Toggle("Assume occurred",assumedStages.Contains(stage.Id));
            if (assume) assumedStages.Add(stage.Id); else assumedStages.Remove(stage.Id);
            if (assume) EditorGUILayout.LabelField(string.Join(", ",core.Assumptions(stage)),EditorStyles.wordWrappedLabel);
            core.ApplySkippedRewards = EditorGUILayout.Toggle("Apply skipped rewards",core.ApplySkippedRewards);
            if (GUILayout.Button("Enter")) stageNotice = core.EnterStage(stage.Id,assume);
            if (!string.IsNullOrEmpty(stageNotice)) EditorGUILayout.HelpBox(stageNotice,MessageType.Info);
        }

        void DrawAdvance(StoryDebugController c, bool live)
        {
            GUI.enabled = live;
            // Debug-lite: routine switch (default Off in Sandbox), interrupt, follow mode.
            if (live) EditorGUILayout.LabelField($"<b>Mode</b> {c.ModeText}", wrap);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = live && !c.FollowMode;
                bool routine = GUILayout.Toggle(live && c.RoutineOn, live && c.RoutineOn ? "Routine: On" : "Routine: Off", EditorStyles.miniButtonLeft);
                if (live && routine != c.RoutineOn) c.SetRoutine(routine);
                if (GUILayout.Button("Interrupt Routine", EditorStyles.miniButtonMid)) c.InterruptRoutine();
                GUI.enabled = live;
                bool follow = GUILayout.Toggle(live && c.FollowMode, live && c.FollowMode ? "Follow Mode: On" : "Follow Mode: Off", EditorStyles.miniButtonRight);
                if (live && follow != c.FollowMode) c.SetFollowMode(follow);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Skip Current Step (satisfy & continue)")) c.SkipCurrent();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                bool auto = EditorGUILayout.ToggleLeft("Auto Advance after", live && c.autoAdvance, GUILayout.Width(130));
                float delay = EditorGUILayout.FloatField(live ? c.autoDelay : 2f, GUILayout.Width(40));
                GUILayout.Label("s", GUILayout.Width(12));
                if (live)
                {
                    c.autoAdvance = auto;
                    c.autoDelay = Mathf.Max(0f, delay);
                    if (auto) GUILayout.Label($"current wait: {c.AutoWaited:0.0} s", small);
                }
            }

            // R1: free-time block controls (also offered as buttons under "Waiting").
            string free = live ? c.FreeTimeId : "";
            if (!string.IsNullOrEmpty(free))
            {
                var w = c.FreeTimeWindow;
                EditorGUILayout.LabelField($"<b>Free time</b> {Escape(free)}: {(w != null ? Escape(w.DescribeLeft()) : "-")}", wrap);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("End free time early (found)")) c.EndFreeTime(false);
                    if (GUILayout.Button("Jump to its end (time-out)")) c.EndFreeTime(true);
                }
            }

            // R2-P1: the Day 1-2 bedtime count and the wrist band's time source.
            if (live)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"<b>Bedtime</b> {Escape(c.BedtimeStatus)}", wrap);
                    GUI.enabled = c.BedtimeRunning;
                    if (GUILayout.Button("Next stage", GUILayout.Width(90))) c.SkipBedtimeStage();
                    GUI.enabled = true;
                }
                EditorGUILayout.LabelField($"<b>Wrist</b> {Escape(c.WristStatus)}", wrap);
            }

            if (live)
            {
                DrawStages(c.Core);
                if (GUILayout.Button("Test daytime bed prompt (ignores bedSkip)") && !c.OpenDaytimeRest())
                    stageNotice = "Available only during Story daytime (Days 1-2).";
            }
            EditorGUILayout.LabelField("Jump To Checkpoint", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(CheckpointLibrary.Status, wrap);
            EditorGUILayout.LabelField("Auto Advance 从头跑一遍会录满", wrap);
            if (live)
            {
                if (EditorApplication.timeSinceStartup >= refreshCheckpoints)
                {
                    refreshCheckpoints = EditorApplication.timeSinceStartup + 1;
                    checkpointEntries = CheckpointLibrary.List();
                    checkpointStars = CheckpointLibrary.FavoriteTasks();
                }
                var orderedDays = checkpointEntries.Select(e => e.day).Distinct().ToArray();
                dayIndex = Mathf.Clamp(dayIndex, 0, Math.Max(0, orderedDays.Length - 1));
                if (orderedDays.Length != 0)
                {
                    dayIndex = EditorGUILayout.Popup("Day", dayIndex, orderedDays.Select(d => d > 0 ? $"Day {d}" : "Other").ToArray());
                    var entries = checkpointEntries.Where(e => e.day == orderedDays[dayIndex]).ToArray();
                    var names = entries.Select(e => CheckpointLibrary.EntryLabel(e, checkpointStars.Contains(e.taskId))).ToArray();
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        jumpIndex = EditorGUILayout.Popup(Mathf.Clamp(jumpIndex, 0, entries.Length - 1), names);
                        string id = entries[jumpIndex].taskId;
                        if (GUILayout.Button("Jump", GUILayout.Width(60))) c.JumpTo(id, prepareJump);
                        if (GUILayout.Button(checkpointStars.Contains(id) ? "★" : "☆", GUILayout.Width(32)))
                        {
                            CheckpointLibrary.ToggleFavorite(id);
                            refreshCheckpoints = 0;
                        }
                    }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Save snapshot now"))
                    {
                        checkpointNotice = CheckpointLibrary.SaveCurrent() ? "Checkpoint saved." : "No active story checkpoint.";
                        refreshCheckpoints = 0;
                    }
                    if (GUILayout.Button("Open checkpoint folder")) checkpointNotice = CheckpointLibrary.OpenFolder();
                }
                if (!string.IsNullOrEmpty(checkpointNotice)) EditorGUILayout.LabelField(checkpointNotice, wrap);
            }
            prepareJump = EditorGUILayout.ToggleLeft("prepare: earlier tasks of the file count as done, later ones reset, its 'when' made true", prepareJump);
            using (new EditorGUILayout.HorizontalScope())
            {
                customSignal = EditorGUILayout.TextField("Send any signal", customSignal);
                if (GUILayout.Button("Send", GUILayout.Width(60))) c.Raise(customSignal);
            }
            GUI.enabled = true;
        }

        // ------------------------------------------------------------------ held

        void DrawHeld(StoryDebugController c, bool live)
        {
            var items = new SortedSet<string>(StringComparer.Ordinal);
            if (diskCatalog != null)
                foreach (var u in diskCatalog.Uses)
                {
                    if (u.Key != null && u.Key.StartsWith(SignalMemory.HeldPrefix, StringComparison.Ordinal)) items.Add(u.Key.Substring(SignalMemory.HeldPrefix.Length));
                    foreach (var prefix in new[] { SignalMemory.PickupPrefix, SignalMemory.DropPrefix })
                        if (u.Signal.StartsWith(prefix, StringComparison.Ordinal) && !SignalPattern.HasWildcard(u.Signal))
                            items.Add(SignalMemory.ToKeyPart(u.Signal.Substring(prefix.Length)));
                }
            foreach (var id in ItemCatalogIds()) items.Add(id);
            if (live)
                foreach (var kv in c.Core.Board.Snapshot())
                    if (kv.Key.StartsWith(SignalMemory.HeldPrefix, StringComparison.Ordinal)) items.Add(kv.Key.Substring(SignalMemory.HeldPrefix.Length));
            items.Remove(null);
            if (items.Count == 0) { EditorGUILayout.LabelField("No held.* keys or items yet.", small); return; }

            GUI.enabled = live;
            int col = 0;
            EditorGUILayout.BeginHorizontal();
            foreach (var id in items)
            {
                bool now = live && c.Core.Board.GetBool(SignalMemory.HeldPrefix + id);
                bool next = EditorGUILayout.ToggleLeft(id, now, GUILayout.Width(160));
                if (live && next != now) c.SetHeld(id, next);
                if (++col % 3 == 0) { EditorGUILayout.EndHorizontal(); EditorGUILayout.BeginHorizontal(); }
            }
            EditorGUILayout.EndHorizontal();
            GUI.enabled = true;
        }

        /// <summary>B2: item ids of the ItemCatalog asset(s) (receive / hold), so the held list covers them too.</summary>
        static IEnumerable<string> ItemCatalogIds()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:ItemCatalog", new[] { StoryRoot }))
            {
                var cat = AssetDatabase.LoadAssetAtPath<ItemCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (cat == null) continue;
                foreach (var e in cat.items)
                    if (e != null && !string.IsNullOrEmpty(e.id)) yield return e.id;
            }
        }

        // ------------------------------------------------------------------ P1: state

        void DrawState(StoryDebugController c, bool live)
        {
            if (!live || c.director.State == null) { EditorGUILayout.HelpBox("Not playing.", MessageType.None); return; }
            var d = c.director;
            var st = d.State;
            EditorGUILayout.LabelField(
                $"phase <b>{st.Phase}</b> · mood <b>{st.Mood:0.0}</b> ({st.MoodExpression}) · P <b>{st.CheckP:0.00}</b> · control tier <b>{(int)st.Tier} {NpcKeys.TierName(st.Tier)}</b> · sleep {(st.WantsSleep ? "wanted" : "no")} · routine [{d.RoutineMode}]",
                wrap);

            // D3-A: day / clock / sleep window / death caps
            float hour = d.CurrentHour;
            bool free = st.Phase == StatPhase.Free;
            EditorGUILayout.LabelField(
                $"D3-A · day <b>{d.Board.GetInt(SleepRules.DayKey, 1)}</b> (settled {d.Days.SettledDay}) · <b>{StoryClock.Format(hour)}</b> · " +
                $"clock {(d.ClockSpeedNow > 0f ? $"<b>{d.ClockSpeedNow:0.##}</b> min/s" : "<b>stopped</b>")} (flow {StoryClock.FlowMinutesPerSecond:0.##}) · " +
                $"bed {(free ? (SleepRules.InFreeSleepWindow(hour) ? $"<b>can sleep</b> ({SleepRules.FreeWindowLabel})" : $"not tired ({SleepRules.FreeWindowLabel})") : "Day 1-2 rules")} · " +
                $"control <b>{st.Get(NpcStat.Control):0}</b>/cap {d.Settings.controlCapOnDeath:0} · anxiety <b>{st.Get(NpcStat.Anxiety):0}</b>/cap {d.Settings.anxietyCapOnDeath:0}",
                wrap);
            using (new EditorGUILayout.HorizontalScope())
            {
                bool blocked = EditorGUILayout.ToggleLeft("Sleep Blocked", d.SleepBlocked, GUILayout.Width(110));
                if (blocked != d.SleepBlocked) d.SleepBlocked = blocked;
                if (GUILayout.Button("跳到 17:59", GUILayout.Width(80))) d.DebugSetHour(SleepRules.FreeSleepFrom - 0.5f / 60f);
                if (GUILayout.Button("跳到 04:59", GUILayout.Width(80))) d.DebugSetHour(SleepRules.FreeSleepUntil - 0.5f / 60f);
                // F2b: the real bed raises player_in_bed:<story day>, so does the button
                if (GUILayout.Button("player_in_bed", GUILayout.Width(100))) c.Raise(SignalMemory.SignalInBed + ":" + d.Board.GetInt(SleepRules.DayKey, 1));
            }
            for (int i = 0; i < NpcStateModel.StatCount; i++)
            {
                var stat = (NpcStat)i;
                float v = st.Get(stat);
                float next = EditorGUILayout.Slider(NpcKeys.Stats[i] + (NpcKeys.OnlyGrows(stat) ? " ↑" : ""), v, 0f, 100f);
                if (Mathf.Abs(next - v) > 0.001f) { c.BeforeStart(); d.SetStat(stat, next); }
            }
            EditorGUILayout.LabelField("↑ = only grows within one identity (the slider forces it anyway). Day 1-2: only the story writes them.", small);

            EditorGUILayout.Space(2);
            var run = SunshineRegistry.Instance;
            var pred = string.Join(", ", run.Predecessors.Select(r => $"#{r.Index} {r.Name} ({r.Cause})"));
            var hist = run.History.Count == 0 ? "-" : string.Join(", ", run.History.Select(r => $"#{r.Index} {r.Name} ({r.Cause})"));
            EditorGUILayout.LabelField($"You are <b>#{run.CurrentIndex} {run.CurrentName}</b> · seed {run.Seed}", wrap);
            EditorGUILayout.LabelField($"Before you: {pred}, #4 {SunshineIdentity.FixedName}\nDied this run: {hist}", small);
            EditorGUILayout.LabelField(IdentityBindings.GraveyardConnected
                ? $"Graveyard connected: {IdentityBindings.GravesPlaced} grave(s), {IdentityBindings.MemorialNames} on the memorial."
                : "No graveyard registered (graves are added when one registers).", small);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Set key", GUILayout.Width(60));
                setKey = EditorGUILayout.TextField(setKey, GUILayout.Width(120));
                GUILayout.Label("=", GUILayout.Width(12));
                setValue = EditorGUILayout.TextField(setValue, GUILayout.Width(80));
                if (GUILayout.Button("Set", GUILayout.Width(50)) && !string.IsNullOrWhiteSpace(setKey))
                {
                    var v = StoryValue.TryParseLiteral(setValue.Trim(), out var parsed) ? parsed : StoryValue.From(setValue);
                    c.BeforeStart();
                    d.Board.Set(setKey.Trim(), v);
                }
                GUILayout.Label("e.g. day = 3 (free mode)", small);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("模拟死亡 Simulate death:", GUILayout.Width(150));
                if (GUILayout.Button("Tea")) { c.BeforeStart(); d.SimulateDeath(DeathCause.Tea); }
                if (GUILayout.Button("Chase1")) { c.BeforeStart(); d.SimulateDeath(DeathCause.Chase1); }
                if (GUILayout.Button("Finale")) { c.BeforeStart(); d.SimulateDeath(DeathCause.Finale); }
            }

            // D3-B: the chase core (Anxiety slider above picks the gait tier: 0-33 / 34-66 / 67-99 / 100).
            var chase = d.Core.Chase;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("追逐 Chase (D3-B):", GUILayout.Width(150));
                chaseCause = EditorGUILayout.Popup(chaseCause, new[] { "Tea", "Chase1" }, GUILayout.Width(70));
                using (new EditorGUI.DisabledScope(chase.IsActive))
                    if (GUILayout.Button("Start Chase")) { c.BeforeStart(); d.StartChase(chaseCause == 0 ? DeathCause.Tea : DeathCause.Chase1); }
                using (new EditorGUI.DisabledScope(!chase.IsActive))
                    if (GUILayout.Button("Stop Chase")) d.StopChase();
            }
            if (chase.IsActive && d.Chase != null)
                EditorGUILayout.LabelField(
                    $"state <b>{chase.State}</b> · to {chase.TargetLabel} · sees {(chase.SeesPlayer ? "yes" : "no")} · unseen {chase.Unseen:0.0} s · " +
                    $"catch {chase.CatchHeld:0.00} s · tier {ChaseGaitTable.Describe(chase.Tier)} {chase.Gait} · her {d.Chase.MeasuredSpeed:0.00} m/s · " +
                    $"player {d.Chase.PlayerSpeed:0.00} m/s · in estate {(d.Chase.PlayerInEstate ? "yes" : "no")}", small);
        }

        // ------------------------------------------------------------------ D3-C: main line

        /// <summary>
        /// D3-C: the Day 3 chain in order, one button per signal. Sources until teammates deliver: Control=100 (A's control_max),
        /// Accept Tea (the cup grab is the real source), fuse_installed, gate key, gate_open:front, old door key,
        /// finale:gate_unlocked (Finale KeyLock) and story:finale_enter (Finale controller) are all panel-only for now.
        /// </summary>
        void DrawMainLine(StoryDebugController c, bool live)
        {
            if (!live) { EditorGUILayout.HelpBox("Not playing.", MessageType.None); return; }
            var line = c.director.MainLine;
            if (line != null) EditorGUILayout.LabelField(line.Describe(), wrap);
            EditorGUILayout.LabelField("Only the formal story from Day 3 reacts (State: phase Free; set key day = 3). Real sources (G): gate_open:front = Zijian, " +
                "task_done:restore_power / get_gate_key = Yunfan, item_pickup:* = our XR item recognition; the buttons are debug shortcuts.", small);
            DrawMainLineRow(c, ("Control=100", "control_max"), ("Accept Tea", MainLineCoordinator.SignalAccepted));
            DrawMainLineRow(c, ("fuse_installed", "fuse_installed"), ("gate_key", "item_pickup:gate_key"));
            DrawMainLineRow(c, ("gate_open:front", MainLineCoordinator.SignalGateOpenFront), ("old_door_key", "item_pickup:old_door_key"));
            DrawMainLineRow(c, ("finale:gate_unlocked", MainLineCoordinator.SignalGateUnlocked), ("story:finale_enter", MainLineCoordinator.SignalFinaleEnter));
        }

        void DrawMainLineRow(StoryDebugController c, params (string Label, string Signal)[] buttons)
        {
            using (new EditorGUILayout.HorizontalScope())
                foreach (var b in buttons)
                    if (GUILayout.Button(new GUIContent(b.Label, b.Signal))) c.Raise(b.Signal);
        }

        // ------------------------------------------------------------------ D3-D: find / check / stalk and the task board

        int postKind;

        /// <summary>
        /// D3-D: the switch (Sandbox / Farm Life only; the formal Day 3+ story always runs it), the three triggers, the commission
        /// dropdown and one completion-signal button per kind. Sources: day_tick is A's real signal; the completion signals come from
        /// teammates' real code (G: TeammateSignals — watered / tilled / fed / milked / sheared by Zijian, sweep / served / house plant by
        /// Yunfan, gift:tea_cup by our tea hand-over); the buttons stay as debug shortcuts.
        /// </summary>
        void DrawSocial(StoryDebugController c, bool live)
        {
            if (!live) { EditorGUILayout.HelpBox("Not playing.", MessageType.None); return; }
            var social = c.director.Social;
            if (social == null) { EditorGUILayout.HelpBox("No SocialCoordinator (director not started).", MessageType.None); return; }
            EditorGUILayout.LabelField(social.Describe(), wrap);
            social.SandboxOn = EditorGUILayout.ToggleLeft("Day3 Social: " + (social.SandboxOn ? "On" : "Off") + "  (Sandbox / Farm Life only; the formal Day 3+ story always runs it)", social.SandboxOn);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Find now")) { c.BeforeStart(); social.ForceFind(); }
                if (GUILayout.Button("Check now")) { c.BeforeStart(); social.ForceCheck(); }
                if (GUILayout.Button("Stalk now")) { c.BeforeStart(); social.ForceStalk(); }
            }
            var defs = CommissionCatalog.All;
            using (new EditorGUILayout.HorizontalScope())
            {
                postKind = EditorGUILayout.Popup(postKind, System.Array.ConvertAll(defs, d => d.Label), GUILayout.Width(170));
                if (GUILayout.Button("Post commission")) { c.BeforeStart(); social.PostCommission(defs[Mathf.Clamp(postKind, 0, defs.Length - 1)].Kind); }
                if (GUILayout.Button("08:00 clear done")) social.ClearDoneNow();
                if (GUILayout.Button("Clear board")) social.ClearBoard();
            }
            GUILayout.Label("Completion signals (real sources: Yunfan / Zijian / tea hand-over; these buttons are debug shortcuts, only count after the posting):", small);
            for (int row = 0; row < defs.Length; row += 4)
                using (new EditorGUILayout.HorizontalScope())
                    for (int i = row; i < Mathf.Min(row + 4, defs.Length); i++)
                        if (GUILayout.Button(new GUIContent(defs[i].PanelSignal, defs[i].Label + " · " + (TeammateSignals.OwnerOf(defs[i].PanelSignal) ?? "Shicheng")))) c.Raise(defs[i].PanelSignal);

            // I-C: the Day 1-2 fixed board. One button per line = +1 count by sending the line's signal (wood / stone: Zijian has not
            // sent collected:wood / mined:stone yet, see Handoff_Zijian "木头与石头").
            GUILayout.Label("Day 1–2 Board (fixed list, Day 1–2 story only; each button = +1 for that line):", small);
            var tasks = BoardTaskCatalog.All;
            using (new EditorGUILayout.HorizontalScope())
                foreach (var def in tasks)
                    if (GUILayout.Button(new GUIContent("+1 " + def.Id, def.Label + " · " + def.PanelSignal + " · target " + def.Target + " · from Day " + def.FirstDay))) c.Raise(def.PanelSignal);
        }

        // ------------------------------------------------------------------ all signals

        void DrawSignals(StoryDebugController c, bool live)
        {
            if (diskCatalog == null) Rescan();
            search = EditorGUILayout.TextField("Search", search);
            EditorGUILayout.LabelField($"{diskCatalog.Uses.Count} use(s) in {diskCatalog.Files.Count} file(s), scanned {EditorApplication.timeSinceStartup - scannedAt:0}s ago", small);
            string q = (search ?? "").Trim();
            foreach (var file in diskCatalog.Files)
            {
                var uses = diskCatalog.Uses.Where(u => u.File == file && Matches(u, q)).ToList();
                if (uses.Count == 0) continue;
                bool open = !collapsedFiles.Contains(file);
                bool next = EditorGUILayout.Foldout(open, $"{file}  ({uses.Count})", true);
                if (next != open) { if (next) collapsedFiles.Remove(file); else collapsedFiles.Add(file); }
                if (!next) continue;
                EditorGUI.indentLevel++;
                foreach (var group in uses.GroupBy(u => u.TaskId))
                {
                    var first = group.First();
                    EditorGUILayout.LabelField($"<b>{group.Key}</b> <color=#888888>{first.Beat}</color>", wrap);
                    foreach (var u in group.GroupBy(x => x.Example + "|" + x.Kind).Select(g => g.First()))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.Space(EditorGUI.indentLevel * 15);
                            GUI.enabled = live;
                            if (GUILayout.Button("Send", GUILayout.Width(50))) c.Raise(u.Example);
                            GUI.enabled = true;
                            string sig = u.Signal == u.Example ? u.Signal : $"{u.Signal} → {u.Example}";
                            GUILayout.Label($"{Escape(sig)}  <color=#888888>{SignalCatalog.Describe(u.Kind)} · L{u.Line}</color>", wrap);
                        }
                    }
                }
                EditorGUI.indentLevel--;
            }
        }

        static bool Matches(SignalUse u, string q) => q.Length == 0 ||
            u.Signal.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || u.TaskId.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
            (u.Beat ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || (u.Key ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;

        // ------------------------------------------------------------------ log

        void DrawLog()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Clear", GUILayout.Width(60))) StorySignalLog.Clear();
            }
            // G: Signal Log — the last 30 signals with who raised them: Yunfan / Zijian (their real code, TeammateSignals),
            // Shicheng (our own emits), Panel (debug buttons), Scene (anything else). Use it to confirm real signals arrive.
            var entries = StorySignalLog.Entries;
            EditorGUILayout.LabelField("Yunfan / Zijian = real teammate signal · Shicheng = ours · Panel = debug button · Scene = unknown object", small);
            if (entries.Count == 0) EditorGUILayout.LabelField("(empty)", small);
            int shown = 0;
            for (int i = entries.Count - 1; i >= 0 && shown < LogRows; i--, shown++)
            {
                var e = entries[i];
                string who = TeammateSignals.SourceLabel(e.Id, e.From == StorySignalLog.Source.Panel, e.From == StorySignalLog.Source.System);
                string color = who == "Panel" ? "#7FD4FF" : who == "Shicheng" ? "#C8A2FF" : who == "Yunfan" ? "#FFD27F" : who == "Zijian" ? "#B4E197" : "#BBBBBB";
                string hour = e.GameHour >= 0 ? StoryClock.Format(e.GameHour) : "--:--";
                EditorGUILayout.LabelField($"<color=#888888>{e.Time,7:0.0}s {hour}</color>  <color={color}>{who,-8}</color>  {Escape(e.Id)}", wrap);
            }
        }

        /// <summary>G: rows of the Signal Log.</summary>
        const int LogRows = 30;

        static string Escape(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("<", "‹").Replace(">", "›");
    }
}
