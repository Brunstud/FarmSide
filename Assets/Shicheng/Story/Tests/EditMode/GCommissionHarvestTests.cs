using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// G (teammate hook-up): commissions against the teammates' real, bursty signals (one completion each, fed:cow is not
    /// the sheep, the dish once a day), the Day 2 harvest fallback, and item recognition of the teammates' look-alike names.
    /// </summary>
    public class GCommissionHarvestTests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";

        static CommissionBoard NewBoard() => new CommissionBoard { Capacity = 5, MaxActive = 3 };

        // ------------------------------------------------------------------ commissions

        [Test]
        public void ABurstOfRealSignalsCompletesALineOnce()
        {
            var board = NewBoard();
            board.Post(CommissionKind.FeedSheep, 0);
            board.Post(CommissionKind.Harvest, 0);
            Assert.IsNull(board.OnSignal("fed:cow", 1), "fed:cow is not feeding the sheep");
            Assert.IsNotNull(board.OnSignal("fed:sheep", 2), "the first sheep fed completes it");
            Assert.IsNull(board.OnSignal("fed:sheep", 2), "the second sheep of the same bell pays nothing more");
            Assert.IsNotNull(board.OnSignal("task_done:harvest", 3));
            for (int i = 0; i < 5; i++) Assert.IsNull(board.OnSignal("task_done:harvest", 3), "one task_done:harvest per plant: still one completion");
            Assert.AreEqual(2, board.Entries.Count(e => e.Done));
        }

        [Test]
        public void TheNewKindsAreCompletedByRealTeammateSignals()
        {
            foreach (var def in CommissionCatalog.All)
            {
                if (def.Kind == CommissionKind.Tea) continue;   // gift:tea_cup: our own hand-over (SocialCoordinator)
                Assert.IsTrue(TeammateSignals.IsReal(def.PanelSignal), def.Id + ": " + def.PanelSignal + " must be a real teammate signal");
            }
            var board = new CommissionBoard { Capacity = 5, MaxActive = 5 };
            board.Post(CommissionKind.MilkCow, 0);
            board.Post(CommissionKind.Till, 0);
            board.Post(CommissionKind.ShearSheep, 0);
            board.Post(CommissionKind.Houseplant, 0);
            Assert.AreEqual(CommissionKind.Till, board.OnSignal("tilled:plot_4", 1).Kind);
            Assert.AreEqual(CommissionKind.MilkCow, board.OnSignal("milked:cow", 1).Kind);
            Assert.IsNull(board.OnSignal("sheared:cow", 1));
            Assert.AreEqual(CommissionKind.ShearSheep, board.OnSignal("sheared:sheep", 1).Kind);
            Assert.AreEqual(CommissionKind.Houseplant, board.OnSignal("task_done:water_houseplant", 1).Kind);
            Assert.IsNull(board.OnSignal("task_done:water_houseplant", 2), "the repeat after a day update pays nothing more");
        }

        [Test]
        public void TheDishIsHandedOutOnlyOnceADay()
        {
            var board = NewBoard();
            Assert.IsTrue(board.CanPost(CommissionKind.Dish));
            board.OnSignal("served:dish", 1);   // the player served lunch before she asked: Yunfan raises it once a day
            Assert.IsTrue(board.UsedToday(CommissionKind.Dish));
            Assert.IsFalse(board.CanPost(CommissionKind.Dish), "served:dish cannot come again today");
            Assert.IsTrue(board.CanPost(CommissionKind.Water));
            board.ClearDone();   // 08:00
            Assert.IsTrue(board.CanPost(CommissionKind.Dish), "a new day");
            board.Post(CommissionKind.Dish, 2);
            Assert.IsNotNull(board.OnSignal("served:dish", 3));
            Assert.IsFalse(board.CanPost(CommissionKind.Dish));
        }

        // ------------------------------------------------------------------ Day 2 harvest fallback

        static (Director D, FakeActor A, Blackboard B) Day2Harvest()
        {
            var lib = new StoryLibrary();
            lib.AddScript("reactions.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/reactions.story")));
            lib.AddScript("day1.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/day1.story")));
            lib.AddScript("day2.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/day2.story")));
            lib.LoadLines(File.ReadAllText(Path.Combine(DataFolder, "lines.csv")), "lines.csv");
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { LineDuration = 1, PlayerDistance = 1f, PathDistance = 1f, PlayerToTarget = 1f };
            var d = new Director(lib, board, actor);
            return (d, actor, board);
        }

        [Test]
        public void UnripeCropsFallBackOnceAndCookingGoesOn()
        {
            var (d, actor, board) = Day2Harvest();
            Assert.IsNotNull(d.JumpToTask("d2_harvest"));
            for (double t = 0; t < 200 && !board.GetBool("d2.harvest_done"); t += 0.25) { actor.Now = t; d.Tick(); }
            Assert.IsTrue(board.GetBool("d2.harvest_done"), "the beat does not wait forever for task_done:harvest");
            Assert.AreEqual(1, actor.Log.Count(e => e == "say L_d2_harvest_later"), "the fallback line once");
            Assert.AreEqual(2, actor.Log.Count(e => e == "say L_d2_harvest_nudge"), "two nudges first");
            CollectionAssert.DoesNotContain(actor.Log, "say L_d2_harvest_kitchen", "nothing was harvested to take along");
            Assert.IsTrue(board.GetBool("d2.harvest_skipped"));
            double end = actor.Now + 30;
            for (double t = actor.Now; t < end; t += 0.25) { actor.Now = t; d.Tick(); }
            Assert.AreEqual(1, actor.Log.Count(e => e == "say L_d2_harvest_later"), "still once");
        }

        [Test]
        public void ARealHarvestSkipsTheFallback()
        {
            var (d, actor, board) = Day2Harvest();
            Assert.IsNotNull(d.JumpToTask("d2_harvest"));
            for (double t = 0; t < 20; t += 0.25) { actor.Now = t; d.Tick(); }
            d.PostSignal("task_done:harvest");
            d.PostSignal("task_done:harvest");   // one per plant
            for (double t = 20; t < 80 && !board.GetBool("d2.harvest_done"); t += 0.25) { actor.Now = t; d.Tick(); }
            Assert.IsTrue(board.GetBool("d2.harvest_done"));
            CollectionAssert.DoesNotContain(actor.Log, "say L_d2_harvest_later");
            CollectionAssert.Contains(actor.Log, "say L_d2_harvest_good");
            CollectionAssert.Contains(actor.Log, "say L_d2_harvest_kitchen");
        }

        // ------------------------------------------------------------------ item names (ItemCatalog built-in excludes are these)

        [Test]
        public void TeammatesLookAlikeNamesAreNotTheItems()
        {
            string[] gate = { "gatekey" }, gateEx = { "standin", "gatekeyspot" };
            Assert.IsTrue(ItemRules.Matches(new[] { "GateKey_Front", "Locked Tunnel Gates" }, null, gate, null, gateEx), "the real key");
            Assert.IsTrue(ItemRules.Matches(new[] { "Visual", "GateKey_Front" }, null, gate, null, gateEx), "a child of the real key");
            Assert.IsFalse(ItemRules.Matches(new[] { "GateKey_StandIn", "GateKey", "Cellar" }, null, gate, null, gateEx), "the hidden stand-in, even under 'GateKey'");
            Assert.IsFalse(ItemRules.Matches(new[] { "GateKeySpot", "GateKey" }, null, gate, null, gateEx));
            string[] old = { "olddoorkey" }, oldEx = { "pedestal", "olddoorkeyspot" };
            Assert.IsTrue(ItemRules.Matches(new[] { "OldDoorKey" }, null, old, null, oldEx));
            Assert.IsFalse(ItemRules.Matches(new[] { "OldDoorKeyPedestal", "Exterior Maze" }, null, old, null, oldEx));
            Assert.IsFalse(ItemRules.Matches(new[] { "OldDoorKeySpot", "OldDoorKeyPedestal" }, null, old, null, oldEx));
            string[] cup = { "teacup", "tea_cup", "cup", "mug" }, cupEx = { "cupboard" };
            Assert.IsTrue(ItemRules.Matches(new[] { "TeaCup", "Kitchen" }, null, cup, null, cupEx));
            Assert.IsFalse(ItemRules.Matches(new[] { "CupboardKnob", "Kitchen" }, null, cup, null, cupEx));
            Assert.IsTrue(ItemRules.Matches(new[] { "Harvested Carrot" }, null, new[] { "carrot" }, null, null));
        }
    }
}
