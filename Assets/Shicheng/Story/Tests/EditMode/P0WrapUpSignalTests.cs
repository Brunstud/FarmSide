using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>P0 wrap-up A: signal catalog, wait inspector (debug panel), auto advance, jump to task, catalog markdown.</summary>
    public class P0WrapUpSignalTests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";

        static SignalCatalog ShippedCatalog() => SignalCatalog.Scan(new[]
        {
            new KeyValuePair<string, string>("day1.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/day1.story"))),
            new KeyValuePair<string, string>("reactions.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/reactions.story"))),
        });

        // ------------------------------------------------------------------ catalog

        [Test]
        public void CatalogFindsWaitsConditionsTriggersAndEmitsOfTheShippedScripts()
        {
            var c = ShippedCatalog();
            SignalUse Use(string signal, SignalUseKind kind) => c.Uses.FirstOrDefault(u => u.Signal == signal && u.Kind == kind);

            var light = Use("light_on:bedroom", SignalUseKind.Wait);
            Assert.IsNotNull(light, "a|b alternatives are listed separately");
            Assert.AreEqual("d1_dress", light.TaskId);
            Assert.AreEqual("D1-02", light.Beat);
            Assert.IsNotNull(Use("task_done:get_dressed", SignalUseKind.Wait));

            // K-B: the chores are "teach" steps now; a teach step is a signal wait (it reads the seen.* latch itself).
            var sweep = Use("task_done:sweep_dust", SignalUseKind.Wait);
            Assert.IsNotNull(sweep, "the sweep teach step waits for its signal");
            Assert.AreEqual("Yunfan", c.SuggestOwner(sweep.Signal, sweep.Kind));

            Assert.IsNotNull(Use("item_placed:hand_mirror@fireplace", SignalUseKind.Condition), "item_placed shape: <item>@<place>");
            var carrot = Use("sowed:plot_1:carrot", SignalUseKind.Condition);
            Assert.IsNotNull(carrot, "seen.sowed.carrot (any plot) -> sowed:plot_1:carrot");
            Assert.AreEqual("Zijian", c.SuggestOwner(carrot.Signal, carrot.Kind));
            Assert.AreEqual("tilled:plot_1", Use("tilled:plot_*", SignalUseKind.Wait).Example);

            Assert.IsNotNull(Use("player_awake", SignalUseKind.Trigger), "on=player_awake");
            Assert.IsNotNull(Use("player_in_bed", SignalUseKind.Condition), "player_in_bed key -> player_in_bed signal");
            Assert.IsNotNull(Use("vision:drowsy", SignalUseKind.Emit));
            Assert.IsNotNull(Use("sleep:request", SignalUseKind.Emit));
            Assert.IsTrue(c.Uses.All(u => !u.Signal.StartsWith("hint:")), "hints are not signals to wire");
        }

        [Test]
        public void EveryConditionSignalRecordsTheKeyItStandsFor()
        {
            var c = ShippedCatalog();
            foreach (var u in c.Uses.Where(x => x.Kind == SignalUseKind.Condition && x.Key.StartsWith("seen.")))
            {
                var board = new Blackboard();
                SignalMemory.Record(board, u.Example);
                Assert.IsTrue(board.GetBool(u.Key), $"{u.Example} should record {u.Key}");
            }
        }

        [TestCase("sowed:plot_*:*", "sowed:plot_1:carrot")]
        [TestCase("gift:*", "gift:tea_cup")]
        [TestCase("tilled:plot_*|watered:plot_*", "tilled:plot_1")]
        [TestCase("light_on:bedroom|outfit:work", "light_on:bedroom")]
        [TestCase("custom:*", "custom:test")]
        public void ExamplesFillWildcardsWithUsefulDefaults(string pattern, string expected)
        {
            Assert.AreEqual(expected, SignalCatalog.Example(pattern));
            Assert.IsTrue(SignalPattern.Match(pattern, SignalCatalog.Example(pattern)));
        }

        [TestCase("held.kettle", true, "item_pickup:kettle")]
        [TestCase("held.kettle", false, "item_drop:kettle")]
        [TestCase("player_in_bed", false, "player_out_of_bed")]
        [TestCase("player_asleep", true, "sleep:start")]
        [TestCase("seen.kettle_filled", true, "kettle_filled")]
        [TestCase("seen.gift.tea_cup", true, "gift:tea_cup")]
        public void KeysMapToTheSignalsThatWriteThem(string key, bool value, string signal)
        {
            Assert.AreEqual(signal, SignalCatalog.SignalForKey(key, value));
            Assert.IsNull(SignalCatalog.SignalForKey("seen.x", false), "nothing un-sees a signal");
            Assert.IsNull(SignalCatalog.SignalForKey("d1.done", true), "script keys have no signal");
        }

        [Test]
        public void MarkdownGroupsSignalsByOwnerWithPlacesAndBeats()
        {
            string md = SignalCatalogMarkdown.Build(ShippedCatalog(), new System.DateTime(2026, 11, 21));
            StringAssert.Contains("### 1.1 Yunfan", md);
            StringAssert.Contains("Zijian", md);
            StringAssert.Contains("| `light_on:bedroom` |", md);
            StringAssert.Contains("day1.story · d1_dress", md);
            StringAssert.Contains("D1-05", md);
            StringAssert.Contains("## 2. 剧情发出", md);
            StringAssert.Contains("`vision:drowsy`", md);
        }

        // ------------------------------------------------------------------ wait inspector

        static Director MakeDirector(string script, FakeActor actor, Blackboard board, out StoryLibrary lib)
        {
            lib = Load(script);
            lib.ApplyDefaults(board);
            return new Director(lib, board, actor) { AutoRunStory = false };
        }

        [Test]
        public void SignalWaitOffersEachAlternativeAndTheFirstSatisfiesIt()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector("task t\n  wait_signal light_on:bedroom|sowed:plot_*:*\n  set done true\nend\nvar done false\n", actor, board, out _);
            d.StartTaskById("t");
            d.Tick();
            var need = WaitInspector.Current(d);
            Assert.AreEqual(WaitKind.Signal, need.Kind);
            Assert.AreEqual(Layer.Story, need.Layer);
            CollectionAssert.AreEqual(new[] { "light_on:bedroom", "sowed:plot_1:carrot" }, need.Actions.Select(a => a.Signal).ToArray());
            Assert.IsTrue(need.Actions[1].FromPattern);
            Assert.AreEqual(1, need.Satisfy.Count);

            d.PostSignal(need.Satisfy[0].Signal);
            d.Tick();
            Assert.IsTrue(board.GetBool("done"));
        }

        [Test]
        public void ConditionWaitIsSolvedWithTheFewestSignalsAndKeys()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector(
                "var flag false\nvar done false\n" +
                "task t\n  wait_until seen.outfit.work and held.carrot and !held.knife and flag\n  set done true\nend\n", actor, board, out _);
            SignalMemory.Record(board, "item_pickup:knife");
            d.StartTaskById("t");
            d.Tick();
            var need = WaitInspector.Current(d, new[] { "outfit:work" });
            Assert.AreEqual(WaitKind.Condition, need.Kind);
            var labels = need.Satisfy.Select(a => a.ToString()).ToList();
            CollectionAssert.AreEquivalent(new[] { "signal outfit:work", "signal item_pickup:carrot", "signal item_drop:knife", "set flag true" }, labels);

            foreach (var a in need.Satisfy)
            {
                if (a.Kind == WaitActionKind.Signal) d.PostSignal(a.Signal);
                else Assert.IsTrue(WaitInspector.ApplyKey(a, board));
            }
            d.Tick();
            Assert.IsTrue(board.GetBool("done"));
        }

        [Test]
        public void OrConditionsNeedOnlyOneFlip()
        {
            var board = new Blackboard();
            var flips = WaitInspector.SolveCondition(Condition.Parse("seen.a or seen.b or seen.c"), board);
            Assert.AreEqual(1, flips.Count);
            Assert.IsNull(WaitInspector.SolveCondition(Condition.Parse("day >= 3"), new Blackboard()), "numeric comparisons are not guessed");
            Assert.AreEqual(0, WaitInspector.SolveCondition(Condition.Parse("!seen.a"), board).Count, "already true");
        }

        [Test]
        public void WaitPlayerAndWaitingLeadAskForATeleport()
        {
            var actor = new FakeActor { PlayerDistance = 20f, StatusAfterMoveCommand = MoveStatus.Moving };
            var board = new Blackboard();
            var d = MakeDirector("task t\n  wait_player 2.5\nend\ntask l\n  lead farm_field require=\"held.hoe\"\nend\n", actor, board, out _);
            d.StartTaskById("t");
            d.Tick();
            var need = WaitInspector.Current(d);
            Assert.AreEqual(WaitKind.Player, need.Kind);
            Assert.AreEqual(WaitActionKind.TeleportPlayer, need.Satisfy.Single().Kind);
            Assert.AreEqual(1.5f, need.Satisfy[0].Distance, 1e-4f);

            d.StartTaskById("l");
            actor.Now = 1;
            d.Tick();
            need = WaitInspector.Current(d);
            Assert.AreEqual(WaitKind.Lead, need.Kind, "require false -> lead waits");
            Assert.IsTrue(need.Satisfy.Any(a => a.Signal == "item_pickup:hoe"));
            Assert.IsTrue(need.Satisfy.Any(a => a.Kind == WaitActionKind.TeleportPlayer));
        }

        [Test]
        public void NonWaitStepsAreReportedButNotSatisfiable()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector("task t\n  wait 5\nend\n", actor, board, out _);
            d.StartTaskById("t");
            d.Tick();
            var need = WaitInspector.Current(d);
            Assert.AreEqual(WaitKind.Other, need.Kind);
            Assert.IsFalse(need.CanSatisfy);
        }

        [Test]
        public void PausedStoryWaitIsListedAfterTheActiveReaction()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector(
                "task s\n  wait_signal a\nend\n" +
                "task r priority=reaction interrupt=story on=go\n  wait 5\nend\n", actor, board, out _);
            d.StartTaskById("s");
            d.Tick();
            d.PostSignal("go");
            d.Tick();
            d.Tick();
            var all = WaitInspector.Inspect(d);
            Assert.AreEqual(Layer.Reaction, all[0].Layer);
            Assert.AreEqual(Layer.Story, all[1].Layer);
            Assert.IsTrue(all[1].Paused);
        }

        // ------------------------------------------------------------------ auto advance

        [Test]
        public void AutoAdvanceFiresOncePerWaitAfterTheDelay()
        {
            var timer = new AutoAdvanceTimer { Delay = 2f };
            var need = new WaitNeed { Kind = WaitKind.Signal, Identity = "a" };
            need.Satisfy.Add(new WaitAction { Kind = WaitActionKind.Signal, Signal = "x" });
            Assert.IsFalse(timer.Update(need, 10));
            Assert.IsFalse(timer.Update(need, 11.9));
            Assert.IsTrue(timer.Update(need, 12.0));
            Assert.IsFalse(timer.Update(need, 13), "once per wait");

            var next = new WaitNeed { Kind = WaitKind.Signal, Identity = "b" };
            next.Satisfy.Add(need.Satisfy[0]);
            Assert.IsFalse(timer.Update(next, 13));
            Assert.IsTrue(timer.Update(next, 15));

            var paused = new WaitNeed { Kind = WaitKind.Signal, Identity = "c", Paused = true };
            paused.Satisfy.Add(need.Satisfy[0]);
            Assert.IsFalse(timer.Update(paused, 100));
            Assert.IsFalse(timer.Update(new WaitNeed { Kind = WaitKind.Other, Identity = "d" }, 200));
        }

        [Test]
        public void ReenteringTheSameStepIsANewWait()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = MakeDirector("task t\n  wait_signal a\nend\n", actor, board, out _);
            d.StartTaskById("t");
            d.Tick();
            string first = WaitInspector.Current(d).Identity;
            d.RestartCurrent();
            d.Tick();
            Assert.AreNotEqual(first, WaitInspector.Current(d).Identity);
        }

        // ------------------------------------------------------------------ jump to task

        [Test]
        public void JumpToTaskPreparesTheChainBothWays()
        {
            var actor = new FakeActor();
            var board = new Blackboard();
            var lib = new StoryLibrary();
            lib.AddScript("day1.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/day1.story")));
            lib.AddScript("reactions.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/reactions.story")));
            lib.LoadLines(File.ReadAllText(Path.Combine(DataFolder, "lines.csv")), "lines.csv");
            lib.ApplyDefaults(board);
            var d = new Director(lib, board, actor) { AutoRunStory = true };

            Assert.IsNotNull(d.JumpToTask("d1_tea"));
            Assert.AreEqual("d1_tea", d.Story.Task.Id);
            // R1: D1-06 follows the afternoon free-time block (d1_afternoon writes d1.afternoon_done).
            Assert.IsTrue(board.GetBool("d1.afternoon_done"), "its when is made true");
            foreach (var id in new[] { "intro_wake", "d1_dress", "d1_chores", "d1_walk", "d1_field", "d1_afternoon" })
                CollectionAssert.Contains(d.Completed, id);
            CollectionAssert.DoesNotContain(d.Completed, "d1_hand_mirror", "reactions are not story tasks");

            board.Set("d1.tea_done", true);
            board.Set("d1.dressed", true);
            Assert.IsNotNull(d.JumpToTask("d1_dress"));
            Assert.AreEqual("d1_dress", d.Story.Task.Id);
            Assert.IsFalse(board.GetBool("d1.tea_done"), "later beats are reset so they play again");
            Assert.IsFalse(board.GetBool("d1.dressed"));
            Assert.IsTrue(board.GetBool("d1.wake"));
            CollectionAssert.DoesNotContain(d.Completed, "d1_tea");
            Assert.IsNull(d.JumpToTask("no_such_task"));
        }

        // ------------------------------------------------------------------ items

        [TestCase("Tea Cup (1)", true)]
        [TestCase("SM_Mug_02", true)]
        [TestCase("Cupboard_Door", false)]
        [TestCase("Plate", false)]
        public void ItemRulesMatchNamesWithoutComponents(string name, bool expected)
        {
            Assert.AreEqual(expected, ItemRules.Matches(new[] { name }, "Untagged", new[] { "teacup", "cup", "mug" }, null, new[] { "cupboard" }));
            Assert.IsTrue(ItemRules.Matches(new[] { "x" }, "TeaCup", null, new[] { "TeaCup" }), "tag rule");
        }
    }
}
