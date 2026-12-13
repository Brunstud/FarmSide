using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmSide.Story.Identity;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    // P1-a patch: Finale roster (layers, caps, names), story zones, held items, talk distance, run-wide affection.

    public class P1aFinaleRosterTests
    {
        static readonly string[] Names = Enumerable.Range(1, 50).Select(i => "N" + i.ToString("00")).ToArray();

        static SunshineIdentity Run(params DeathCause[] deaths)
        {
            var run = new SunshineIdentity(Names, 7);
            foreach (var d in deaths) run.RecordDeath(d);
            return run;
        }

        static string[] NamesOf(List<RobotSlot> roster, RobotLayer layer) =>
            roster.Where(s => s.Layer == layer).Select(s => s.Name).ToArray();

        static string P(SunshineIdentity run, int i) => run.Predecessors[i].Name;
        static string[] Dead(SunshineIdentity run, DeathCause cause) => run.History.Where(h => h.Cause == cause).Select(h => h.Name).ToArray();

        [Test]
        public void NoDeathsMeansThreeRobotsWithDistinctNames()
        {
            var run = Run();
            var roster = FinaleRoster.Build(run, new FinaleRosterLimits());
            Assert.AreEqual(3, roster.Count, "2 A + 1 B");
            CollectionAssert.AreEqual(new[] { P(run, 0), P(run, 1) }, NamesOf(roster, RobotLayer.A));
            CollectionAssert.AreEqual(new[] { P(run, 2) }, NamesOf(roster, RobotLayer.B));
            Assert.AreEqual(0, FinaleRoster.Count(roster, RobotLayer.C));
            CollectionAssert.AllItemsAreUnique(roster.Select(s => s.Name));
            CollectionAssert.DoesNotContain(roster.Select(s => s.Name), "Sora");
        }

        [Test]
        public void TeaDeathsAddOneARobotAndTheNewestNamesReplaceTheOldest()
        {
            var one = Run(DeathCause.Tea);
            var roster = FinaleRoster.Build(one, new FinaleRosterLimits());
            CollectionAssert.AreEqual(new[] { P(one, 0), P(one, 1), Dead(one, DeathCause.Tea)[0] }, NamesOf(roster, RobotLayer.A));

            var three = Run(DeathCause.Tea, DeathCause.Tea, DeathCause.Tea);
            roster = FinaleRoster.Build(three, new FinaleRosterLimits());
            var tea = Dead(three, DeathCause.Tea);
            Assert.AreEqual(3, FinaleRoster.Count(roster, RobotLayer.A), "A: 2 + min(tea, 1), at most 3");
            CollectionAssert.AreEqual(new[] { tea[0], tea[1], tea[2] }, NamesOf(roster, RobotLayer.A),
                "newest names replace the oldest (#1, #2 are replaced first)");
            Assert.AreEqual(1, FinaleRoster.Count(roster, RobotLayer.B));
            Assert.AreEqual(4, roster.Count);
        }

        [Test]
        public void ChaseDeathsGrowTheBLayerUntilTheEntryCap()
        {
            var two = Run(DeathCause.Chase1, DeathCause.Chase1);
            var roster = FinaleRoster.Build(two, new FinaleRosterLimits());
            var chase = Dead(two, DeathCause.Chase1);
            CollectionAssert.AreEqual(new[] { P(two, 2), chase[0], chase[1] }, NamesOf(roster, RobotLayer.B));
            Assert.AreEqual(2, FinaleRoster.Count(roster, RobotLayer.A));

            // A (3) has priority; B gets the remaining 3 entrance places; the newest Chase 1 names win.
            var many = Run(DeathCause.Tea, DeathCause.Chase1, DeathCause.Chase1, DeathCause.Chase1, DeathCause.Chase1);
            roster = FinaleRoster.Build(many, new FinaleRosterLimits());
            chase = Dead(many, DeathCause.Chase1);
            Assert.AreEqual(3, FinaleRoster.Count(roster, RobotLayer.A));
            CollectionAssert.AreEqual(new[] { chase[1], chase[2], chase[3] }, NamesOf(roster, RobotLayer.B), "A + B <= 6");

            // A smaller entry cap: A takes its places first.
            roster = FinaleRoster.Build(Run(DeathCause.Tea, DeathCause.Chase1), new FinaleRosterLimits { entryCap = 3 });
            Assert.AreEqual(3, FinaleRoster.Count(roster, RobotLayer.A));
            Assert.AreEqual(0, FinaleRoster.Count(roster, RobotLayer.B));
        }

        [Test]
        public void FinaleDeathsAddCRobotsUpToTheTotalCap()
        {
            var deaths = new List<DeathCause> { DeathCause.Tea, DeathCause.Chase1, DeathCause.Chase1 };
            for (int i = 0; i < 8; i++) deaths.Add(DeathCause.Finale);
            var run = Run(deaths.ToArray());
            var roster = FinaleRoster.Build(run, new FinaleRosterLimits());
            var finale = Dead(run, DeathCause.Finale);
            Assert.AreEqual(3, FinaleRoster.Count(roster, RobotLayer.A));
            Assert.AreEqual(3, FinaleRoster.Count(roster, RobotLayer.B));
            Assert.AreEqual(6, FinaleRoster.Count(roster, RobotLayer.C), "total <= 12");
            Assert.AreEqual(12, roster.Count);
            CollectionAssert.AreEqual(finale.Skip(2).ToArray(), NamesOf(roster, RobotLayer.C), "the 6 newest Finale deaths");
            CollectionAssert.AreEqual(new[] { 3, 4, 5, 6, 7, 8 },
                roster.Where(s => s.Layer == RobotLayer.C).Select(s => s.FinaleDeathNumber).ToArray(), "death numbers for the death spots");

            // Fewer deaths: one C robot per death.
            var two = Run(DeathCause.Finale, DeathCause.Finale);
            roster = FinaleRoster.Build(two, new FinaleRosterLimits());
            Assert.AreEqual(5, roster.Count, "2 A + 1 B + 2 C");
            CollectionAssert.AreEqual(Dead(two, DeathCause.Finale), NamesOf(roster, RobotLayer.C));
        }

        [Test]
        public void InterleavedDeathsGoToTheLayerOfTheirCause()
        {
            var run = Run(DeathCause.Finale, DeathCause.Tea, DeathCause.Chase1, DeathCause.Finale);
            var roster = FinaleRoster.Build(run, new FinaleRosterLimits());
            Assert.AreEqual(new[] { 3, 2, 2 }, new[] { RobotLayer.A, RobotLayer.B, RobotLayer.C }.Select(l => FinaleRoster.Count(roster, l)).ToArray());
            CollectionAssert.AreEqual(Dead(run, DeathCause.Finale), NamesOf(roster, RobotLayer.C));
            CollectionAssert.AreEqual(new[] { P(run, 2), Dead(run, DeathCause.Chase1)[0] }, NamesOf(roster, RobotLayer.B));
            Assert.IsTrue(roster.Select(s => s.Layer).SequenceEqual(roster.Select(s => s.Layer).OrderBy(l => l)), "A first, then B, then C");
        }

        [Test]
        public void TheWallListsEveryNameInOrder()
        {
            var run = Run(DeathCause.Tea, DeathCause.Finale, DeathCause.Chase1, DeathCause.Finale);
            var wall = FinaleRoster.WallNames(run);
            var expected = new[] { P(run, 0), P(run, 1), P(run, 2), "Sora" }.Concat(run.History.Select(h => h.Name)).ToArray();
            CollectionAssert.AreEqual(expected, wall.Select(w => w.Name).ToArray());
            CollectionAssert.AreEqual(new[] { true, true, true, false, true, true, true, true }, wall.Select(w => w.Crossed).ToArray(),
                "only Sora is not crossed out");
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 1, 0, 2 }, wall.Select(w => w.FinaleDeathNumber).ToArray(),
                "Finale deaths are numbered (their last words K1, K2 ...)");

            var none = FinaleRoster.WallNames(Run());
            Assert.AreEqual(4, none.Count, "#1-#3 and Sora");
        }
    }

    public class P1aStoryZoneTests : StoryTestBase
    {
        [TearDown]
        public void ClearZones() => StoryZoneCatalog.ClearRegistered();

        static KeyValuePair<string, bool> S(string id, bool inside) => new KeyValuePair<string, bool>(id, inside);

        [Test]
        public void DefaultZonesFollowTheDesign()
        {
            CollectionAssert.AreEqual(new[] { "study", "basement", "bedroom" }, StoryZoneCatalog.Defaults.Select(z => z.id).ToArray());
            Assert.AreEqual(10f, StoryZoneCatalog.Suspicion("study"));
            Assert.AreEqual(20f, StoryZoneCatalog.Suspicion("basement"));
            Assert.AreEqual(0f, StoryZoneCatalog.Suspicion("bedroom"), "not forbidden");
            Assert.IsFalse(StoryZoneCatalog.IsZone("forbidden_cellar"), "no guessing from names any more");
            Assert.AreEqual(0f, StoryZoneCatalog.Suspicion("forbidden_cellar"));
        }

        [Test]
        public void SceneZonesOverrideTheDefaultsWhileRegistered()
        {
            var tuned = new StoryZoneDef("study", 25f, true);
            StoryZoneCatalog.Register(tuned);
            Assert.AreEqual(25f, StoryZoneCatalog.Suspicion("study"));
            var attic = new StoryZoneDef("attic", 5f, true);
            StoryZoneCatalog.Register(attic);
            CollectionAssert.AreEqual(new[] { "study", "basement", "bedroom", "attic" }, StoryZoneCatalog.KnownIds());
            StoryZoneCatalog.Unregister(tuned);
            StoryZoneCatalog.Unregister(attic);
            Assert.AreEqual(10f, StoryZoneCatalog.Suspicion("study"));
            Assert.IsFalse(StoryZoneCatalog.IsZone("attic"));
        }

        [Test]
        public void BoxesAreThreeDimensional()
        {
            // The study above (floor 3 m, ceiling 5.5 m) and the basement below (floor -3 m, ceiling 0 m), same X / Z.
            var studyCenter = new Vector3(0f, 4.25f, 0f);
            var studySize = new Vector3(4f, 2.5f, 4f);
            var basementCenter = new Vector3(0f, -1.5f, 0f);
            var basementSize = new Vector3(4f, 3f, 4f);
            var headUpstairs = new Vector3(1f, 4.6f, 1f);
            var headInBasement = new Vector3(1f, -1.4f, 1f);
            Assert.IsTrue(StoryZoneMath.InsideLocalBox(headUpstairs, studyCenter, studySize));
            Assert.IsFalse(StoryZoneMath.InsideLocalBox(headUpstairs, basementCenter, basementSize), "Y counts: upstairs is not the basement");
            Assert.IsTrue(StoryZoneMath.InsideLocalBox(headInBasement, basementCenter, basementSize));
            Assert.IsFalse(StoryZoneMath.InsideLocalBox(headInBasement, studyCenter, studySize));
            Assert.IsFalse(StoryZoneMath.InsideLocalBox(new Vector3(2.1f, 4.6f, 0f), studyCenter, studySize), "outside in X");
        }

        [Test]
        public void EnterAndExitAreDebouncedByAThirdOfASecond()
        {
            var tracker = new ZoneTracker();
            var changes = new List<KeyValuePair<string, bool>>();
            tracker.Step(new[] { S("study", true) }, 0.0, changes);
            tracker.Step(new[] { S("study", true) }, 0.2, changes);
            Assert.IsEmpty(changes, "not yet: 0.2 s");
            tracker.Step(new[] { S("study", true) }, 0.3, changes);
            CollectionAssert.AreEqual(new[] { S("study", true) }, changes);
            Assert.IsTrue(tracker.IsInside("study"));

            changes.Clear();
            tracker.Step(new[] { S("study", false) }, 1.0, changes);   // a short step out the door ...
            tracker.Step(new[] { S("study", true) }, 1.2, changes);    // ... and back: nothing
            tracker.Step(new[] { S("study", false) }, 2.0, changes);
            tracker.Step(new[] { S("study", false) }, 2.29, changes);
            Assert.IsEmpty(changes);
            tracker.Step(new[] { S("study", false) }, 2.31, changes);
            CollectionAssert.AreEqual(new[] { S("study", false) }, changes);

            // Two boxes of one zone (L-shaped room): OR. A zone that disappears (scene unloaded) leaves at once.
            changes.Clear();
            tracker.Step(new[] { S("study", false), S("study", true) }, 3.0, changes);
            tracker.Step(new[] { S("study", false), S("study", true) }, 3.3, changes);
            Assert.IsTrue(tracker.IsInside("study"));
            changes.Clear();
            tracker.Step(new KeyValuePair<string, bool>[0], 3.4, changes);
            CollectionAssert.AreEqual(new[] { S("study", false) }, changes);
        }

        [Test]
        public void TheStateModelReadsZonesAndMirrorsPlayerIn()
        {
            var m = new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.Free };
            var board = new Blackboard();
            m.SetPlayerZone("bedroom", true);
            m.Tick(0.1f, NpcStateInput.Empty(0));
            Assert.IsFalse(m.GetFlag(NpcFlag.InForbiddenZone), "the bedroom is not forbidden");
            Assert.AreEqual(0f, m.SuspiciousActNow(0));
            m.WriteTo(board);
            Assert.IsTrue(board.GetBool("player.in.bedroom"));
            Assert.IsFalse(board.GetBool("player.in.study", true), "every known zone is mirrored");

            m.SetPlayerZone("study", true);
            m.Tick(0.1f, NpcStateInput.Empty(0.1));
            Assert.IsTrue(m.GetFlag(NpcFlag.InForbiddenZone));
            Assert.AreEqual(10f, m.SuspiciousActNow(0.1));
            m.SetPlayerZone("basement", true);
            Assert.AreEqual(20f, m.SuspiciousActNow(0.1), "the strongest act");

            // Signals of known zones do the same (debug panel); guessed names do nothing.
            var n = new NpcStateModel(new NpcStatsSettings());
            n.OnSignal("enter:forbidden_cellar", 0, 1f);
            Assert.IsEmpty(n.PlayerZones);
            n.OnSignal("enter:study", 0, 1f);
            Assert.IsTrue(n.PlayerInZone("study"));
            n.OnSignal("exit:study", 1, 1f);
            Assert.IsFalse(n.PlayerInZone("study"));

            // player.in.* is read-only for scripts and not saved.
            board.Set("player.in.study", true);
            Assert.IsFalse(board.GetBool("player.in.study"));
            Assert.IsTrue(Warnings.Any(w => w.Contains("player.in.study")));
            Assert.IsTrue(SignalMemory.IsSystemKey("player.in.study"));
            Assert.IsFalse(SignalMemory.IsSaved("player.in.study"));
        }

        [Test]
        public void ZoneSignalsBelongToShicheng()
        {
            var catalog = new SignalCatalog();
            StringAssert.StartsWith("Shicheng", catalog.SuggestOwner("enter:study", SignalUseKind.Wait));
            StringAssert.StartsWith("Shicheng", catalog.SuggestOwner("exit:study", SignalUseKind.Wait));
            StringAssert.StartsWith("Shicheng", catalog.SuggestOwner("item_pickup:fuse", SignalUseKind.Wait));
            StringAssert.Contains("AreaTrigger", catalog.SuggestOwner("enter:exit_gate", SignalUseKind.Wait));
        }

        // ------------------------------------------------------------------ docs

        const string DocsFolder = "Assets/Shicheng/Docs";

        static string Block(string text, string tag)
        {
            int start = text.IndexOf($"<!-- {tag}:BEGIN -->", System.StringComparison.Ordinal);
            int end = text.IndexOf($"<!-- {tag}:END -->", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, tag + " block start missing");
            Assert.Greater(end, start, tag + " block end missing");
            return text.Substring(start, end - start);
        }

        [Test]
        public void ZoneTablesInTheDocsMatchTheCode()
        {
            string pointsPath = Path.Combine(DocsFolder, "StoryPoints.md");
            string outlinePath = Path.Combine(DocsFolder, "StoryMasterOutline.md");
            if (!File.Exists(pointsPath) || !File.Exists(outlinePath))
                Assert.Ignore("Zone comparison requires local StoryPoints.md and StoryMasterOutline.md.");

            string points = File.ReadAllText(pointsPath).Replace("\r\n", "\n");
            string outline = File.ReadAllText(outlinePath).Replace("\r\n", "\n");
            string block = Block(points, "ZONES");
            Assert.AreEqual(block, Block(outline, "ZONES"), "StoryPoints.md and StoryMasterOutline section 13 must list the same zones");
            var rows = block.Split('\n').Where(l => l.StartsWith("| `"))
                .Select(l => l.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray()).ToArray();
            CollectionAssert.AreEqual(StoryZoneCatalog.Defaults.Select(z => z.id), rows.Select(r => r[0].Trim('`')));
            foreach (var def in StoryZoneCatalog.Defaults)
            {
                var row = rows.Single(r => r[0].Trim('`') == def.id);
                Assert.AreEqual(def.forbidden ? "是" : "否", row[1], def.id + ": 禁区");
                Assert.AreEqual(def.severity, float.Parse(row[2], System.Globalization.CultureInfo.InvariantCulture), def.id + ": severity");
            }
        }
    }

    public class P1aHeldItemTests : StoryTestBase
    {
        [Test]
        public void SelectionChangesBecomeSignalsOnce()
        {
            var tracker = new HeldItemTracker();
            var signals = new List<string>();
            var board = new Dictionary<string, bool>();
            bool? Board(string id) => board.TryGetValue(id, out var v) ? v : (bool?)null;

            tracker.Step(new[] { "fuse", "fuse" }, Board, signals);   // both hands hold the same kind of item
            CollectionAssert.AreEqual(new[] { "item_pickup:fuse" }, signals);
            board["fuse"] = true;
            signals.Clear();
            tracker.Step(new[] { "fuse" }, Board, signals);
            Assert.IsEmpty(signals, "still held: nothing new");
            tracker.Step(new string[0], Board, signals);
            CollectionAssert.AreEqual(new[] { "item_drop:fuse" }, signals);

            // A teammate already said so: no duplicate.
            signals.Clear();
            board["study_key"] = true;
            tracker.Step(new[] { "study_key" }, Board, signals);
            Assert.IsEmpty(signals, "held.study_key is already true");
            board["study_key"] = false;
            tracker.Step(new string[0], Board, signals);
            Assert.IsEmpty(signals, "held.study_key is already false");
            CollectionAssert.IsEmpty(tracker.Held);
        }

        [Test]
        public void TheHandMirrorIsSuspiciousFromDayThree()
        {
            var s = new NpcStatsSettings();
            CollectionAssert.AreEquivalent(new[] { "hand_mirror", "fuse", "study_key", "gate_key", "old_door_key" },
                s.suspiciousItems.Select(e => e.id));
            Assert.AreEqual(0f, s.ItemSuspicion("hand_mirror", 2));
            Assert.AreEqual(10f, s.ItemSuspicion("hand_mirror", 3));
            Assert.AreEqual(10f, s.ItemSuspicion("fuse", 1), "the other key items count every day");
            Assert.AreEqual(0f, s.ItemSuspicion("tea_cup", 5));

            var m = new NpcStateModel(s) { Phase = StatPhase.Free, Day = 2 };
            m.OnSignal("item_pickup:hand_mirror", 0, 2f);
            m.Tick(0.1f, NpcStateInput.Empty(0));
            Assert.IsFalse(m.GetFlag(NpcFlag.HoldingSuspiciousItem));
            Assert.AreEqual(0f, m.SuspiciousActNow(0));
            m.Day = 3;
            m.Tick(0.1f, NpcStateInput.Empty(0.1));
            Assert.IsTrue(m.GetFlag(NpcFlag.HoldingSuspiciousItem));
            Assert.AreEqual(10f, m.SuspiciousActNow(0.1));
        }

        [Test]
        public void TheShippedItemCatalogHasTheKeyItems()
        {
            string text = File.ReadAllText("Assets/Shicheng/Story/Resources/FarmSideItemCatalog.asset");
            foreach (var id in new[] { "hand_mirror", "fuse", "study_key", "gate_key", "old_door_key", "tea_cup", "carrot", "tomato" })
                StringAssert.Contains("- id: " + id + "\n", text.Replace("\r\n", "\n"), id);
        }
    }

    public class P1aTalkAndAffectionTests : StoryTestBase
    {
        [Test]
        public void TalkDistanceFollowsAffectionAndControl()
        {
            var s = new NpcStatsSettings();
            Assert.AreEqual(2.0f, s.TalkDistanceFor(0f, 0f), 1e-4f);
            Assert.AreEqual(2.0f, s.TalkDistanceFor(0f, 40f), 1e-4f, "control up to 40 changes nothing");
            Assert.AreEqual(1.4f, s.TalkDistanceFor(100f, 0f), 1e-4f, "liked: closer");
            Assert.AreEqual(1.5f, s.TalkDistanceFor(50f, 70f), 1e-4f, "2 - 0.3 - 0.4*30/60");
            Assert.AreEqual(1.0f, s.TalkDistanceFor(100f, 100f), 1e-4f);
            s.talkAffectionShrink = 2f;
            Assert.AreEqual(1.0f, s.TalkDistanceFor(100f, 100f), 1e-4f, "never closer than 1 m");
            s = new NpcStatsSettings();
            Assert.AreEqual(0f, s.TalkFrontalFor(40f), 1e-4f);
            Assert.AreEqual(0.5f, s.TalkFrontalFor(70f), 1e-4f);
            Assert.AreEqual(1f, s.TalkFrontalFor(100f), 1e-4f);

            var m = new NpcStateModel(s) { Phase = StatPhase.Free };
            m.Set(NpcStat.Affection, 50f);
            m.Set(NpcStat.Control, 70f);
            Assert.AreEqual(1.5f, m.TalkDistance, 1e-4f);
            Assert.AreEqual(0.5f, m.TalkFrontal, 1e-4f);
        }

        [Test]
        public void AffectionStartsAtTwentyAndSurvivesTheWholeRun()
        {
            var memory = new AffectionMemory();   // a fresh launch
            var first = new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.Free };
            first.AttachAffectionMemory(memory);
            Assert.AreEqual(20f, first.Get(NpcStat.Affection));
            first.Add(NpcStat.Affection, 25f);
            Assert.AreEqual(45f, memory.Value);

            first.ResetForIdentity(6, 1);   // Tea death: new Sunshine
            Assert.AreEqual(45f, first.Get(NpcStat.Affection), "identity change keeps affection");
            Assert.IsFalse(first.Set(NpcStat.Affection, 30f), "it only grows");
            Assert.AreEqual(45f, first.Get(NpcStat.Affection));

            // Restart / Farm Life: a new director builds a new model in the same run.
            var restarted = new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.Settled };
            restarted.AttachAffectionMemory(memory);
            Assert.AreEqual(45f, restarted.Get(NpcStat.Affection));

            // Ending B: no change during its free life; afterwards (Farm Life) it grows again.
            restarted.Phase = StatPhase.EndingB;
            Assert.IsFalse(restarted.Add(NpcStat.Affection, 5f));
            restarted.Phase = StatPhase.Settled;
            Assert.IsTrue(restarted.Add(NpcStat.Affection, 5f));
            Assert.AreEqual(50f, memory.Value);
            Assert.IsTrue(restarted.Add(NpcStat.Affection, 80f));
            Assert.AreEqual(100f, restarted.Get(NpcStat.Affection), "capped at 100");

            // A new launch starts again at 20.
            var relaunch = new NpcStateModel(new NpcStatsSettings());
            relaunch.AttachAffectionMemory(new AffectionMemory());
            Assert.AreEqual(20f, relaunch.Get(NpcStat.Affection));
        }

        sealed class ForgivingPolicy : IAffectionPolicy
        {
            public float Apply(float current, float proposed, AffectionChange change) => proposed;
        }

        [Test]
        public void AFuturePolicyCanLowerAffection()
        {
            var m = new NpcStateModel(new NpcStatsSettings()) { Phase = StatPhase.Free };
            m.Set(NpcStat.Affection, 60f);
            Assert.IsFalse(m.Set(NpcStat.Affection, 40f), "default policy: grow only");
            m.AffectionPolicy = new ForgivingPolicy();
            Assert.IsTrue(m.Set(NpcStat.Affection, 40f));
            Assert.AreEqual(40f, m.Get(NpcStat.Affection));
        }

        [Test]
        public void LoadingASaveNeverLowersAffection()
        {
            var board = new Blackboard();
            var state = new NpcStateModel(new NpcStatsSettings());
            board.WriteInterceptor = (k, v) => state.HandleScriptWrite(k, v, board);
            var dir = new Director(new StoryLibrary(), board, new FakeActor());
            state.Set(NpcStat.Affection, 50f);

            var data = new StorySaveData { version = 2 };
            data.stats.Add(new SaveStat { name = "affection", value = 30f });
            data.stats.Add(new SaveStat { name = "trust", value = 40f });
            StorySave.Apply(data, dir, board, state, null, null);
            Assert.AreEqual(50f, state.Get(NpcStat.Affection), "max(memory, file)");
            Assert.AreEqual(40f, state.Get(NpcStat.Trust), "other stats load as saved");

            data.stats[0].value = 70f;
            StorySave.Apply(data, dir, board, state, null, null);
            Assert.AreEqual(70f, state.Get(NpcStat.Affection));
        }
    }
}
