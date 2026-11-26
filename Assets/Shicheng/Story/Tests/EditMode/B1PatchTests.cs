using System.IO;
using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>B1 patch: warp, look-up detection, free mode (mode.free) and the shipped scripts that use them.</summary>
    public class B1PatchTests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";
        const string LookUpSignal = "player:look_up";

        // ------------------------------------------------------------------ warp: parsing

        [Test]
        public void WarpParsesDefaultsAndOptions()
        {
            var lib = Load(
                "task t\n" +
                "  warp bed_side\n" +
                "  warp bed_side face=player onlyUnseen=false\n" +
                "  warp bed_side face=point onlyUnseen=true\n" +
                "end\n");
            var s = lib.Find("t").Steps;
            var a = (WarpStep)s[0];
            Assert.AreEqual("bed_side", a.PointId);
            Assert.IsFalse(a.FacePlayer, "default face=point");
            Assert.IsTrue(a.OnlyUnseen, "default onlyUnseen=true");
            var b = (WarpStep)s[1];
            Assert.IsTrue(b.FacePlayer);
            Assert.IsFalse(b.OnlyUnseen);
            Assert.IsFalse(((WarpStep)s[2]).FacePlayer);
        }

        [Test]
        public void WarpErrors()
        {
            var lib = new StoryLibrary();
            lib.AddScript("bad.story", "task t\n  warp\n  warp a face=sky\n  warp a onlyUnseen=maybe\n  warp a b\n  warp a speed=2\nend\n");
            var errors = lib.Issues.Where(e => e.IsError).Select(e => e.ToString()).ToList();
            Assert.AreEqual(5, errors.Count, string.Join("\n", errors));
        }

        [Test]
        public void WarpPointIsCheckedByTheValidator()
        {
            var lib = Load("task t\n  warp nowhere\nend\n");
            var issues = StoryValidator.Validate(lib, new[] { "bed_side" });
            Assert.IsTrue(issues.Any(i => i.IsError && i.ToString().Contains("nowhere")), "warp target must be a known NPCPoint");
        }

        // ------------------------------------------------------------------ warp: running

        [Test]
        public void WarpIsInstantWhenTheyAreOutOfView()
        {
            var lib = Load("line L1 \"Hi\"\ntask t\n  warp a\n  say L1\nend\n");
            var actor = new FakeActor { Unseen = true };
            var runner = StartTask(lib, "t", actor, new Blackboard());
            TickAt(runner, actor, 0);
            Assert.AreEqual("warp a point", actor.Log[0]);
            Assert.AreEqual(0, actor.Count("goto a"));
            Assert.AreEqual("say L1", actor.Log[1], "the next step runs in the same tick");
        }

        [Test]
        public void WarpWithoutOnlyUnseenIgnoresTheView()
        {
            var lib = Load("task t\n  warp a face=player onlyUnseen=false\nend\n");
            var actor = new FakeActor { Unseen = false };
            var runner = StartTask(lib, "t", actor, new Blackboard());
            TickAt(runner, actor, 0);
            CollectionAssert.AreEqual(new[] { "warp a player" }, actor.Log);
            Assert.AreEqual(RunnerState.Finished, runner.State);
        }

        [Test]
        public void WarpRetriesEveryQuarterSecondUntilUnseen()
        {
            var lib = Load("task t\n  warp a\nend\n");
            var actor = new FakeActor { Unseen = false };
            var runner = StartTask(lib, "t", actor, new Blackboard());
            TickAt(runner, actor, 0);
            Assert.AreEqual(RunnerState.Running, runner.State);
            Assert.AreEqual(0, actor.Count("warp a point"));

            actor.Unseen = true;
            TickAt(runner, actor, 0.1);   // too early for the next attempt
            Assert.AreEqual(RunnerState.Running, runner.State);
            TickAt(runner, actor, 0.26);
            Assert.AreEqual(RunnerState.Finished, runner.State);
            Assert.AreEqual(1, actor.Count("warp a point"));
            Assert.IsEmpty(Warnings);
        }

        [Test]
        public void WarpWalksThereWithAWarningAfterFiveSeconds()
        {
            var lib = Load("line L1 \"Hi\"\ntask t\n  warp a\n  say L1\nend\n");
            var actor = new FakeActor { Unseen = false };
            var runner = StartTask(lib, "t", actor, new Blackboard());
            TickAt(runner, actor, 0);
            TickAt(runner, actor, 2);
            TickAt(runner, actor, 4.9);
            Assert.AreEqual(RunnerState.Running, runner.State);
            Assert.AreEqual(0, actor.Count("goto a"));
            Assert.IsEmpty(Warnings);

            TickAt(runner, actor, 5.0);   // limit reached: warning + walk (the fake arrives at once)
            Assert.AreEqual(1, actor.Count("goto a"));
            Assert.AreEqual(0, actor.Count("warp a point"));
            Assert.AreEqual(1, Warnings.Count, string.Join("\n", Warnings));
            StringAssert.Contains("walking there instead", Warnings[0]);
            Assert.AreEqual(1, actor.Count("say L1"), "the story goes on after the walk");
        }

        [Test]
        public void FailedWarpFallsBackToWalking()
        {
            var lib = Load("task t\n  warp a face=player\nend\n");
            var actor = new FakeActor { WarpResult = false };
            var runner = StartTask(lib, "t", actor, new Blackboard());
            TickAt(runner, actor, 0);
            Assert.AreEqual(1, actor.Count("goto a"));
            Assert.AreEqual(1, actor.Count("face player"), "face=player is kept when she walks");
            Assert.AreEqual(1, Warnings.Count);
            StringAssert.Contains("failed", Warnings[0]);
        }

        [Test]
        public void InterruptedWarpWalkStopsMoving()
        {
            var lib = Load("task t\n  warp a\nend\n");
            var actor = new FakeActor { Unseen = false, StatusAfterMoveCommand = MoveStatus.Moving };
            var runner = StartTask(lib, "t", actor, new Blackboard());
            TickAt(runner, actor, 0);
            TickAt(runner, actor, 5);   // fallback walk starts, still moving
            Assert.AreEqual(1, actor.Count("goto a"));
            runner.Pause();
            Assert.AreEqual(1, actor.Count("stop"));
        }

        // ------------------------------------------------------------------ view cone

        // Direction at yaw (to the right) / pitch (up) degrees from +Z, plain maths (no native Quaternion calls).
        static Vector3 Dir(float yaw, float pitch)
        {
            float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
        }

        [Test]
        public void ViewConeIsFiftyFiveDegreesEitherSide()
        {
            var head = new Vector3(0, 1.6f, 0);
            var forward = Vector3.forward;
            Assert.IsTrue(ViewCone.Contains(head, forward, head + Dir(0, 0) * 5f));
            Assert.IsTrue(ViewCone.Contains(head, forward, head + Dir(54, 0) * 5f));
            Assert.IsTrue(ViewCone.Contains(head, forward, head + Dir(-54, 0) * 5f));
            Assert.IsFalse(ViewCone.Contains(head, forward, head + Dir(56, 0) * 5f));
            Assert.IsFalse(ViewCone.Contains(head, forward, head + Dir(-90, 0) * 5f));
            Assert.IsFalse(ViewCone.Contains(head, forward, head + Dir(180, 0) * 5f), "behind the player");
            Assert.IsFalse(ViewCone.Contains(head, forward, head + Dir(0, 60) * 5f), "too far up is outside too");
            Assert.IsTrue(ViewCone.Contains(head, forward, head), "on top of the player counts as seen");
        }

        // ------------------------------------------------------------------ look up

        [Test]
        public void LookUpFiresAfterThreeSecondsAtFortyFiveDegrees()
        {
            var d = new LookUpDetector();
            bool fired = false;
            for (int i = 0; i < 29; i++) fired |= d.Update(50f, 0.1f);
            Assert.IsFalse(fired, "2.9 s is not enough");
            Assert.IsTrue(d.Update(50f, 0.1f), "3.0 s");
            Assert.IsFalse(d.Update(50f, 0.1f), "fires once");
        }

        [Test]
        public void LookUpBelowTheThresholdDoesNotCountAndBreaksTheHold()
        {
            var d = new LookUpDetector();
            for (int i = 0; i < 100; i++) Assert.IsFalse(d.Update(44f, 0.1f));
            for (int i = 0; i < 20; i++) d.Update(60f, 0.1f);
            Assert.IsFalse(d.Update(40f, 0.1f));
            Assert.AreEqual(0f, d.Held, 1e-6, "dropping below 45 restarts the hold");
            for (int i = 0; i < 29; i++) Assert.IsFalse(d.Update(60f, 0.1f));
            Assert.IsTrue(d.Update(60f, 0.1f));
        }

        [Test]
        public void LookUpRearmsOnlyBelowThirtyDegrees()
        {
            var d = new LookUpDetector();
            Assert.IsTrue(d.Update(80f, 3f));
            for (int i = 0; i < 100; i++) Assert.IsFalse(d.Update(80f, 0.1f), "still looking up: latched");
            for (int i = 0; i < 100; i++) Assert.IsFalse(d.Update(35f, 0.1f), "30-45 degrees does not re-arm");
            Assert.IsTrue(d.Latched);
            Assert.IsFalse(d.Update(29f, 0.1f));
            Assert.IsFalse(d.Latched, "below 30: re-armed");
            for (int i = 0; i < 29; i++) Assert.IsFalse(d.Update(46f, 0.1f));
            Assert.IsTrue(d.Update(46f, 0.1f), "can fire a second time");
        }

        [Test]
        public void LookUpThresholdsAreConfigurable()
        {
            var d = new LookUpDetector { TriggerAngle = 30f, ResetAngle = 10f, HoldSeconds = 1f };
            Assert.IsFalse(d.Update(31f, 0.5f));
            Assert.IsTrue(d.Update(31f, 0.5f));
            var s = new NpcStatsSettings();
            Assert.AreEqual(45f, s.lookUpAngle);
            Assert.AreEqual(3f, s.lookUpHoldSeconds);
            Assert.AreEqual(30f, s.lookUpResetAngle);
        }

        [Test]
        public void PitchComesFromTheForwardVector()
        {
            Assert.AreEqual(0f, LookUpDetector.PitchOf(Vector3.forward), 1e-3);
            Assert.AreEqual(90f, LookUpDetector.PitchOf(Vector3.up), 1e-3);
            Assert.AreEqual(-90f, LookUpDetector.PitchOf(Vector3.down), 1e-3);
            Assert.AreEqual(45f, LookUpDetector.PitchOf(new Vector3(0, 1, 1)), 1e-3);
        }

        // ------------------------------------------------------------------ free mode

        [Test]
        public void FreeModeIsDayThreeOnwardOrAFreeSession()
        {
            var board = new Blackboard();
            Assert.IsFalse(StoryMode.Compute(false, board), "no day yet = day 1");
            board.Set("day", 2);
            Assert.IsFalse(StoryMode.Compute(false, board));
            board.Set("day", 3);
            Assert.IsTrue(StoryMode.Compute(false, board));
            board.Set("day", 1);
            Assert.IsTrue(StoryMode.Compute(true, board), "Farm Life / Sandbox");
        }

        [Test]
        public void FreeModeKeyIsReadOnlyAndNotSaved()
        {
            var board = new Blackboard();
            StoryMode.Mirror(board, false);
            Assert.IsFalse(board.GetBool(StoryMode.FreeKey));
            board.Set(StoryMode.FreeKey, true);
            Assert.IsFalse(board.GetBool(StoryMode.FreeKey), "scripts cannot write mode.free");
            Assert.IsFalse(SignalMemory.IsSaved(StoryMode.FreeKey));
            Assert.IsTrue(SignalMemory.IsKnownReadKey(StoryMode.FreeKey));
            StoryMode.Mirror(board, true);
            Assert.IsTrue(board.GetBool(StoryMode.FreeKey));
        }

        static StoryLibrary LoadShipped()
        {
            var lib = new StoryLibrary();
            lib.AddScript("day1.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/day1.story")));
            lib.AddScript("reactions.story", File.ReadAllText(Path.Combine(DataFolder, "Scripts/reactions.story")));
            lib.LoadLines(File.ReadAllText(Path.Combine(DataFolder, "lines.csv")), "lines.csv");
            return lib;
        }

        static Director NewDirector(FakeActor actor, Blackboard board, bool freeSession, int? day = null)
        {
            var lib = LoadShipped();
            lib.ApplyDefaults(board);
            if (day.HasValue) board.Set("day", day.Value);
            return new Director(lib, board, actor) { AutoRunStory = false, FreeSession = freeSession };
        }

        [Test]
        public void GoodMorningFollowsFreeModeNotTheDayNumber()
        {
            // Day 1 story session: the story greets the player itself.
            var board = new Blackboard();
            var d = NewDirector(new FakeActor(), board, false);
            d.PostSignal("player_awake");
            d.Tick();
            Assert.IsFalse(board.GetBool(StoryMode.FreeKey));
            Assert.IsFalse(d.Reaction.IsActive);

            // Farm Life / Sandbox: still "day 1", but free mode.
            board = new Blackboard();
            d = NewDirector(new FakeActor(), board, true);
            d.PostSignal("player_awake");
            d.Tick();
            Assert.IsTrue(board.GetBool(StoryMode.FreeKey));
            Assert.AreEqual("react_good_morning", d.Reaction.Task?.Id);

            // Story Day 2: no reaction; Day 3: yes.
            foreach (var (day, expected) in new[] { (2, false), (3, true) })
            {
                board = new Blackboard();
                d = NewDirector(new FakeActor(), board, false, day);
                d.PostSignal("player_awake");
                d.Tick();
                Assert.AreEqual(expected, d.Reaction.IsActive, "day " + day);
            }
        }

        [Test]
        public void GoodNightFollowsFreeMode()
        {
            var board = new Blackboard();
            var d = NewDirector(new FakeActor(), board, true);
            board.SetSystem("activity", StoryValue.From("sleep"));
            d.Tick();
            Assert.AreEqual("react_good_night", d.Reaction.Task?.Id, "Farm Life / Sandbox: day is 1 but she still says good night");

            board = new Blackboard();
            d = NewDirector(new FakeActor(), board, false, 2);
            board.SetSystem("activity", StoryValue.From("sleep"));
            d.Tick();
            Assert.IsFalse(d.Reaction.IsActive, "Day 2 says good night in its own beat");
        }

        // ------------------------------------------------------------------ shipped scripts

        [Test]
        public void ShippedScriptsUseWarpAndLookUp()
        {
            var lib = LoadShipped();
            var issues = StoryValidator.Validate(lib, new[]
            {
                "bedroom_door", "bed_side", "living_room", "fireplace", "farmhouse_door", "sheep_pen", "sheep_fence", "farm_junction", "farm_field", "stargaze_return",
                "kitchen_stove", "dining_table", "house_rear_right", "house_rear_left", "stargazing_kuri", "cemetery", "study_room",
                "task_board_kuri",   // R2-P1: D1-03 task list (goto ... optional)
            });
            var errors = issues.Where(i => i.IsError).Select(i => i.ToString()).ToList();
            Assert.IsEmpty(errors, string.Join("\n", errors));

            // Day 1 opening: warp to the door (unseen), then walk to the bed.
            var intro = lib.Find("intro_wake").Steps;
            int warp = intro.FindIndex(s => s is WarpStep);
            int toBed = intro.FindIndex(s => s is GotoStep g && g.PointId == "bed_side");
            Assert.GreaterOrEqual(warp, 0);
            Assert.Greater(toBed, warp);
            var opening = (WarpStep)intro[warp];
            Assert.AreEqual("bedroom_door", opening.PointId);
            Assert.IsTrue(opening.OnlyUnseen);
            Assert.IsFalse(intro.Any(s => s is GotoStep g && g.PointId == "bedroom_door"), "no longer walks to the door");

            // Stargazing: waits for the look-up signal, keeps the timeout nudge and the else fallback.
            var stars = lib.Find("d1_stars").Steps;
            var look = stars.OfType<WaitSignalStep>().Single(s => s.Pattern == LookUpSignal);
            Assert.Greater(look.Timeout, 0f);
            Assert.IsNotEmpty(look.ElseLine);
            int lookIndex = stars.IndexOf(look);
            Assert.IsFalse(stars[lookIndex - 1] is WaitStep || stars[lookIndex + 1] is WaitStep w && w.Seconds == 3f,
                "the old 'wait 3' placeholder is gone");

            // Morning after a death: she is warped to the bed during the black screen.
            var morning = lib.Find("react_good_morning");
            var death = morning.Steps.OfType<WarpStep>().Single();
            Assert.AreEqual("bed_side", death.PointId);
            Assert.IsTrue(death.FacePlayer);
            Assert.IsFalse(death.OnlyUnseen);

            string reactions = File.ReadAllText(Path.Combine(DataFolder, "Scripts/reactions.story"));
            foreach (var line in reactions.Split('\n').Where(l => l.TrimStart().StartsWith("task react_good_")))
                StringAssert.DoesNotContain("day >= 3", line);
        }
    }
}
