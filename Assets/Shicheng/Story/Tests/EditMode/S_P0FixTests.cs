using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// S-A..D (2026-11-25 P0 batch): sit / lie entry checks, the study door inner voice, the music priority / night rule / Day 1 Daoxiang
    /// hand-over, zone songs on any day, and the Day 3 routine (hand-started routine tasks, seek wait=).
    /// </summary>
    public class S_P0FixTests : StoryTestBase
    {
        // ------------------------------------------------------------------ A: seats

        [Test]
        public void SeatEntryNamesTheMissingBody()
        {
            Assert.IsNull(SeatChecks.EntryProblem(true, true, true, true, true, false));
            StringAssert.Contains("NpcActor", SeatChecks.EntryProblem(true, true, true, false, true, false), "the P0 regression: no body bound");
            StringAssert.Contains("controller", SeatChecks.EntryProblem(true, true, true, true, false, false), "an outfit swap that lost the controller");
            StringAssert.Contains("not placed", SeatChecks.EntryProblem(true, false, true, true, true, false));
            StringAssert.Contains("still running", SeatChecks.EntryProblem(true, true, true, true, true, true));
            StringAssert.Contains("NPCMotor", SeatChecks.EntryProblem(true, true, false, true, true, false));
        }

        // ------------------------------------------------------------------ B: study door

        [Test]
        public void EveryBlockAtTheSealedStudySpeaksWithACooldown()
        {
            Assert.AreEqual(StudyGate.ThoughtSealed, StudyGate.BlockedThought(false), "Day 1 / Day 2 daytime: the general line");
            Assert.AreEqual(StudyGate.ThoughtFireside, StudyGate.BlockedThought(true), "the fireside keeps its own words");

            Assert.IsTrue(StudyGate.IsBlockedPush(0.3f, 0.3f, 1.2f), "pressed against the box");
            Assert.IsTrue(StudyGate.IsBlockedPush(1.0f, 1.1f, 1.2f), "walking into it");
            Assert.IsFalse(StudyGate.IsBlockedPush(1.0f, 1.0f, 1.2f), "standing near the door is not a block");
            Assert.IsFalse(StudyGate.IsBlockedPush(2.0f, 2.5f, 1.2f), "too far");

            float next = 0f;
            int spoken = 0;
            for (float t = 0f; t < 20f; t += 0.5f)   // the player keeps pushing for 20 s
                if (StudyGate.ShouldThink(true, true, t, next)) { spoken++; next = t + StudyGate.ThoughtCooldown; }
            Assert.AreEqual(3, spoken, "t = 0, 8, 16: every block speaks, but at most once per cooldown");
            Assert.IsFalse(StudyGate.ShouldThink(false, true, 100f, 0f), "not sealed (Day 3+): no voice from the blocker");
        }

        [Test]
        public void StudyIsSealedOnDay1AndDay2UntilTheNightInvestigation()
        {
            Assert.IsTrue(StudyGate.IsSealed(1, false, false, false));
            Assert.IsTrue(StudyGate.IsSealed(2, false, false, false));
            Assert.IsFalse(StudyGate.IsSealed(2, true, false, false), "key picked in the night investigation");
            Assert.IsFalse(StudyGate.IsSealed(3, false, false, false), "Day 3: not this blocker (the door lock is Yunfan's KeyLock)");
        }

        // ------------------------------------------------------------------ B / C: zone songs

        [Test]
        public void ZoneEntryStartsItsSceneSongOnAnyDayAndAtNight()
        {
            foreach (string zone in new[] { "basement" })
                for (int day = 1; day <= 6; day++)
                    foreach (bool night in new[] { false, true })
                    {
                        Assert.IsTrue(ZoneBgm.TryFind("enter:" + zone, day, out var spec), $"{zone} day {day}");
                        Assert.AreEqual(MusicTier.Scene, MusicPriority.TierOf(spec.CueName), spec.CueName);
                        Assert.IsTrue(MusicPriority.Eligible(spec.CueName, night, false), $"{spec.CueName} day {day} night {night}");

                        // over a daytime cue and the night song: the zone song is the best one; leaving gives the music back
                        var arbiter = new MusicArbiter();
                        object farm = "farm_work", song = spec.CueName;
                        arbiter.Start(farm, MusicLayer.Daily, 10, false);
                        arbiter.Start(song, MusicLayer.Story, spec.Priority, false);
                        object best = arbiter.Best(c => MusicPriority.Eligible((string)c, night, false));
                        Assert.AreEqual(song, best);
                        arbiter.End(song);
                        best = arbiter.Best(c => MusicPriority.Eligible((string)c, night, false));
                        Assert.AreEqual(night ? null : farm, best, "after the zone: by priority (at night the daytime cue may not come back)");
                    }
        }

        [Test]
        public void StudySongIsDay2OnlyAndFromDay3TheGramophoneTakesOver()
        {
            for (int day = 1; day <= 6; day++)
            {
                bool found = ZoneBgm.TryFind("enter:study", day, out var spec);
                Assert.AreEqual(day == 2, found, "the study song (Sleep) starts on Day 2 only; day " + day);
                Assert.AreEqual(day == 2, ZoneBgm.DayAllows(ZoneBgm.StudyCue, day));
                Assert.IsTrue(ZoneBgm.DayAllows(ZoneBgm.BasementCue, day), "the basement plays on any day");
            }
            Assert.IsTrue(ZoneBgm.IsSuppressed(ZoneBgm.StudyCue, true), "if it ever starts, the gramophone still wins");
        }

        // ------------------------------------------------------------------ C: priority, night, crossfade

        [Test]
        public void DaytimeSongsAreNotEligibleAtNight()
        {
            Assert.AreEqual(MusicTier.Daytime, MusicPriority.TierOf("farm_work"));
            Assert.AreEqual(MusicTier.Daytime, MusicPriority.TierOf("sheep_care"));
            Assert.AreEqual(MusicTier.Scene, MusicPriority.TierOf("stargaze"));
            Assert.AreEqual(MusicTier.Scene, MusicPriority.TierOf("fireside"));
            Assert.AreEqual(MusicTier.Story, MusicPriority.TierOf("tea_danger"));

            Assert.IsFalse(MusicPriority.Eligible("farm_work", true, false), "Daoxiang at night");
            Assert.IsFalse(MusicPriority.Eligible("sheep_care", true, false), "Day 2 guardian song at night");
            Assert.IsTrue(MusicPriority.Eligible("farm_work", false, false));
            Assert.IsTrue(MusicPriority.Eligible("fireside", true, false), "scene songs play at night");
            Assert.IsTrue(MusicPriority.Eligible("chase", true, false));

            // a farm signal at night (watering at 22:00) must not bring Daoxiang back
            var arbiter = new MusicArbiter();
            arbiter.Start("farm_work", MusicLayer.Daily, 10, false);
            Assert.IsNull(arbiter.Best(c => MusicPriority.Eligible((string)c, true, false)), "the night song (daily music) plays");
        }

        [Test]
        public void Day1DaoxiangLastsUntilTheStargazingStarts()
        {
            var arbiter = new MusicArbiter();
            var sustain = new CueSustain();
            object farm = "farm_work", graves = "graves";
            bool Eligible(object c, bool night) => MusicPriority.Eligible((string)c, night, sustain.Holds(c));

            // 13:00 farm_work:start (day)
            sustain.Begin(farm);
            arbiter.Start(farm, MusicLayer.Daily, 10, false);
            Assert.AreEqual(farm, arbiter.Best(c => Eligible(c, false)));
            // 19:00 the night begins: the sustained Daoxiang is NOT cut
            Assert.AreEqual(farm, arbiter.Best(c => Eligible(c, true)), "sustained Daoxiang plays on into the night");
            Assert.IsFalse(sustain.MayEnd(farm, false), "task_done:d1_field / hold time cannot end it");
            // 19:30 the graves cue covers it, then gives it back
            arbiter.Start(graves, MusicLayer.Story, 10, false);
            Assert.AreEqual(graves, arbiter.Best(c => Eligible(c, true)));
            arbiter.End(graves);
            Assert.AreEqual(farm, arbiter.Best(c => Eligible(c, true)), "back to Daoxiang after the graves");
            // 21:00 stargaze:start: the hand-over (the stargazing song takes the lock; afterwards the night song)
            Assert.IsTrue(sustain.MayEnd(farm, true));
            sustain.Clear();
            Assert.IsFalse(Eligible(farm, true), "released: from now on a daytime song at night");
            Assert.IsTrue(arbiter.TryLock(Day1Music.StargazeLockId));
            arbiter.Unlock(Day1Music.StargazeLockId);   // the song ended by itself
            Assert.IsNull(arbiter.Best(c => Eligible(c, true)), "after the stargazing song: the night song");
        }

        [Test]
        public void SwitchesCrossfadeTwoToThreeSeconds()
        {
            Assert.AreEqual(2f, MusicPriority.Crossfade(1.5f), 1e-4f, "the scene's 1.5 s is lifted");
            Assert.AreEqual(2.5f, MusicPriority.Crossfade(2.5f), 1e-4f);
            Assert.AreEqual(3f, MusicPriority.Crossfade(8f), 1e-4f);
            string line = MusicPriority.SwitchLine("farm_work", null, "night began", "daily music", MusicLayer.Daily, -1, true, 2.5f);
            StringAssert.Contains("'farm_work' -> '-'", line);
            StringAssert.Contains("night began", line);
        }

        // ------------------------------------------------------------------ D: Day 3 routine

        const string RoutineScript =
            "task r priority=routine\n" +
            "  goto field_a\n" +
            "  act till 100\n" +
            "end\n" +
            "task x priority=routine\n" +
            "  wait 1\n" +
            "end\n" +
            "task g priority=reaction\n" +
            "  seek player wait=5\n" +
            "end\n" +
            "task forever priority=reaction\n" +
            "  seek player\n" +
            "end\n";

        static void TickAt(Director d, FakeActor a, double t)
        {
            a.Now = t;
            d.Tick();
        }

        [Test]
        public void AHandStartedRoutineTaskGivesTheDailyRoutineBack()
        {
            var actor = new FakeActor();
            var lib = Load(RoutineScript);
            var d = new Director(lib, new Blackboard(), actor) { AutoRunStory = false, AutoRunReactions = false };
            var r = lib.Find("r");
            d.RoutineProvider = () => r;
            TickAt(d, actor, 0);
            Assert.AreSame(r, d.Routine.Task);

            Assert.IsTrue(d.StartTaskById("x"), "debug / by-id start of a routine-priority task");
            Assert.IsNull(d.RoutineProvider);
            Assert.IsTrue(d.RoutineProviderParked);
            for (double t = 0.1; t < 3; t += 0.1) TickAt(d, actor, t);
            Assert.IsNotNull(d.RoutineProvider, "the provider is back after the hand-started task ended (it used to stay null for good)");
            Assert.IsFalse(d.RoutineProviderParked);
            TickAt(d, actor, 3.1);
            Assert.AreSame(r, d.Routine.Task, "her daily routine runs again");
        }

        [Test]
        public void SeekWaitGivesUpOnAnUnreachablePlayer()
        {
            var actor = new FakeActor { PlayerDistance = 20f, StatusAfterMoveCommand = MoveStatus.Unreachable };
            var d = new Director(Load(RoutineScript), new Blackboard(), actor) { AutoRunStory = false, AutoRunReactions = false };
            Assert.IsTrue(d.StartTaskById("g"));
            double t = 0;
            for (; t < 60 && d.Reaction.IsActive; t += 0.25) TickAt(d, actor, t);
            Assert.IsFalse(d.Reaction.IsActive, "seek ... wait=5 ends (unreachable 15 s + 5 s wait)");
            Assert.Less(t, 25.0);

            var actor2 = new FakeActor { PlayerDistance = 20f, StatusAfterMoveCommand = MoveStatus.Unreachable };
            var d2 = new Director(Load(RoutineScript), new Blackboard(), actor2) { AutoRunStory = false, AutoRunReactions = false };
            Assert.IsTrue(d2.StartTaskById("forever"));
            for (double u = 0; u < 120; u += 0.5) TickAt(d2, actor2, u);
            Assert.IsTrue(d2.Reaction.IsActive, "without wait= the old behaviour: she waits until the player comes");
        }

        [Test]
        public void GoodMorningAndGoodNightCapTheirWait()
        {
            string text = File.ReadAllText("Assets/Shicheng/Story/Data/Scripts/reactions.story");
            var lib = Load(text, "reactions.story");
            foreach (string id in new[] { "react_good_morning", "react_good_night" })
            {
                var task = lib.Find(id);
                Assert.IsNotNull(task, id);
                bool capped = false;
                foreach (var s in task.Steps)   // if / else are flat (index jumps), so every seek is in this list
                    if (s is Steps.SeekStep seek) { Assert.GreaterOrEqual(seek.WaitLimit, 0f, id + ": seek needs wait="); capped = true; }
                Assert.IsTrue(capped, id + " has a seek");
            }
        }

        [Test]
        public void Day3IsFreeModeAndThePlannerPicksAnActivity()
        {
            var board = new Blackboard();
            board.Set(SleepRules.DayKey, 3);
            Assert.IsTrue(StoryMode.Compute(false, board), "mode.free from Day 3");
            board.Set(SleepRules.DayKey, 2);
            Assert.IsFalse(StoryMode.Compute(false, board));

            var errors = new List<StoryError>();
            var data = new RoutineData { Activities = ActivityTable.Parse(File.ReadAllText("Assets/Shicheng/Story/Data/activities.csv"), "activities.csv", errors) };
            Assert.IsEmpty(errors);
            var planner = new DailyPlanner(data, new NpcStatsSettings(), id => true, 7);
            foreach (float hour in new[] { 8.5f, 10f, 15f, 19f })
            {
                planner.Reset();
                var task = planner.Choose(hour, false, 10f, 50f);
                Assert.IsNotNull(task, $"something to do at {hour}");
                StringAssert.StartsWith(DailyPlanner.TaskPrefix, task.Id);
            }
        }

        [Test]
        public void RoutineGateSaysWhoHoldsHer()
        {
            StringAssert.Contains("not free mode", RoutineGate.Why(false, true, true, false, 0, null, null, null, null, false, null, null));
            StringAssert.Contains("switched off", RoutineGate.Why(true, false, true, false, 0, null, null, null, null, false, null, null));
            StringAssert.Contains("parked", RoutineGate.Why(true, true, false, true, 0, null, null, null, null, false, null, null));
            StringAssert.Contains("held", RoutineGate.Why(true, true, true, false, 30, null, null, null, null, false, null, null));
            string seek = RoutineGate.Why(true, true, true, false, 0, null, null, "react_good_morning", "seek: waiting where she is for the player to come (12.0 m)", false, null, null);
            StringAssert.Contains("react_good_morning", seek);
            Assert.IsFalse(seek.Contains("12.0"), "no distance in the line (no log spam)");
            Assert.AreEqual("routine: 'daily:read'", RoutineGate.Why(true, true, true, false, 0, null, null, null, null, false, "picked", "daily:read#12"));
        }
    }
}
