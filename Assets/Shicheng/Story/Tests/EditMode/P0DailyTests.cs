using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>P0: sleep-state keys, good morning / good night reactions and the Day 1-2 bedtime constraint (reactions.story).</summary>
    public class P0DailyTests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";

        [Test]
        public void SleepSignalsKeepReadOnlyUnsavedKeys()
        {
            var board = new Blackboard();
            SignalMemory.Record(board, "player_in_bed");
            Assert.IsTrue(board.GetBool(SignalMemory.PlayerInBedKey));
            SignalMemory.Record(board, "sleep:start");
            Assert.IsTrue(board.GetBool(SignalMemory.PlayerAsleepKey));
            SignalMemory.Record(board, "player_awake");
            Assert.IsFalse(board.GetBool(SignalMemory.PlayerAsleepKey));
            Assert.IsFalse(board.GetBool(SignalMemory.PlayerInBedKey), "waking up = out of bed");
            Assert.IsTrue(board.GetBool("seen.player_awake"));
            SignalMemory.Record(board, "player_in_bed");
            SignalMemory.Record(board, "player_out_of_bed");
            Assert.IsFalse(board.GetBool(SignalMemory.PlayerInBedKey));

            board.Set(SignalMemory.PlayerInBedKey, true);
            Assert.IsFalse(board.GetBool(SignalMemory.PlayerInBedKey), "read-only for scripts");
            Assert.IsFalse(SignalMemory.IsSaved(SignalMemory.PlayerInBedKey));
            Assert.IsFalse(SignalMemory.IsSaved(SignalMemory.PlayerAsleepKey));
            Assert.IsTrue(SignalMemory.IsSaved("bed_locked"));
        }

        static StoryLibrary LoadShipped()
        {
            var lib = new StoryLibrary();
            lib.AddScript("day1.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/day1.story")));
            lib.AddScript("reactions.story", File.ReadAllText(Path.Combine(DataFolder, "reactions.story")));
            lib.LoadLines(File.ReadAllText(Path.Combine(DataFolder, "lines.csv")), "lines.csv");
            return lib;
        }

        static Director Make(StoryLibrary lib, FakeActor actor, Blackboard board)
        {
            lib.ApplyDefaults(board);
            return new Director(lib, board, actor) { AutoRunStory = false };
        }

        [Test]
        public void GoodMorningFromDayThreeWhenThePlayerWakes()
        {
            var lib = LoadShipped();
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = Make(lib, actor, board);
            d.PostSignal("player_awake");
            d.Tick();
            Assert.IsFalse(d.Reaction.IsActive, "day 1: the story greets the player itself");

            board.Set("day", 3);
            actor.Now = 20;
            d.PostSignal("player_awake");
            d.Tick();
            Assert.AreEqual("react_good_morning", d.Reaction.Task?.Id);
            CollectionAssert.IsSubsetOf(new[] { "goto bedroom_door", "goto bed_side" }, actor.Log);
            Assert.AreEqual(1, actor.Count("say L_r_morning"));
        }

        [Test]
        public void AfterADeathSheIsAlreadyByTheBed()
        {
            var lib = LoadShipped();
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = Make(lib, actor, board);
            board.Set("day", 4);
            board.Set("wake.after_death", true);
            d.PostSignal("player_awake");
            d.Tick();
            Assert.AreEqual(0, actor.Count("goto bedroom_door"));
            Assert.AreEqual(0, actor.Count("goto bed_side"), "B1 patch: she is warped to the bed, not walking");
            Assert.AreEqual(1, actor.Count("warp bed_side player"), "warp bed_side face=player onlyUnseen=false");
            actor.Now = 2;
            d.Tick();
            Assert.AreEqual(1, actor.Count("say L_r_morning_after"));
            actor.Now = 4.1;   // line over
            d.Tick();
            Assert.IsFalse(board.GetBool("wake.after_death"));
        }

        [Test]
        public void GoodNightOnlyWhileThePlayerIsUp()
        {
            var lib = LoadShipped();
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = Make(lib, actor, board);
            board.Set("day", 3);
            board.SetSystem("activity", StoryValue.From("sleep"));
            SignalMemory.Record(board, "player_in_bed");
            d.Tick();
            Assert.IsFalse(d.Reaction.IsActive, "player already in bed");
            SignalMemory.Record(board, "player_out_of_bed");
            d.Tick();
            Assert.AreEqual("react_good_night", d.Reaction.Task?.Id);
            actor.Now = 5;
            d.Tick();
            Assert.AreEqual(1, actor.Count("say L_r_goodnight"));
            Assert.IsTrue(board.GetBool("night.greeted"));
        }

        [Test]
        public void BedtimeDrowsinessRequestsTheEyeTransition()
        {
            var lib = LoadShipped();
            var actor = new FakeActor();
            var board = new Blackboard();
            var emitted = new List<string>();
            var runner = new TaskRunner(lib, board, actor);
            runner.Emitted += emitted.Add;
            runner.Start(lib.Find("bedtime_drowsy"));
            TickAt(runner, actor, 0);
            TickAt(runner, actor, 59);
            Assert.IsEmpty(emitted);
            TickAt(runner, actor, 60.1);
            Assert.AreEqual(1, actor.Count("think L_r_think_tired"));
            TickAt(runner, actor, 62);
            CollectionAssert.AreEqual(new[] { "vision:drowsy" }, emitted);
            TickAt(runner, actor, 125);
            CollectionAssert.AreEqual(new[] { "vision:drowsy", "sleep:request" }, emitted);
            Assert.AreEqual(RunnerState.Finished, runner.State);

            // Getting into bed in time: straight to sleep, no drowsiness.
            emitted.Clear();
            actor.Now = 200;
            runner.Start(lib.Find("bedtime_drowsy"));
            TickAt(runner, actor, 200);
            SignalMemory.Record(board, "player_in_bed");
            TickAt(runner, actor, 210);
            CollectionAssert.AreEqual(new[] { "sleep:request" }, emitted);
        }

        [Test]
        public void BedRefusedThinksOnlyWhenLocked()
        {
            var lib = LoadShipped();
            var actor = new FakeActor();
            var board = new Blackboard();
            var d = Make(lib, actor, board);
            d.PostSignal("bed_refused");
            d.Tick();
            Assert.IsFalse(d.Reaction.IsActive);
            board.Set("bed_locked", true);
            d.PostSignal("bed_refused");
            d.Tick();
            Assert.AreEqual("react_bed_refused", d.Reaction.Task?.Id);
            Assert.AreEqual(1, actor.Count("think L_r_think_bed_locked"));
        }

        [Test]
        public void ShippedReactionsValidate()
        {
            var lib = LoadShipped();
            var issues = StoryValidator.Validate(lib);
            Assert.IsFalse(issues.Any(i => i.IsError), string.Join("\n", issues));
            Assert.IsFalse(issues.Any(i => i.Message.Contains("player_in_bed") || i.Message.Contains("player_asleep")),
                "sleep-state keys are known: " + string.Join("\n", issues));
        }
    }
}
