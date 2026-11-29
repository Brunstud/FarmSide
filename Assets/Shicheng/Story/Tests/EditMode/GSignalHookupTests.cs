using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// G (teammate hook-up): the real signal names of Yunfan / Zijian against our matching, the "already happened" latch of
    /// wait_signal ... seen, the bed entrance (debounce, sleep_day1, refusals) and the day announcement. Pure logic.
    /// </summary>
    public class GSignalHookupTests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";

        static string Read(string relative) => File.ReadAllText(Path.Combine(DataFolder, relative)).Replace("\r\n", "\n");

        static StoryLibrary Shipped()
        {
            var lib = new StoryLibrary();
            lib.AddScript("reactions.story", Read("Scripts/reactions.story"));
            foreach (var f in new[] { "day1.story", "day2.story", "d3_main.story", "d3_tea.story", "kuri_social.story" })
                lib.AddScript(f, Read("Scripts/" + f));
            lib.LoadLines(Read("lines.csv"), "lines.csv");
            return lib;
        }

        // ------------------------------------------------------------------ wildcards: several ':' and '@'

        [TestCase("sowed:*", "sowed:plot_1:carrot", true)]
        [TestCase("sowed:plot_1:*", "sowed:plot_1:tomato", true)]
        [TestCase("sowed:plot_1:*", "sowed:plot_2:carrot", false)]
        [TestCase("sowed:plot_*:carrot", "sowed:plot_6:carrot", true)]
        [TestCase("item_placed:hand_mirror@*", "item_placed:hand_mirror@fireplace", true)]
        [TestCase("item_placed:*@fireplace", "item_placed:hand_mirror@fireplace", true)]
        [TestCase("item_placed:hand_mirror@*", "item_placed:study_key@fireplace", false)]
        [TestCase("fed:sheep", "fed:cow", false)]
        [TestCase("player_in_bed:*", "player_in_bed:12", true)]
        public void WildcardsSpanColonsAndAt(string pattern, string signal, bool expected)
        {
            Assert.AreEqual(expected, SignalPattern.Match(pattern, signal));
        }

        [Test]
        public void SeenKeysOfMultiPartSignalsAreFoundByPattern()
        {
            var board = new Blackboard();
            SignalMemory.Record(board, "sowed:plot_4:tomato");
            SignalMemory.Record(board, "item_placed:hand_mirror@fireplace");
            Assert.IsTrue(SignalMemory.AnySeen(board, "sowed:plot_*:tomato", out var m1));
            Assert.AreEqual("sowed:plot_*:tomato", m1);
            Assert.IsFalse(SignalMemory.AnySeen(board, "sowed:plot_*:carrot", out _));
            Assert.IsTrue(SignalMemory.AnySeen(board, "item_placed:hand_mirror@*", out _));
            Assert.IsFalse(SignalMemory.AnySeen(board, "tilled:plot_*", out _));
            Assert.AreEqual("seen.item_placed.hand_mirror.*", SignalMemory.SeenKeyPattern("item_placed:hand_mirror@*"));
        }

        // ------------------------------------------------------------------ the real names

        [TestCase("tilled:plot_3")]
        [TestCase("sowed:plot_2:tomato")]
        [TestCase("watered:plot_6")]
        [TestCase("fertilized:plot_1")]
        [TestCase("task_done:harvest")]
        [TestCase("gate_open:front")]
        [TestCase("fed:cow")]
        [TestCase("milked:cow")]
        [TestCase("sheared:sheep")]
        [TestCase("player_in_bed:2")]
        [TestCase("kettle_filled")]
        [TestCase("stove_on")]
        [TestCase("chopped:tomato")]
        [TestCase("washed:plate_2")]
        [TestCase("served:dish")]
        [TestCase("radio_on")]
        [TestCase("anomaly:radio_sos")]
        [TestCase("candle_lit:candle_2")]
        [TestCase("clue:safe_note")]
        [TestCase("light_on:bedroom")]
        [TestCase("item_placed:hand_mirror@fireplace")]
        [TestCase("door_tamper:study_door")]
        [TestCase("task_done:tune_radio")]
        [TestCase("task_done:restore_power")]
        public void EveryReturnedSignalIsRegisteredAsReal(string signal)
        {
            Assert.IsTrue(TeammateSignals.IsReal(signal), signal);
            StringAssert.DoesNotStartWith("?", SignalCatalog.SuggestOwner(signal, SignalUseKind.Wait, null), signal);
        }

        [Test]
        public void RetiredNamesAreNotRealAndNoShippedScriptWaitsForThem()
        {
            Assert.IsFalse(TeammateSignals.IsReal("task_done:kitchen_light"));
            Assert.IsTrue(TeammateSignals.IsRetired("task_done:kitchen_light"));
            var never = StoryValidator.Validate(Shipped()).Where(i => i.Message.Contains("would never end")).Select(i => i.ToString()).ToList();
            Assert.IsEmpty(never, string.Join("\n", never));

            var bad = new StoryLibrary();
            bad.AddScript("bad.story", "task t priority=story once\n  wait_signal task_done:kitchen_light\nend\n");
            Assert.IsTrue(StoryValidator.Validate(bad).Any(i => i.Message.Contains("would never end")), "a retired wait is reported");
        }

        [Test]
        public void SignalLogLabelsTheSource()
        {
            Assert.AreEqual("Yunfan", TeammateSignals.SourceLabel("player_in_bed:3", false, false));
            Assert.AreEqual("Zijian", TeammateSignals.SourceLabel("fed:sheep", false, false));
            Assert.AreEqual("Panel", TeammateSignals.SourceLabel("fed:sheep", true, false));
            Assert.AreEqual("Shicheng", TeammateSignals.SourceLabel("day_tick:2", false, true));
            Assert.AreEqual("Scene", TeammateSignals.SourceLabel("something:else", false, false));
        }

        // ------------------------------------------------------------------ "already happened" latch

        static Director Run(string script, Blackboard board, FakeActor actor)
        {
            var lib = new StoryLibrary();
            lib.AddScript("t.story", script);
            lib.ApplyDefaults(board);
            return new Director(lib, board, actor);
        }

        [Test]
        public void WaitSignalSeenPassesAtOnceWhenTheSignalCameBefore()
        {
            var board = new Blackboard();
            var actor = new FakeActor();
            SignalMemory.Record(board, "tilled:plot_3");
            var d = Run("var ok false\nvar plain false\ntask t priority=story once\n  wait_signal tilled:plot_* seen timeout=30\n  set ok true\nend\n", board, actor);
            actor.Now = 0; d.Tick();
            actor.Now = 0.25; d.Tick();
            Assert.IsTrue(board.GetBool("ok"), "the earlier tilled:plot_3 counts");

            var board2 = new Blackboard();
            SignalMemory.Record(board2, "tilled:plot_3");
            var d2 = Run("var ok false\ntask t priority=story once\n  wait_signal tilled:plot_* timeout=30\n  set ok true\nend\n", board2, new FakeActor());
            d2.Tick();
            Assert.IsFalse(board2.GetBool("ok"), "without 'seen' only a new signal counts");
        }

        [Test]
        public void TheDay1FieldLessonPassesWhenTheFarmWorkWasDoneEarly()
        {
            var lib = Shipped();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { LineDuration = 1, PlayerDistance = 1f, PathDistance = 1f, PlayerToTarget = 1f };
            var d = new Director(lib, board, actor);
            foreach (var s in new[] { "tilled:plot_1", "sowed:plot_1:carrot", "fertilized:plot_1", "watered:plot_1" }) d.PostSignal(s);
            Assert.IsNotNull(d.JumpToTask("d1_field"));
            for (double t = 0; t < 40 && !board.GetBool("d1.field_done"); t += 0.25) { actor.Now = t; d.Tick(); }
            Assert.IsTrue(board.GetBool("d1.field_done"), "no wait stays open");
            Assert.IsFalse(actor.Log.Any(e => e.StartsWith("say L_d1_till_nudge") || e.StartsWith("say L_d1_fert_nudge") || e.StartsWith("say L_d1_water_nudge")),
                "no nudge for work already done: " + string.Join(", ", actor.Log));
            // K-B: all four steps were already done: no explanations, one short line for the whole run, then the beat goes on.
            foreach (var intro in new[] { "L_d1_till", "L_d1_sow", "L_d1_fert", "L_d1_water" })
                CollectionAssert.DoesNotContain(actor.Log, "say " + intro, intro + " is not explained again: " + string.Join(", ", actor.Log));
            Assert.AreEqual(1, actor.Log.Count(e => e == "say L_d1_all_done_2"), "one summary line: " + string.Join(", ", actor.Log));
            CollectionAssert.DoesNotContain(actor.Log, "say L_d1_till_good", "no separate praise inside the merged run");
            Assert.That(actor.Log.IndexOf("say L_d1_all_done_2") < actor.Log.IndexOf("say L_d1_field_done"), "the summary comes before the wrap-up");
        }

        [Test]
        public void TheDay1DressBeatPassesWhenAlreadyDressed()
        {
            var lib = Shipped();
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { LineDuration = 1, PlayerDistance = 1f, PathDistance = 1f, PlayerToTarget = 1f };
            var d = new Director(lib, board, actor);
            d.PostSignal("task_done:get_dressed");
            Assert.IsNotNull(d.JumpToTask("d1_dress"));
            for (double t = 0; t < 20 && !board.GetBool("d1.dressed"); t += 0.25) { actor.Now = t; d.Tick(); }
            Assert.IsTrue(board.GetBool("d1.dressed"));
            CollectionAssert.Contains(actor.Log, "say L_d1_dress_found");
            Assert.IsFalse(actor.Log.Any(e => e.StartsWith("say L_d1_dress_nudge")));
        }

        // ------------------------------------------------------------------ bed

        [Test]
        public void BedGrabsAreDebouncedAndSleepDay1NeverSleeps()
        {
            var bed = new BedEntry();
            Assert.IsTrue(bed.Accept("player_in_bed:1", 10.0));
            Assert.IsFalse(bed.Accept("task_done:sleep_day1", 10.0), "Day 1's old signal never asks for sleep");
            Assert.IsFalse(bed.Accept("player_in_bed:1", 10.4), "a repeat within 1 s is ignored");
            Assert.IsFalse(bed.Accept("player_in_bed", 10.9));
            Assert.IsTrue(bed.Accept("player_in_bed:1", 11.1), "after 1 s it counts again");
            Assert.IsFalse(bed.Accept("player_out_of_bed:1", 20.0));
        }

        [Test]
        public void SleepDay1AndPlayerInBedTogetherSleepOnce()
        {
            var bed = new BedEntry();
            var board = new Blackboard();
            bool sleeping = false;
            int sleeps = 0;
            // one pillow grab on Day 1 at 23:30: Bed.cs raises player_in_bed:1 then task_done:sleep_day1; the player keeps grabbing
            foreach (var (signal, t) in new[] { ("player_in_bed:1", 0.0), ("task_done:sleep_day1", 0.0), ("player_in_bed:1", 0.3), ("player_in_bed:1", 1.5), ("player_in_bed:1", 3.0) })
            {
                if (!bed.Accept(signal, t)) continue;
                var decision = SleepRules.Decide(sleeping, false, 23.5f, board);
                if (decision == SleepDecision.Sleep) { sleeping = true; sleeps++; }
            }
            Assert.AreEqual(1, sleeps);
        }

        [Test]
        public void RefusedGrabsDoNotLeaveThePlayerInBed()
        {
            Assert.IsTrue(BedEntry.ClearsInBed(SleepDecision.Locked));
            Assert.IsTrue(BedEntry.ClearsInBed(SleepDecision.TooEarly));
            Assert.IsTrue(BedEntry.ClearsInBed(SleepDecision.Blocked));
            Assert.IsFalse(BedEntry.ClearsInBed(SleepDecision.Held), "sleep.hold: lying in bed, waiting for her good night");
            Assert.IsFalse(BedEntry.ClearsInBed(SleepDecision.Sleep));
        }

        // ------------------------------------------------------------------ day numbers

        [Test]
        public void ADayThatChangedWithoutATickIsAnnouncedOnce()
        {
            var days = new DayService();
            Assert.AreEqual(0, days.Announce(1), "Day 1 needs no tick");
            days.NoteAnnounced(2);   // the sleep transition raised day_tick:2
            Assert.AreEqual(0, days.Announce(2));
            Assert.AreEqual(3, days.Announce(3), "script fallback 'set day 3' -> day_tick:3");
            Assert.AreEqual(0, days.Announce(3), "once");
            Assert.AreEqual(0, days.Announce(2), "debug moved the day back: nothing to announce");
            Assert.AreEqual(3, days.Announce(3), "and forward again: announced again (teammates ignore n <= their day)");
        }
    }
}
