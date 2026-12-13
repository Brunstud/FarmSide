using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// F1 audit: a static lint over the whole shipped flow (Day 1 -> Day 2 -> Day 3 -> main line). Pure logic: it reads the
    /// .story files, lines.csv, the CSV tables, Docs/StoryPoints.md, the shipped item catalog and the C# source text, and asserts
    ///   1. no parse / validator errors (unknown line ids, unknown StoryPoints, undefined calls) over every script together;
    ///   2. every signal a script waits for, reacts to, reads through seen.* / held.* or emits has an owner in SignalCatalog;
    ///   3. every signal constant in the story code (Core types + "const string Signal..." in Runtime / Finale) is registered too;
    ///   4. every point id the code / tables use is a StoryPoints.md id;
    ///   5. every item id (hold / receive / item_pickup / held / suspicious items) is in the shipped item catalog;
    ///   6. every line id the coordinators build at run time exists.
    /// What it cannot see: inspector-set signal names in scenes / prefabs, whether a point is placed in the scene, and whether a
    /// teammate really raises a registered signal (see Docs/D3/Handoff.md, F1).
    /// </summary>
    public class FlowLintTests
    {
        const string Root = "Assets/Shicheng";
        const string Data = Root + "/Story/Data";

        static string Read(string path) => File.ReadAllText(path).Replace("\r\n", "\n");

        /// <summary>Every shipped script from Data/Scripts in name order (file name, text).</summary>
        static List<KeyValuePair<string, string>> ShippedScripts()
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (var path in Directory.GetFiles(Data + "/Scripts", "*.story").OrderBy(p => p, StringComparer.Ordinal))
                list.Add(new KeyValuePair<string, string>(Path.GetFileName(path), Read(path)));
            return list;
        }

        static StoryLibrary LoadShipped()
        {
            var lib = new StoryLibrary();
            foreach (var f in ShippedScripts()) lib.AddScript(f.Key, f.Value);
            lib.LoadLines(Read(Data + "/lines.csv"), "lines.csv");
            return lib;
        }

        /// <summary>Point ids of the StoryPoints.md tables (PlayerSpawns / NPCNavigation / StoryAnchors / EndingAnchors).</summary>
        static HashSet<string> StoryPointIds()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            const string path = Root + "/Docs/StoryPoints.md";
            if (!File.Exists(path)) Assert.Ignore("Point comparison requires local StoryPoints.md.");
            foreach (var line in Read(path).Split('\n'))
            {
                if (line.StartsWith("## 复用", StringComparison.Ordinal)) break;   // reused objects / zones / audit tables follow
                var m = Regex.Match(line, @"^\| `([A-Za-z0-9_]+)` \|");
                if (m.Success) ids.Add(m.Groups[1].Value);
            }
            return ids;
        }

        static HashSet<string> CatalogItemIds()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(Read(Root + "/Story/Resources/FarmSideItemCatalog.asset"), @"^  - id: (\S+)$", RegexOptions.Multiline))
                ids.Add(m.Groups[1].Value);
            return ids;
        }

        /// <summary>A signal is registered when SignalCatalog names an owner for it (or lists it as added / names its subscriber).</summary>
        static bool Registered(string signal, SignalUseKind kind, ICollection<string> taskIds)
        {
            if (string.IsNullOrEmpty(signal)) return false;
            foreach (var key in SignalCatalog.AddedSignals.Keys)
                if (key == signal || SignalPattern.Match(key, signal)) return true;
            if (kind == SignalUseKind.Emit && SignalCatalog.SuggestOwner(signal, SignalUseKind.Emit, taskIds) != "Shicheng") return true;
            return !SignalCatalog.SuggestOwner(signal, SignalUseKind.Wait, taskIds).StartsWith("?", StringComparison.Ordinal);
        }

        // ------------------------------------------------------------------ 1. scripts

        [Test]
        public void TheWholeShippedFlowParsesAndValidatesWithoutErrors()
        {
            var errors = StoryValidator.Validate(LoadShipped()).Where(i => i.IsError).Select(i => i.ToString()).ToList();
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void ShippedFlowUsesDocumentedPoints()
        {
            var points = StoryPointIds();
            Assert.Greater(points.Count, 25, "StoryPoints.md tables were not found");
            var errors = StoryValidator.Validate(LoadShipped(), points).Where(i => i.IsError).Select(i => i.ToString()).ToList();
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        // ------------------------------------------------------------------ 2. / 3. signals

        [Test]
        public void EverySignalTheScriptsUseIsRegistered()
        {
            var catalog = SignalCatalog.Scan(ShippedScripts());
            var missing = catalog.Uses
                .Where(u => !Registered(u.Example, u.Kind, catalog.TaskIds))
                .Select(u => $"{u.Signal} ({SignalCatalog.Describe(u.Kind)}, {u.File}:{u.Line} {u.TaskId})")
                .Distinct().ToList();
            Assert.IsEmpty(missing, "signals without an owner in SignalCatalog:\n" + string.Join("\n", missing));
        }

        [Test]
        public void EverySignalTheCodeRaisesIsRegistered()
        {
            var taskIds = SignalCatalog.Scan(ShippedScripts()).TaskIds;
            var signals = new List<string>
            {
                ChaseTask.SignalStart, ChaseTask.SignalStatePrefix + "chase", ChaseTask.SignalLost, ChaseTask.SignalCaught, ChaseTask.SignalEnd,
                DayService.SignalPrefix + "4", NpcStateModel.SignalControlMax, "kuri:hm", "story:caught",
                SleepRules.SignalRequest, SleepRules.SignalDrowsy, SleepRules.SignalRefused, SleepRules.SignalTooEarly,
                SignalMemory.SignalInBed, SignalMemory.SignalOutOfBed, SignalMemory.SignalSleepStart, SignalMemory.SignalAwake,
                BedtimeCurfew.SignalStart, BedtimeCurfew.SignalCancel, FreeTime.ClickSignal,
            };
            // Runtime / Finale signal constants (text scan: the test assembly only references Core)
            foreach (var dir in new[] { Root + "/Story/Runtime", Root + "/Finale/Runtime" })
                foreach (var path in Directory.GetFiles(dir, "*.cs"))
                    foreach (Match m in Regex.Matches(Read(path), @"const string Signal\w*\s*=\s*""([^""]+)"""))
                        signals.Add(m.Groups[1].Value);
            Assert.Greater(signals.Count, 35, "the Runtime signal constants were not found");
            var missing = signals.Distinct().Where(s => !Registered(s.EndsWith(":") ? s + "test" : s, SignalUseKind.Wait, taskIds)).ToList();
            Assert.IsEmpty(missing, "code signals without an owner in SignalCatalog:\n" + string.Join("\n", missing));
        }

        // ------------------------------------------------------------------ 4. points

        [Test]
        public void EveryPointTheCodeAndTablesUseIsAStoryPoint()
        {
            var points = StoryPointIds();
            var used = new List<string>();
            var s = new NpcStatsSettings();
            used.AddRange(new[] { s.sleepPoint, s.cookPoint, s.eatPoint });
            used.AddRange(s.chase.patrolPoints);
            used.AddRange(s.chase.guardPoints);
            // ids written as constants in the scene side (Chase1_Checkpoint, task_board ...)
            foreach (var dir in new[] { Root + "/Story/Runtime", Root + "/Story/Editor" })
                foreach (var path in Directory.GetFiles(dir, "*.cs"))
                    foreach (Match m in Regex.Matches(Read(path), @"const string \w*(?:Point|Checkpoint)Id\s*=\s*""([^""]+)"""))
                        used.Add(m.Groups[1].Value);
            used.AddRange(CsvColumn(Data + "/activities.csv", "point"));
            used.AddRange(CsvColumn(Data + "/routes.csv", "point_id"));
            var missing = used.Where(id => !string.IsNullOrEmpty(id) && !points.Contains(id)).Distinct().ToList();
            Assert.IsEmpty(missing, "point ids not in Docs/StoryPoints.md:\n" + string.Join("\n", missing));
        }

        static IEnumerable<string> CsvColumn(string path, string column)
        {
            int index = -1;
            foreach (var raw in Read(path).Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                var cells = line.Split(',');
                if (index < 0) { index = Array.IndexOf(cells, column); Assert.GreaterOrEqual(index, 0, path + ": no column " + column); continue; }
                if (index < cells.Length && Regex.IsMatch(cells[index].Trim(), "^[A-Za-z0-9_]+$")) yield return cells[index].Trim();
            }
        }

        // ------------------------------------------------------------------ 5. items

        [Test]
        public void EveryItemIdIsInTheShippedItemCatalog()
        {
            var items = CatalogItemIds();
            Assert.Greater(items.Count, 5, "FarmSideItemCatalog.asset ids were not found");
            var used = new List<string>();
            foreach (var t in LoadShipped().Tasks)
                foreach (var step in t.Steps)
                {
                    if (step is HoldStep hold) used.Add(hold.Prop + " (" + step.Location + ")");
                    else if (step is ReceiveStep receive) used.Add(receive.ItemId + " (" + step.Location + ")");
                }
            var catalog = SignalCatalog.Scan(ShippedScripts());
            foreach (var u in catalog.Uses)
                foreach (var prefix in new[] { SignalMemory.PickupPrefix, SignalMemory.DropPrefix, ReceiveStep.GiftPrefix })
                    if (u.Signal.StartsWith(prefix, StringComparison.Ordinal) && !SignalPattern.HasWildcard(u.Signal))
                        used.Add(u.Signal.Substring(prefix.Length) + $" ({u.File}:{u.Line})");
            foreach (var e in new NpcStatsSettings().suspiciousItems) used.Add(e.id + " (NpcStatsSettings.suspiciousItems)");
            var missing = used.Where(x => !items.Contains(x.Substring(0, x.IndexOf(' ')))).Distinct().ToList();
            Assert.IsEmpty(missing, "item ids not in FarmSideItemCatalog.asset:\n" + string.Join("\n", missing));
        }

        // ------------------------------------------------------------------ 6. line ids built at run time

        [Test]
        public void EveryLineTheCoordinatorsBuildExists()
        {
            var lines = LoadShipped().Lines;
            var ids = new List<string>();
            for (int tier = 0; tier < 3; tier++)
                for (int n = 1; n <= 3; n++) ids.Add(ChaseShoutRules.LineId(tier, n));
            ids.Add(ChaseShoutRules.LineId(1, 4));   // V03-R: the call that needs no sight (Lost / Search / Patrol)
            // SocialCoordinator.Pick(prefix, count) and DoneLine(kind)
            foreach (var (prefix, count) in new[] { ("L_d3_cover_", 3), ("L_d3_check_rem_", 3), ("L_d3_check_req_", 3), ("L_d3_check_ok_", 3) })
                for (int n = 1; n <= count; n++) ids.Add(prefix + n);
            // V03-R: SocialCoordinator.PickChat builds its pool from whatever exists (c_6 / f_2 were retired); these are the fixed ones
            ids.AddRange(new[]
            {
                "L_d3_chat_c_1", "L_d3_chat_c_2", "L_d3_chat_c_3", "L_d3_chat_c_4", "L_d3_chat_c_5",
                "L_d3_chat_f_1", "L_d3_chat_f_3", "L_d3_chat_f_4", "L_d3_chat_f_5", "L_d3_chat_f_6",
                "L_d3_chat_g_1", "L_d3_chat_sheep", "L_d3_chat_fire", "L_d3_boundary_1",
                "L_d3_done_houseplant_2", "L_d3_busy_1",
                OldDoorPlea.CoreLine, OldDoorPlea.AffectionHigh, OldDoorPlea.AffectionOther, OldDoorPlea.AnxietyHigh, OldDoorPlea.AnxietyLow,
            });
            foreach (var def in CommissionCatalog.All)
            {
                ids.Add("L_d3_done_" + def.Id);
                for (int n = 1; n <= 2; n++) ids.Add("L_d3_post_" + def.Id + "_" + n);
            }
            ids.Add(SeekStep.DefaultCallLine);
            var missing = ids.Where(id => !lines.Contains(id)).ToList();
            Assert.IsEmpty(missing, "line ids the coordinators use but no script defines:\n" + string.Join("\n", missing));
        }
    }
}
