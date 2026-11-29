using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>O1: outfits — swap windows, requests, default outfit table and the DSL command (pure logic).</summary>
    public class O1OutfitTests : StoryTestBase
    {
        [Test]
        public void SwapOnlyInTheTwoWindows()
        {
            Assert.IsTrue(OutfitWindow.CanSwap(new OutfitWindowState { ScreenBlack = true }), "black screen");
            Assert.IsTrue(OutfitWindow.CanSwap(new OutfitWindowState { NpcInStudy = true, DoorClosed = true, SightBlocked = true }), "study");
            Assert.IsFalse(OutfitWindow.CanSwap(new OutfitWindowState()));
            Assert.IsFalse(OutfitWindow.CanSwap(new OutfitWindowState { DoorClosed = true, SightBlocked = true }), "elsewhere");
            Assert.IsFalse(OutfitWindow.CanSwap(new OutfitWindowState { NpcInStudy = true, SightBlocked = true }), "door open");
            Assert.IsFalse(OutfitWindow.CanSwap(new OutfitWindowState { NpcInStudy = true, DoorClosed = true }), "seen through a gap");
        }

        [Test]
        public void RequestIsIdempotentAndNeverHangs()
        {
            var r = new OutfitRequests(OutfitKeys.Work);
            Assert.IsTrue(r.Request(OutfitKeys.Work, 0, 20));
            Assert.IsFalse(r.IsPending, "already worn = done at once");
            Assert.IsFalse(r.Request("armor", 0, 20), "unknown key");

            Assert.IsTrue(r.Request(OutfitKeys.Kitchen, 0, 20));
            Assert.IsTrue(r.Request(OutfitKeys.Kitchen, 15, 20), "repeated: keeps the first deadline");
            Assert.AreEqual(OutfitAction.None, r.Tick(1, true, false, false), "loaded, but the player can see her");
            Assert.AreEqual(OutfitAction.None, r.Tick(2, false, false, true), "window open, but not loaded");
            Assert.AreEqual(OutfitAction.TimedOut, r.Tick(20, true, false, false));
            Assert.IsFalse(r.IsPending);
            Assert.AreEqual(OutfitKeys.Work, r.Current, "old outfit kept");

            r.Request(OutfitKeys.Kitchen, 30, 20);
            Assert.AreEqual(OutfitAction.Swap, r.Tick(31, true, false, true));
            r.Complete(OutfitKeys.Kitchen);
            Assert.AreEqual(OutfitKeys.Kitchen, r.Current);
            Assert.IsFalse(r.IsPending);

            r.Request(OutfitKeys.Sleepwear, 40, 20);
            Assert.AreEqual(OutfitAction.Failed, r.Tick(41, false, true, true), "resource missing: ends at once");
            Assert.AreEqual(OutfitKeys.Kitchen, r.Current);
        }

        [Test]
        public void DefaultOutfitTable()
        {
            var table = new NpcOutfitSchedule();
            var board = new Blackboard();
            string Key(bool story = true) => table.KeyFor(board, story);

            Assert.AreEqual(OutfitKeys.Work, Key(), "Day 1 start (no day key yet)");
            board.Set("day", 1);
            board.Set("d1.tea_done", true);
            Assert.AreEqual(OutfitKeys.Stargazing, Key(), "Day 1 after tea");
            board.Set("day", 2);
            Assert.AreEqual(OutfitKeys.Kitchen, Key(), "Day 2 morning: yesterday's key no longer counts");
            board.Set("d2.lunch_done", true);
            Assert.AreEqual(OutfitKeys.Sleepwear, Key(), "Day 2 rest");
            board.Set("day", 3);
            Assert.AreEqual(OutfitKeys.Work, Key(), "Day 3");
            board.Set("day", 9);
            Assert.AreEqual(OutfitKeys.Work, Key());
            board.Set("day", 2);
            Assert.AreEqual(OutfitKeys.Work, Key(false), "sandbox / farm life / ending B");

            Assert.AreEqual(OutfitKeys.Kitchen, table.KeyForMorning(2));
            Assert.AreEqual(OutfitKeys.Work, table.KeyForMorning(3));
        }

        [Test]
        public void DslCommandParsesAndValidatesTheKey()
        {
            var lib = new StoryLibrary();
            lib.AddScript("o1.story", "task t once when !x\n  outfit stargazing\n  outfit armor\n  set x true\nend\n");
            var step = lib.Find("t").Steps.OfType<OutfitStep>().First();
            Assert.AreEqual(OutfitKeys.Stargazing, step.Key);
            var errors = StoryValidator.Validate(lib).Where(e => e.IsError).ToList();
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("armor", errors[0].ToString());
            Assert.IsNull(SignalMemory.SeenKey(OutfitKeys.SignalChangedPrefix + OutfitKeys.Work), "not recorded (no save field)");
        }
    }
}
