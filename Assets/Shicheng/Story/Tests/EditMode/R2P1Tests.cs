using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>R2-P1 shared helpers: the shipped scripts and a director with a fake GameClock.</summary>
    public abstract class R2P1TestBase : StoryTestBase
    {
        protected const string DataFolder = "Assets/Shicheng/Story/Data";

        protected static string Read(string relative) => File.ReadAllText(Path.Combine(DataFolder, relative));

        protected static StoryLibrary LoadShipped()
        {
            var lib = new StoryLibrary();
            lib.AddScript("reactions.story", Read("Scripts/reactions.story"));
            lib.AddScript("day1.story", Read("Scripts/day1.story"));
            lib.AddScript("day2.story", Read("Scripts/day2.story"));
            lib.LoadLines(Read("lines.csv"), "lines.csv");
            return lib;
        }

        protected sealed class Sim
        {
            public FakeActor A;
            public Blackboard B;
            public Director D;
            public FakeClock C;
            public readonly List<string> Emitted = new List<string>();

            public void Run(double seconds, double dt = 0.25)
            {
                double end = A.Now + seconds;
                while (A.Now < end - 1e-9)
                {
                    A.Now += dt;
                    if (C != null && C.Flowing) C.Hour = (C.Hour + C.MinutesPerSecond / 60f * (float)dt) % 24f;
                    D.Tick();
                }
            }

            public int Count(string signal) => Emitted.Count(s => s == signal);
        }

        protected static Sim MakeSim(StoryLibrary lib, float hour = 22f, bool autoStory = false, bool autoReactions = false)
        {
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { LineDuration = 1, ThinkDuration = 1 };
            var clock = new FakeClock { Hour = hour };
            var d = new Director(lib, board, actor) { Clock = new StoryClock(clock), AutoRunStory = autoStory, AutoRunReactions = autoReactions };
            var sim = new Sim { A = actor, B = board, D = d, C = clock };
            d.Emitted += sim.Emitted.Add;
            return sim;
        }
    }

    /// <summary>R2-P1 #1: the wrist band (watch merged into the Finale WristTag) — pure rules.</summary>
    public class R2WristBandTests : R2P1TestBase
    {
        [Test]
        public void NameResolutionOrderIsProviderThenCopyRegistryThenBoardThenDefault()
        {
            var calls = new List<string>();
            Func<string> Src(string tag, string value) => () => { calls.Add(tag); return value; };

            Assert.AreEqual("Ann", PlayerNameChain.Resolve(Src("p", "Ann"), Src("c", "Bob"), Src("b", "Cid")));
            CollectionAssert.AreEqual(new[] { "p" }, calls, "later sources are not evaluated");
            calls.Clear();
            Assert.AreEqual("Bob", PlayerNameChain.Resolve(Src("p", null), Src("c", "Bob"), Src("b", "Cid")));
            Assert.AreEqual("Cid", PlayerNameChain.Resolve(Src("p", "  "), Src("c", ""), Src("b", "Cid")));
            Assert.AreEqual("Sunshine", PlayerNameChain.Resolve(Src("p", null), null, Src("b", " ")));
            Assert.AreEqual("Sunshine", PlayerNameChain.Resolve(null, null, null));
            Assert.AreEqual("Dee", PlayerNameChain.Resolve(Src("p", "  Dee "), null, null), "trimmed");
        }

        [TestCase(0f, 0f)]
        [TestCase(12f, 0f)]
        [TestCase(24f, 0f)]
        [TestCase(3f, 90f)]
        [TestCase(15f, 90f)]          // 12-hour dial: 15:00 looks like 03:00 (no AM / PM)
        [TestCase(21.5f, 285f)]
        [TestCase(23.5f, 345f)]
        [TestCase(0.5f, 15f)]         // just past midnight (the stargazing flows past 24:00)
        [TestCase(-0.5f, 345f)]
        [TestCase(25f, 30f)]
        public void HourHandAngleIsTwelveHourAndWrapsAcrossMidnight(float hour, float degrees)
        {
            Assert.AreEqual(degrees, WristBandRules.HourAngle(hour), 1e-3f);
        }

        [Test]
        public void HourHandMovesForwardContinuouslyThroughMidnight()
        {
            // 23:00 -> 01:00 at 2 game minutes per second: the hand never jumps back by more than float noise.
            float last = WristBandRules.HourAngle(23f);
            for (float h = 23f; h < 25f; h += 1f / 30f)
            {
                float a = WristBandRules.HourAngle(h % 24f);
                float step = Mathf.Repeat(a - last, 360f);
                Assert.Less(step, 1.1f, $"at {h % 24f:0.00}");
                last = a;
            }
        }

        [Test]
        public void OnlyOneWristUiAtATime()
        {
            // The ambient band (NpcDirector) shows only without a Finale band, not while the Finale scene loads, and never
            // again after the story untied the ribbon.
            Assert.IsTrue(WristBandRules.ShowAmbient(sceneBandSeen: false, finaleLoading: false, removedByStory: false), "Sandbox / test scenes");
            Assert.IsFalse(WristBandRules.ShowAmbient(true, false, false), "the Finale's band is the wrist UI");
            Assert.IsFalse(WristBandRules.ShowAmbient(false, true, false), "wait while the Finale scene loads (no flash of a second band)");
            Assert.IsFalse(WristBandRules.ShowAmbient(false, false, true), "untied by the story: nothing comes back");
            Assert.IsFalse(WristBandRules.ShowAmbient(true, true, true));
        }

        [Test]
        public void ScaleCompensationCancelsTheRigScale()
        {
            Assert.AreEqual(Vector3.one, WristBandRules.ScaleCompensation(Vector3.one));
            Assert.IsTrue(WristBandRules.IsUnitScale(Vector3.one));
            var k = WristBandRules.ScaleCompensation(new Vector3(2f, 2f, 2f));
            Assert.AreEqual(0.5f, k.x, 1e-6f);
            Assert.AreEqual(0.5f, k.z, 1e-6f);
            k = WristBandRules.ScaleCompensation(new Vector3(0.5f, 1f, 4f));
            Assert.AreEqual(new Vector3(2f, 1f, 0.25f), k);
            k = WristBandRules.ScaleCompensation(new Vector3(0f, 1e-5f, 2f));
            Assert.AreEqual(1f, k.x, "degenerate axes stay 1");
            Assert.AreEqual(1f, k.y);
            Assert.IsFalse(WristBandRules.IsUnitScale(new Vector3(1.2f, 1.2f, 1.2f)));
            // The world size is preserved: lossy * compensation = 1.
            var lossy = new Vector3(1.3f, 1.3f, 1.3f);
            Assert.AreEqual(1f, Vector3.Scale(lossy, WristBandRules.ScaleCompensation(lossy)).x, 1e-5f);
        }

        [Test]
        public void NameSizeIsCappedInMetresAndShrinksForLongNames()
        {
            // The old tag used font size 0.16 (about 1.6 cm tall): now capped at the max height (5 mm -> 0.05).
            Assert.AreEqual(0.05f, WristBandRules.NameFontSize(0.005f, 0.16f), 1e-6f);
            Assert.AreEqual(0.04f, WristBandRules.NameFontSize(0.02f, 0.04f), 1e-6f, "a smaller configured size wins");
            Assert.AreEqual(0.05f, WristBandRules.NameFontSize(0.005f, 0f), 1e-6f, "no configured size: the cap");
            Assert.Greater(WristBandRules.NameFontSize(0f, 0.16f), 0f, "never zero");
            Assert.Less(WristBandRules.NameMinFontSize(0.05f), 0.05f, "auto-size may shrink long names");
            var plate = WristBandRules.PlateSize(0.011f, 0.005f, 0.042f, 0.002f);
            Assert.AreEqual(0.033f, plate.x, 1e-5f, "across: dial over the name");
            Assert.AreEqual(0.046f, plate.y, 1e-5f, "along: the name width decides");
        }

        [Test]
        public void DialFadesOutAndBackInDuringTheNameScramble()
        {
            Assert.AreEqual(1f, WristBandRules.GlitchDialAlpha(0f), 1e-5f);
            Assert.AreEqual(0f, WristBandRules.GlitchDialAlpha(0.5f), 1e-5f);
            Assert.AreEqual(1f, WristBandRules.GlitchDialAlpha(1f), 1e-5f);
            Assert.AreEqual(1f, WristBandRules.GlitchDialAlpha(2f), 1e-5f, "clamped");
        }
    }

    /// <summary>R2-P1 #2: the Day 1-2 bedtime constraint (BedtimeCurfew + reactions.story bedtime_drowsy).</summary>
    public class R2BedtimeTests : R2P1TestBase
    {
        [Test]
        public void Day1NotInBedFallsAsleepWithinTwoMinutesVignetteFirst()
        {
            var s = MakeSim(LoadShipped(), 0.1f);
            s.B.Set("d1.goodnight", true);
            s.D.StartTaskById("d1_bedtime");
            s.Run(59);
            Assert.AreEqual(0, s.Count("vision:drowsy"));
            Assert.AreEqual(0, s.Count("sleep:request"));
            s.Run(2.5);   // the thought (1 s in the fake) comes first, then vision:drowsy
            Assert.AreEqual(1, s.A.Count("think L_r_think_tired"), "tired thought at about 60 s");
            Assert.AreEqual(1, s.Count("vision:drowsy"), "the view edges darken first (no sudden black)");
            Assert.AreEqual(0, s.Count("sleep:request"));
            s.Run(59);
            Assert.AreEqual(1, s.Count("sleep:request"), "eyes close within 120 s");
            Assert.AreEqual(1, s.Count("vision:drowsy"), "never twice");
            Assert.AreEqual(1, s.D.Bedtime.Current == BedtimeCurfew.Phase.Sleep ? 1 : 0);

            // The sleep transition (runtime) starts: the curfew switches off and nothing repeats.
            s.D.PostSignal("sleep:start");
            s.Run(5);
            Assert.AreEqual(BedtimeCurfew.Phase.Off, s.D.Bedtime.Current);
            Assert.AreEqual(1, s.Count("sleep:request"));
        }

        [Test]
        public void GettingIntoBedSleepsAtOnceAndAsleepPlayersAreLeftAlone()
        {
            var s = MakeSim(LoadShipped());
            s.D.StartTaskById("bedtime_drowsy");
            s.Run(10);
            s.D.PostSignal("player_in_bed");
            s.Run(0.5);
            Assert.AreEqual(1, s.Count("sleep:request"));
            Assert.AreEqual(0, s.Count("vision:drowsy"));

            var asleep = MakeSim(LoadShipped());
            asleep.D.PostSignal("sleep:start");
            asleep.D.StartTaskById("bedtime_drowsy");
            asleep.Run(200);
            Assert.AreEqual(0, asleep.Count("sleep:request"), "already asleep: nothing to do");
            Assert.AreEqual(0, asleep.Count("bedtime:start"));
        }

        [Test]
        public void Day2InvestigationIsExemptAndTheCountStartsAfterTheNote()
        {
            var s = MakeSim(LoadShipped(), 23f);
            s.B.Set("bed_locked", true);                 // D2-06 .. the safe note
            s.D.StartTaskById("bedtime_drowsy");        // even if it were armed now
            s.Run(300);
            Assert.AreEqual(0, s.Count("vision:drowsy"), "no drowsiness during the investigation");
            Assert.AreEqual(0, s.Count("sleep:request"));
            StringAssert.Contains("exempt", s.D.Bedtime.Describe());

            // In bed while locked: no forced sleep (the bed refuses as before).
            s.D.PostSignal("player_in_bed");
            s.Run(5);
            Assert.AreEqual(0, s.Count("sleep:request"));
            s.D.PostSignal("player_out_of_bed");

            s.B.Set("bed_locked", false);                // the note is read
            s.Run(59);
            Assert.AreEqual(0, s.Count("vision:drowsy"), "counting from the unlock, not from the arm");
            s.Run(2.5);
            Assert.AreEqual(1, s.Count("vision:drowsy"));
            s.Run(60);
            Assert.AreEqual(1, s.Count("sleep:request"));
        }

        [Test]
        public void HerReturnCheckHoldsTheCountUntilSheHasLooked()
        {
            var s = MakeSim(LoadShipped(), 0.2f);
            s.B.Set("sleep.hold", true);
            s.D.Bedtime.OnSignal(BedtimeCurfew.SignalStart, s.A.Now, s.B);
            s.Run(200);
            Assert.AreEqual(BedtimeCurfew.Phase.Counting, s.D.Bedtime.Current);
            Assert.AreEqual(0, s.D.Bedtime.Elapsed, 1e-6);
            s.B.Set("sleep.hold", false);
            s.Run(61);
            Assert.AreEqual(BedtimeCurfew.Phase.Drowsy, s.D.Bedtime.Current);
        }

        [Test]
        public void ShippedDay2CallsTheSameBedtimeAfterUnlockingTheBed()
        {
            var lib = LoadShipped();
            var ret = lib.Find("d2_return").Steps;
            int unlock = ret.FindIndex(st => st is SetStep set && set.Key == "bed_locked");
            int call = ret.FindIndex(st => st is CallStep c && c.TaskId == "bedtime_drowsy");
            Assert.Greater(unlock, -1);
            Assert.Greater(call, unlock, "the bedtime count starts only after bed_locked is false");
            Assert.IsTrue(lib.Find("d1_bedtime").Steps.OfType<CallStep>().Any(c => c.TaskId == "bedtime_drowsy"), "same mechanism on both days");
            Assert.IsFalse(lib.Find("d2_investigate").Steps.OfType<CallStep>().Any(c => c.TaskId == "bedtime_drowsy"));
            Assert.IsFalse(lib.Find("react_good_night").Steps.OfType<CallStep>().Any(), "the daily good night is not affected");
            Assert.IsFalse(lib.Find("bedtime_drowsy").Steps.OfType<WaitUntilStep>().Any(w => w.Timeout > 0), "no literal 60 s left in the script");
        }

        [Test]
        public void AReactionPausingTheStoryDoesNotRestartTheCount()
        {
            var lib = LoadShipped();
            var s = MakeSim(lib, 0.1f, autoReactions: true);
            s.B.Set("d1.goodnight", true);
            s.D.StartTaskById("d1_bedtime");
            s.Run(30);
            // Day 1 night: walking into her study pauses the story for the thought (react_study_private).
            s.B.SetSystem(StoryZoneCatalog.PlayerInKey("study"), StoryValue.From(true));
            s.D.PostSignal("enter:study");
            s.Run(5);
            Assert.AreEqual(1, s.A.Count("think L_r_think_study_private"));
            s.Run(26.5);
            Assert.AreEqual(1, s.Count("vision:drowsy"), "still about 60 s after the arm");
            s.Run(60);
            Assert.AreEqual(1, s.Count("sleep:request"));
        }

        [Test]
        public void TimesComeFromSettingsAndTheVignetteIsClamped()
        {
            var settings = new NpcStatsSettings();
            Assert.AreEqual(60f, settings.bedtimeDrowsySeconds);
            Assert.AreEqual(60f, settings.bedtimeSleepSeconds);
            Assert.AreEqual(BedtimeLimits.DefaultVignetteStrength, settings.drowsyVignetteStrength);

            Assert.AreEqual(BedtimeLimits.MinSeconds, BedtimeLimits.ClampSeconds(0f));
            Assert.AreEqual(BedtimeLimits.MaxSeconds, BedtimeLimits.ClampSeconds(1e6f));
            Assert.AreEqual(0.95f, BedtimeLimits.ClampStrength(1f), 1e-6f, "never fully black");
            Assert.AreEqual(0.1f, BedtimeLimits.ClampStrength(-1f), 1e-6f);
            Assert.AreEqual(0.5f, BedtimeLimits.ClampStrength(0.5f), 1e-6f);
            Assert.AreEqual(1f, BedtimeLimits.ClampVignetteSeconds(0f), 1e-6f);
            Assert.AreEqual(120f, BedtimeLimits.ClampVignetteSeconds(999f), 1e-6f);

            // Shorter times from the config apply.
            var s = MakeSim(LoadShipped());
            s.D.Bedtime.DrowsySeconds = 20f;
            s.D.Bedtime.SleepSeconds = 15f;
            s.D.StartTaskById("bedtime_drowsy");
            s.Run(21.5);
            Assert.AreEqual(1, s.Count("vision:drowsy"));
            s.Run(14);
            Assert.AreEqual(1, s.Count("sleep:request"));
        }

        [Test]
        public void BedtimeKeysAreReadOnlyAndNotSaved()
        {
            foreach (var key in new[] { BedtimeCurfew.DrowsyKey, BedtimeCurfew.SleepKey, LeadStep.GaveUpKey })
            {
                Assert.IsTrue(SignalMemory.IsSystemKey(key), key);
                Assert.IsFalse(SignalMemory.IsSaved(key), key);
            }
        }
    }

    /// <summary>R2-P1 #3: stargazing at 2 game minutes per second, the midnight edge, the walk home.</summary>
    public class R2StargazeTests : R2P1TestBase
    {
        [Test]
        public void StargazingFlowsTwoMinutesPerSecondUntilSheHasFinished()
        {
            // D3-A: the stargazing reads the one flow speed (no own speed); cap 03:00 (may pass midnight).
            var lib = LoadShipped();
            var stars = lib.Find("d1_stars").Steps;
            var flow = stars.OfType<ClockStep>().Single(c => c.Mode == ClockStep.Kind.Flow);
            Assert.LessOrEqual(flow.MinutesPerSecond, 0f, "no own speed: StoryClock.FlowMinutesPerSecond");
            Assert.AreEqual(3f, flow.Until.Value, 1e-4f, "cap 03:00");
            int flowAt = stars.IndexOf(flow);
            int lookUp = stars.FindIndex(st => st is WaitSignalStep w && w.Pattern == "player:look_up");
            Assert.Greater(flowAt, lookUp, "after the player looks up (S1 position)");
            int fixedAt = stars.FindIndex(st => st is ClockStep c && c.Mode == ClockStep.Kind.Fixed);
            int sleepy = stars.FindIndex(st => st is ThinkStep t && t.LineId == "L_d1_think_sleepy");
            Assert.Greater(fixedAt, sleepy, "fixed only after her last line (the player's sleepy thought)");
            Assert.IsFalse(stars.OfType<ClockStep>().Any(c => c.Mode == ClockStep.Kind.Jump && c.Hour > 21f), "no jump to 23:00");
            // D3-A: the good night jumps to 23:30 only when it is still earlier (inside an if), never back to 22:00.
            var good = lib.Find("d1_goodnight").Steps;
            var jumps = good.OfType<ClockStep>().Where(c => c.Mode == ClockStep.Kind.Jump).ToList();
            Assert.AreEqual(1, jumps.Count, "only the guarded jump to 23:30");
            Assert.AreEqual(23.5f, jumps[0].Hour, 1e-4f);
            int at = good.IndexOf(jumps[0]);
            Assert.IsInstanceOf<IfStep>(good[at - 1], "inside 'if hour < 23.5'");
            var guard = (IfStep)good[at - 1];
            StringAssert.Contains("hour", guard.Condition.ToString());
            StringAssert.Contains("23.5", guard.Condition.ToString());
        }

        [Test]
        public void TalkEstimateEndsAroundMidnightBeforeTheCap()
        {
            // D3-A: estimated at the one flow speed (3 game min/s): 21:00 -> 03:00 is about 120 real seconds.
            var est = TalkEstimate.Find(LoadShipped(), "d1_stars");
            Assert.IsNotNull(est);
            Console.WriteLine("D1-08 estimate: " + est);
            Assert.AreEqual(21f, est.StartHour);
            Assert.AreEqual(StoryClock.FlowMinutesPerSecond, est.MinutesPerSecond, 1e-4f);
            Assert.AreEqual(3f, est.UntilHour, 1e-4f);
            // S5: cut to First Step (107.77 s): the talk ends with the song, at about 02:24, before the 03:00 cap.
            Assert.AreEqual(107.0, est.Seconds, 2.0);
            Assert.IsFalse(est.PastUntil, "never past 03:00");
            Assert.AreEqual(est.Seconds > TalkEstimate.WarnSeconds, est.TooLong);
            // Content warning, not a failure: the lines / pauses are the author's to shorten.
            if (est.TooLong)
                Console.WriteLine($"WARNING [D3-A] D1-08 stargazing talk ~{est.Seconds:0} s > {TalkEstimate.WarnSeconds:0} s: " +
                                  "the clock stops at 03:00 before she finishes. Shorten the lines / pauses.");
            var issues = StoryValidator.Validate(LoadShipped());
            Assert.AreEqual(est.TooLong, issues.Any(i => i.Message.Contains("shorten the lines")), "the validator warns about the length");
        }

        [Test]
        public void ATalkTooLongForTheWindowIsAWarningNotAnError()
        {
            var lib = Load("task t once\n  clock jump 23\n  clock flow 2 until=0.5\n  say L_a \"one two three\" tone=\"x\"\n  wait 60\n  clock fixed\nend\n");
            var issues = StoryValidator.Validate(lib);
            Assert.IsFalse(issues.Any(i => i.IsError));
            Assert.IsTrue(issues.Any(i => !i.IsError && i.Message.Contains("until=00:30")), string.Join("\n", issues));
            var est = TalkEstimate.Find(lib, "t");
            Assert.AreEqual(3, est.Words);
            Assert.AreEqual(61.2, est.Seconds, 1e-6);
            Assert.IsTrue(est.PastUntil);
            // Shipped scripts: D3-A: only the Day 1 stargazing (cap 03:00) may carry this content warning (shorten the talk).
            Assert.IsTrue(StoryValidator.Validate(LoadShipped()).Where(i => i.Message.Contains("estimated"))
                .All(i => i.Message.StartsWith("clock flow until=03:00", StringComparison.Ordinal)));
        }

        [TestCase(0.5f, 23f, true)]      // 1.5 h behind across midnight: skipped (no wrap)
        [TestCase(0.5f, 22.5f, true)]    // exactly 2 h behind: skipped
        [TestCase(0.5f, 22f, false)]     // 2.5 h behind: a forward jump through the day (the old D1-09 bug)
        [TestCase(23.5f, 0.5f, false)]   // 1 h ahead across midnight: jumps
        [TestCase(1f, 0.83f, true)]      // 10 min behind
        public void JumpSkipsHoursAtMostTwoBehindAlsoAcrossMidnight(float now, float target, bool skipped)
        {
            var clock = new FakeClock { Hour = now };
            var story = new StoryClock(clock);
            story.Jump(target, 3f);
            Assert.AreEqual(skipped, clock.Log.All(e => !e.StartsWith("jump")), string.Join(", ", clock.Log));
            if (skipped) Assert.AreEqual(now, clock.Hour, 1e-6f);
        }

        [Test]
        public void FlowPastMidnightKeepsDayOneAndStopsAtTheCap()
        {
            var lib = Load(
                "var day 1\n" +
                "var done false\n" +
                "task t once\n" +
                "  clock jump 23 0\n" +
                "  clock flow 2 until=1\n" +
                "  wait 100\n" +
                "  clock fixed\n" +
                "  set done true\n" +
                "end\n");
            var s = MakeSim(lib, 20f);
            s.D.StartTaskById("t");
            s.Run(45);
            Assert.AreEqual(0.5f, s.C.Hour, 0.05f, "23:00 + 90 game min = 00:30");
            Assert.AreEqual(1, s.B.GetInt("day"), "midnight does not change the story day");
            s.Run(30);
            Assert.AreEqual(1f, s.C.Hour, 0.02f, "stopped at the cap 01:00");
            Assert.IsFalse(s.C.Flowing);
            Assert.IsFalse(s.B.GetBool("done"), "the talk goes on after the cap");
            s.Run(30);
            Assert.IsTrue(s.B.GetBool("done"));
            Assert.AreEqual(1f, s.C.Hour, 0.02f, "fixed where it is (no jump)");
            Assert.AreEqual(1, s.B.GetInt("day"));
        }

        [Test]
        public void WalkHomePassesStargazeReturnAndTheDoorThenTheBed()
        {
            var lib = LoadShipped();
            var leads = lib.Find("d1_goodnight").Steps.OfType<LeadStep>().ToList();
            CollectionAssert.AreEqual(new[] { "stargaze_return", "farmhouse_door", "bed_side" }, leads.Select(l => l.PointId).ToArray());
            CollectionAssert.AreEqual(new[] { true, true, false }, leads.Select(l => l.Via).ToArray());

            var a = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving, PlayerDistance = 2f, PathDistance = 2f };
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            board.Set("d1.stars_done", true);
            var r = StartTask(lib, "d1_goodnight", a, board);
            TickAt(r, a, 0);
            Assert.AreEqual("goto stargaze_return", a.Log.Last(e => e.StartsWith("goto")));
            a.PointDistance["stargaze_return"] = 1f;
            TickAt(r, a, 1);
            Assert.AreEqual("goto farmhouse_door", a.Log.Last(e => e.StartsWith("goto")), "passed without stopping");
            a.PointDistance["farmhouse_door"] = 1f;
            TickAt(r, a, 2);
            Assert.AreEqual("goto bed_side", a.Log.Last(e => e.StartsWith("goto")));
        }

        [Test]
        public void JumpToTaskReachesTheStargazingAndTheGoodNight()
        {
            var lib = LoadShipped();
            var s = MakeSim(lib, 9f, autoStory: true);
            Assert.IsNotNull(s.D.JumpToTask("d1_stars"));
            Assert.AreEqual("d1_stars", s.D.Story.Task.Id);
            Assert.IsTrue(s.B.GetBool("d1.graves_done"));
            Assert.IsNotNull(s.D.JumpToTask("d1_goodnight"));
            Assert.AreEqual("d1_goodnight", s.D.Story.Task.Id);
            Assert.IsTrue(s.B.GetBool("d1.stars_done"));
            CollectionAssert.Contains(s.D.Completed, "d1_stars");
        }
    }

    /// <summary>R2-P1 #4: the Day 1 task list (story only; the board prefab comes with Day 3).</summary>
    public class R2TaskListTests : R2P1TestBase
    {
        [Test]
        public void ChoresEndWithTheTaskListBeforeTheWalk()
        {
            var lib = LoadShipped();
            var chores = lib.Find("d1_chores").Steps;
            int done = chores.FindIndex(st => st is SayStep s && s.LineId == "L_d1_chores_done");
            var board = chores.OfType<GotoStep>().Single(g => g.PointId == "task_board_kuri");
            Assert.IsTrue(board.Optional, "unplaced board: she says it where she is");
            int go = chores.IndexOf(board);
            int list = chores.FindIndex(st => st is SayStep s && s.LineId == "L_d1_list_board");
            int help = chores.FindIndex(st => st is SayStep s && s.LineId == "L_d1_list_help");
            Assert.That(new[] { done, go, list, help }, Is.Ordered);
            Assert.IsTrue(chores.Skip(help).OfType<SetStep>().Any(st => st.Key == "d1.tasklist_mentioned"));
            Assert.IsTrue(chores.Skip(help).OfType<SetStep>().Any(st => st.Key == "d1.chores_done"), "then D1-04 leads on");

            Assert.IsTrue(lib.Find("d1_afternoon").Steps.OfType<SayStep>().Any(st => st.LineId == "L_d1_free_list"));
            Assert.IsTrue(lib.Find("d2_wake").Steps.OfType<SayStep>().Any(st => st.LineId == "L_d2_free_list"));
            StringAssert.Contains("really appreciate it", lib.InlineLines.Single(l => l.Id == "L_d1_list_help").Text);   // S5 (B05)
            Assert.AreEqual("[fun]The list on the board has a few small things, if you get bored.", lib.InlineLines.Single(l => l.Id == "L_d1_free_list").Text);
            Assert.AreEqual("[shy]There are a few new things on the list today, if you feel like it.", lib.InlineLines.Single(l => l.Id == "L_d2_free_list").Text);
            foreach (var id in new[] { "L_d1_list_board", "L_d1_list_help", "L_d1_free_list", "L_d2_free_list", "L_seek_call", "L_r_study_back" })
                Assert.IsNotEmpty(lib.InlineLines.Single(l => l.Id == id).Tone, id + " has a tone");
        }

        [Test]
        public void OptionalGotoSkipsAnUnplacedPoint()
        {
            var lib = Load("task t once\n  goto task_board_kuri optional\n  set done true\nend\n");
            var a = new FakeActor();
            a.Unplaced.Add("task_board_kuri");
            var b = new Blackboard();
            var r = StartTask(lib, "t", a, b);
            TickAt(r, a, 0);
            Assert.IsTrue(b.GetBool("done"));
            CollectionAssert.DoesNotContain(a.Log, "goto task_board_kuri");

            var placed = new FakeActor();
            var b2 = new Blackboard();
            var r2 = StartTask(lib, "t", placed, b2);
            TickAt(r2, placed, 0);
            CollectionAssert.Contains(placed.Log, "goto task_board_kuri");
            Assert.IsTrue(b2.GetBool("done"));
        }
    }

    /// <summary>R2-P1 #5: seek player — talk distance, re-aiming, call-out and wait, and its three uses.</summary>
    public class R2SeekTests : R2P1TestBase
    {
        [Test]
        public void TalkDistanceFollowsAffectionAndControl()
        {
            var settings = new NpcStatsSettings();
            Assert.AreEqual(2.0f, settings.TalkDistanceFor(0f, 0f), 1e-4f);
            Assert.AreEqual(1.4f, settings.TalkDistanceFor(100f, 0f), 1e-4f);
            Assert.AreEqual(1.7f, settings.TalkDistanceFor(50f, 40f), 1e-4f, "control up to 40 does not shrink it");
            Assert.AreEqual(1.0f, settings.TalkDistanceFor(100f, 100f), 1e-4f, "clamped at 1.0");

            foreach (var (aff, ctrl) in new[] { (0f, 0f), (100f, 0f), (30f, 70f) })
            {
                float talk = settings.TalkDistanceFor(aff, ctrl);
                var lib = Load("task t once\n  seek player\nend\n");
                var a = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving, PlayerDistance = 10f, Talk = talk };
                var r = StartTask(lib, "t", a, new Blackboard());
                TickAt(r, a, 0);
                CollectionAssert.Contains(a.Log, "approach player " + talk, $"affection {aff} control {ctrl}");
                a.PlayerDistance = talk + 0.5f;
                TickAt(r, a, 1);
                Assert.AreEqual(RunnerState.Running, r.State);
                a.PlayerDistance = talk + 0.2f;
                TickAt(r, a, 2);
                Assert.AreEqual(RunnerState.Finished, r.State, "stops at the talk distance");
                Assert.AreEqual("face player", a.Log.Last(e => e.StartsWith("face")));
            }
        }

        [Test]
        public void SheKeepsTrackingAMovingPlayerAndReAimsWhenTheTalkDistanceChanges()
        {
            var lib = Load("task t once\n  seek player\n  set done true\nend\n");
            var a = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving, PlayerDistance = 8f, Talk = 2f };
            var b = new Blackboard();
            var r = StartTask(lib, "t", a, b);
            TickAt(r, a, 0);
            a.PlayerDistance = 3f;     // closing in
            TickAt(r, a, 1);
            a.PlayerDistance = 9f;     // the player walked away: she goes on (the body re-paths to the player)
            TickAt(r, a, 2);
            Assert.IsFalse(b.GetBool("done"));
            a.Talk = 1.4f;             // affection grew: closer
            TickAt(r, a, 3);
            CollectionAssert.Contains(a.Log, "approach player 1.4");
            a.PlayerDistance = 1.9f;   // inside the old 2.0 but outside 1.4 + 0.3
            TickAt(r, a, 4);
            Assert.IsFalse(b.GetBool("done"));
            a.PlayerDistance = 1.6f;
            TickAt(r, a, 5);
            Assert.IsTrue(b.GetBool("done"));
            Assert.IsFalse(a.Log.Any(e => e.StartsWith("appear") || e.StartsWith("warp")), "never teleports");
        }

        [Test]
        public void UnreachableSheCallsOutThenWaitsWhereSheIs()
        {
            var lib = Load("task t once\n  seek player\n  set done true\nend\n");
            var a = new FakeActor { StatusAfterMoveCommand = MoveStatus.Unreachable, PlayerDistance = 12f, Talk = 1.8f };
            var b = new Blackboard();
            var r = StartTask(lib, "t", a, b);
            TickAt(r, a, 0);
            TickAt(r, a, 5.9);
            Assert.AreEqual(0, a.Count("say L_seek_call"));
            TickAt(r, a, 6.1);
            Assert.AreEqual(1, a.Count("say L_seek_call"), "a call from afar after 6 s");
            TickAt(r, a, 10);
            Assert.AreEqual(SeekRun.Phase.Seeking, SeekStep.PhaseOf(r.CurrentContext), "keeps trying");
            TickAt(r, a, 15.1);
            Assert.AreEqual(SeekRun.Phase.Waiting, SeekStep.PhaseOf(r.CurrentContext), "time-out: waits in place");
            Assert.AreEqual(1, a.Count("say L_seek_call"), "only one call");
            TickAt(r, a, 60);
            Assert.IsFalse(b.GetBool("done"));
            a.PlayerDistance = 2.8f;   // the player came over
            TickAt(r, a, 61);
            Assert.IsTrue(b.GetBool("done"));
            Assert.IsFalse(a.Log.Any(e => e.StartsWith("appear") || e.StartsWith("warp")), "no teleport for either of them");

            // Options: dist= / call= / timeout=.
            var lib2 = Load("line L_x \"Hey~\" tone=\"x\"\ntask t once\n  seek player dist=1.2 call=L_x timeout=8\n  set done true\nend\n");
            var step = (SeekStep)lib2.Find("t").Steps[0];
            Assert.AreEqual(1.2f, step.Distance);
            Assert.AreEqual("L_x", step.CallLine);
            Assert.AreEqual(8f, step.Timeout);
            var a2 = new FakeActor { StatusAfterMoveCommand = MoveStatus.Unreachable, PlayerDistance = 12f, Talk = 1.8f };
            var r2 = StartTask(lib2, "t", a2, new Blackboard());
            TickAt(r2, a2, 0);
            CollectionAssert.Contains(a2.Log, "approach player 1.2", "dist= wins over the talk distance");
            TickAt(r2, a2, 8.1);
            Assert.AreEqual(1, a2.Count("say L_x"));
            Assert.AreEqual(SeekRun.Phase.Waiting, SeekStep.PhaseOf(r2.CurrentContext));
        }

        [TestCase("seek player dist=0.1")]
        [TestCase("seek player timeout=0")]
        [TestCase("seek player call=bad-id")]
        [TestCase("seek player speed=2")]
        [TestCase("goto p fast")]
        [TestCase("lead p timeout=0")]
        public void BadOptionsAreErrors(string line)
        {
            var lib = new StoryLibrary();
            lib.AddScript("bad.story", "task t once\n  " + line + "\nend\n");
            Assert.IsTrue(lib.Issues.Any(i => i.IsError), line + " should be an error");
        }

        [Test]
        public void UseOneFreeTimeTimeOutSeeksAtTheTalkDistance()
        {
            var lib = Load(
                "task t once\n" +
                "  free_time blk from=14.5 to=17.5 at=sheep_fence act=tend_sheep on_timeout=late\n" +
                "end\n" +
                "task late priority=routine\n" +
                "  say L_late \"There you are.\" tone=\"x\"\n" +
                "end\n");
            var s = MakeSim(lib, 13f);
            s.A.Talk = 1.6f;
            s.A.PlayerDistance = 20f;
            s.D.StartTaskById("t");
            s.Run(1);
            s.B.SetSystem(FreeTime.RequestKey, StoryValue.From(FreeTime.RequestTimeout));
            s.Run(1);
            CollectionAssert.Contains(s.A.Log, "approach player 1.6", "talk distance, not the old fixed 2.5 m");
            s.A.PlayerDistance = 1.7f;
            s.Run(1);
            Assert.AreEqual(1, s.A.Count("say L_late"));
        }

        [Test]
        public void UseTwoGoodMorningFromDayTwoSeeksDayOneKeepsItsStaging()
        {
            var lib = LoadShipped();
            var wake2 = lib.Find("d2_wake").Steps;
            Assert.IsTrue(wake2.OfType<SeekStep>().Any(), "D2-01 finds the player");
            Assert.IsFalse(wake2.OfType<GotoStep>().Any(g => g.PointId == "bed_side"), "no fixed bed_side any more");
            Assert.Less(wake2.FindIndex(st => st is WarpStep), wake2.FindIndex(st => st is SeekStep), "from the bedroom door");

            var wake1 = lib.Find("intro_wake").Steps;
            Assert.IsTrue(wake1.OfType<GotoStep>().Any(g => g.PointId == "bed_side"), "Day 1 keeps walking in to the bed");
            Assert.IsFalse(wake1.OfType<SeekStep>().Any());

            var morning = lib.Find("react_good_morning").Steps;
            Assert.IsTrue(morning.OfType<SeekStep>().Any(), "Day 3+ good morning seeks the player");
            Assert.IsFalse(morning.OfType<GotoStep>().Any(g => g.PointId == "bed_side"));
            Assert.IsTrue(morning.OfType<WarpStep>().Any(w => w.PointId == "bed_side"), "the after-death staging stays");
        }

        [Test]
        public void UseThreeGoodNightSeeksThePlayerFirst()
        {
            var lib = LoadShipped();
            var night = lib.Find("react_good_night").Steps;
            int seek = night.FindIndex(st => st is SeekStep);
            int say = night.FindIndex(st => st is SayStep s && s.LineId == "L_r_goodnight");
            Assert.That(seek, Is.GreaterThanOrEqualTo(0));
            Assert.Less(seek, say);
            Assert.IsFalse(night.OfType<ApproachStep>().Any());

            var s2 = MakeSim(lib, 21f, autoReactions: true);
            s2.B.Set("day", 3);
            s2.A.Talk = 1.5f;
            s2.A.PlayerDistance = 9f;
            s2.A.StatusAfterMoveCommand = MoveStatus.Moving;
            s2.B.SetSystem("activity", StoryValue.From("sleep"));
            s2.Run(0.5);
            Assert.AreEqual("react_good_night", s2.D.Reaction.Task?.Id);
            CollectionAssert.Contains(s2.A.Log, "approach player 1.5");
            Assert.AreEqual(0, s2.A.Count("say L_r_goodnight"), "not before she has found the player");
            s2.A.PlayerDistance = 1.6f;
            s2.Run(2);
            Assert.AreEqual(1, s2.A.Count("say L_r_goodnight"));
        }
    }

    /// <summary>R2-P1 #6: the study walk-out gives up after 20 s when the player does not follow.</summary>
    public class R2StudyWalkOutTests : R2P1TestBase
    {
        Sim MakeAfternoon(float pathDistance)
        {
            var s = MakeSim(LoadShipped(), 16f, autoReactions: true);
            s.B.Set("day", 2);
            s.B.SetSystem(FreeTime.ActiveKey, StoryValue.From("d2_afternoon"));
            s.A.PlayerDistance = 1f;
            s.A.PathDistance = pathDistance;
            s.B.SetSystem(StoryZoneCatalog.PlayerInKey("study"), StoryValue.From(true));
            s.D.PostSignal("enter:study");
            return s;
        }

        [Test]
        public void PlayerFollowsHerOut()
        {
            var s = MakeAfternoon(1f);
            s.Run(10);
            CollectionAssert.Contains(s.A.Log, "say L_r_study_need");
            CollectionAssert.Contains(s.A.Log, "say L_r_study_rest");
            CollectionAssert.DoesNotContain(s.A.Log, "say L_r_study_back");
            Assert.IsFalse(s.B.GetBool(LeadStep.GaveUpKey));
            Assert.IsFalse(s.B.GetBool("study.let_be"));
        }

        [Test]
        public void PlayerStaysInTheStudyAndSheGoesBackToHerBook()
        {
            var s = MakeAfternoon(10f);
            s.Run(15);
            CollectionAssert.Contains(s.A.Log, "say L_r_study_need");
            CollectionAssert.DoesNotContain(s.A.Log, "say L_r_study_back", "not before 20 s");
            s.Run(15);
            Assert.AreEqual(1, s.A.Count("say L_r_study_back"));
            CollectionAssert.DoesNotContain(s.A.Log, "say L_r_study_rest");
            Assert.IsTrue(s.B.GetBool(LeadStep.GaveUpKey));
            Assert.IsTrue(s.B.GetBool("study.let_be"));
            Assert.AreEqual("d2_afternoon", s.B.GetString(FreeTime.ActiveKey), "the free time goes on");

            // Still in the study: she leaves the player be (no second walk-out loop).
            int asked = s.A.Count("say L_r_study_need");
            s.Run(40);
            Assert.AreEqual(asked, s.A.Count("say L_r_study_need"));

            // Out and back in: the thought and the walk-out again.
            s.B.SetSystem(StoryZoneCatalog.PlayerInKey("study"), StoryValue.From(false));
            s.D.PostSignal("exit:study");
            s.Run(2);
            Assert.IsFalse(s.B.GetBool("study.let_be"));
        }

        [Test]
        public void LeadTimeoutCountsOnlyWhileThePlayerIsAway()
        {
            var lib = Load("task t once\n  lead p timeout=20\n  set done true\nend\n");
            var a = new FakeActor { StatusAfterMoveCommand = MoveStatus.Arrived, PlayerDistance = 8f, PathDistance = 8f };
            var b = new Blackboard();
            var r = StartTask(lib, "t", a, b);
            TickAt(r, a, 0);
            TickAt(r, a, 15);
            a.PathDistance = 2.5f;      // came close: the count restarts and the lead goes on to the end
            TickAt(r, a, 15.5);
            TickAt(r, a, 16);
            TickAt(r, a, 16.5);
            Assert.IsTrue(b.GetBool("done"), "within near at the point = the lead is done");
            Assert.IsFalse(b.GetBool(LeadStep.GaveUpKey));

            var a2 = new FakeActor { StatusAfterMoveCommand = MoveStatus.Arrived, PlayerDistance = 8f, PathDistance = 8f };
            var b2 = new Blackboard();
            var r2 = StartTask(lib, "t", a2, b2);
            TickAt(r2, a2, 0);
            TickAt(r2, a2, 19.9);
            Assert.IsFalse(b2.GetBool("done"));
            TickAt(r2, a2, 20.1);
            Assert.IsTrue(b2.GetBool("done"));
            Assert.IsTrue(b2.GetBool(LeadStep.GaveUpKey));
        }
    }
}
