using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>S5 (V0.2 P0): the name rule, the stargazing timeline, the mirror thanks, the rewritten talks.</summary>
    public class S5StoryTests : R2P1TestBase
    {
        [Test]
        public void SheDoesNotSaySunshineBeforeTheGraves()
        {
            var lib = LoadShipped();
            var name = new Regex(@"\bSunshine\b");
            CollectionAssert.AreEquivalent(new[] { "L_d1_graves_today", "P_d1_graves_name", "L_d1_stars_glad", "L_d1_goodnight" },
                lib.InlineLines.Where(l => l.File == "day1.story" && name.IsMatch(l.Text)).Select(l => l.Id).ToArray());
            Assert.IsFalse(name.IsMatch(lib.InlineLines.Single(l => l.Id == "L_seek_call").Text), "she also calls on Day 1");
            var graves = lib.Find("d1_graves").Steps;
            Assert.Less(graves.FindIndex(s => s is SayStep x && x.LineId == "L_d1_graves_today"),
                graves.FindIndex(s => s is ThinkStep x && x.LineId == "P_d1_graves_name"));
            Assert.AreEqual(1, graves.OfType<ThinkStep>().Count());
        }

        [Test]
        public void NoPlayerThoughtSpeaksForThePlayerAtLunchAndByTheFire()
        {
            var lib = LoadShipped();
            foreach (var gone in new[] { "P_d1_plants_reply", "P_d2_wake_morning" }) Assert.IsFalse(lib.Lines.Contains(gone), gone);
            foreach (var id in new[] { "d2_lunch", "d2_fireside", "d1_stars", "d2_wake" })
                Assert.IsEmpty(lib.Find(id).Steps.OfType<ThinkStep>().Where(t => t.LineId.StartsWith("P_")).ToList(), id);
            var fire = lib.Find("d2_fireside").Steps.OfType<SayStep>().Select(s => s.LineId).ToList();
            foreach (var keep in new[] { "L_d2_talk_forever", "L_d2_talk_sentimental", "L_d2_talk_thanks" }) CollectionAssert.Contains(fire, keep);
            // the praise of the dish comes right after the cook step (must = the soup is done)
            var lunch = lib.Find("d2_lunch").Steps;
            int cook = lunch.FindIndex(s => s is TeachStep t && t.WaitPattern.Contains("task_done:cook_soup"));
            Assert.IsTrue(((TeachStep)lunch[cook]).Must);
            Assert.Greater(lunch.FindIndex(s => s is SayStep x && x.LineId == "L_d2_cook_done"), cook);
        }

        [Test]
        public void SongClockFollowsTheSongAndNeverHangs()
        {
            var c = new SongClock();
            c.Start();
            c.Tick(0.5, -1);
            Assert.AreEqual(0.5, c.Time, 1e-6, "no sound yet: the frame time");
            c.Tick(0.1, 0.2);
            Assert.AreEqual(0.2, c.Time, 1e-6, "the song is the time");
            c.Tick(5, 100);
            Assert.AreEqual(100, c.Time, 1e-6, "a hitch cannot drift");
            c.Tick(0.5, 0.1);
            Assert.IsTrue(c.Ended, "a looping clip started again");
            Assert.AreEqual(100.5, c.Time, 1e-6);
            c.Start();
            for (int i = 0; i < 100; i++) c.Tick(0.1, -1);
            Assert.AreEqual(10, c.Time, 1e-3, "no clip at all");
            c.Start();
            c.Tick(0.1, 3);
            c.Tick(0.6, -1);
            Assert.IsFalse(c.Ended);
            c.Tick(0.6, -1);
            Assert.IsTrue(c.Ended, "over: the rest of the talk still goes on");
        }

        [TestCase(3.0)]   // every line takes 3 s
        [TestCase(1.0)]
        public void TheStargazingLinesSitOnTheSong(double lineSeconds)
        {
            var s = MakeSim(LoadShipped(), 21f);
            s.A.LineDuration = s.A.ThinkDuration = lineSeconds;
            s.A.PlayerDistance = 1f;
            s.A.PathDistance = 1f;
            Assert.IsNotNull(s.D.JumpToTask("d1_stars"));
            double start = -1, end = -1;
            var said = new Dictionary<string, double>();
            int read = 0;
            for (int i = 0; i < 4000 && end < 0; i++)
            {
                s.Run(0.1, 0.1);
                if (start < 0 && s.Count("stargaze:start") > 0) start = s.A.Now;
                if (start < 0) s.D.PostSignal("player:look_up");
                else s.B.SetSystem(SongClock.TimeKey, StoryValue.From(s.A.Now - start));
                for (; read < s.A.Log.Count; read++)
                {
                    var m = Regex.Match(s.A.Log[read], @"^(?:say|think) (L_d1_\w+)");
                    if (m.Success && start >= 0) said[m.Groups[1].Value] = s.A.Now - start;
                }
                if (s.Count("stargaze:end") > 0) end = s.A.Now - start;
            }
            Assert.GreaterOrEqual(start, 0, "the music started");
            Assert.AreEqual(7, said["L_d1_stars_names"], 0.5);
            Assert.AreEqual(70, said["L_d1_stars_here"], 0.5);
            Assert.Less(said["L_d1_stars_here"] + lineSeconds, 79);
            Assert.IsFalse(said.Values.Any(t => t >= 79 - 0.2 && t < 93), "1:19 - 1:33 belongs to the music");
            Assert.GreaterOrEqual(said["L_d1_stars_wonderful"], 93);
            Assert.LessOrEqual(said["L_d1_stars_glad"] + lineSeconds, 100.2, "S10 is over by 1:40");
            Assert.GreaterOrEqual(said["L_d1_stars_home"], 104 - 0.2);
            Assert.AreEqual(107, end, 1.0, "the song is not cut");
            Assert.That(s.C.Hour, Is.GreaterThan(2f).And.LessThan(3f), "past midnight, before the 03:00 cap");
            Assert.IsFalse(s.C.Flowing);
        }

        [Test]
        public void TheMusicWaitsForThePlayer()
        {
            var s = MakeSim(LoadShipped(), 21f);
            s.A.PlayerDistance = 1f;
            s.A.PathDistance = 1f;
            Assert.IsNotNull(s.D.JumpToTask("d1_stars"));
            for (int i = 0; i < 400 && !s.A.Log.Contains("say L_d1_stars_lie"); i++) s.Run(0.25);
            s.A.PlayerDistance = 20f;
            s.Run(300);
            Assert.AreEqual(0, s.Count("stargaze:start"), "nobody lies beside her: no music");
            s.A.PlayerDistance = 1f;
            s.Run(200);   // never looks up: two nudges, then it goes on anyway
            Assert.AreEqual(1, s.Count("stargaze:start"));
        }

        [TestCase(14f, false)]   // before 16:00: she rests on
        [TestCase(16.5f, true)]
        public void AKnockOnTheStudyDoorFindsHerFrom16On(float hour, bool found)
        {
            var s = MakeSim(LoadShipped(), 12f);
            s.B.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(true));
            s.A.PlayerDistance = 1f;
            Assert.IsNotNull(s.D.JumpToTask("d2_afternoon"));
            s.Run(8);
            Assert.AreEqual("d2_afternoon", s.B.GetString(FreeTime.ActiveKey));
            s.C.Hour = hour;
            s.Run(1);
            s.D.PostSignal("knock:study");
            s.Run(6);
            Assert.AreEqual(found, s.A.Log.Contains("say L_d2_free_found_pm"));
            Assert.AreEqual(found, s.B.GetBool("did.found_d2_pm"));
            CollectionAssert.DoesNotContain(s.A.Log, "say L_d2_free_invite_pm", "one of the two branches");
        }

        [Test]
        public void NobodyKnocksSoSheComesAtSix()
        {
            var s = MakeSim(LoadShipped(), 12f);
            s.B.SetSystem(SightWatch.OutOfSightKey, StoryValue.From(true));
            s.A.PlayerDistance = 1f;
            s.A.StatusAfterMoveCommand = MoveStatus.Arrived;
            Assert.IsNotNull(s.D.JumpToTask("d2_afternoon"));
            s.Run(8);
            s.C.Hour = 17.95f;
            s.Run(15);
            CollectionAssert.Contains(s.A.Log, "say L_d2_free_invite_pm");
            CollectionAssert.DoesNotContain(s.A.Log, "say L_d2_free_found_pm");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheCardThoughtOnlyWhileTheCleaningGoesOn(bool choresDone)
        {
            var s = MakeSim(LoadShipped(), 10f, autoReactions: true);
            s.B.Set("d1.mirror_done", true);
            s.B.Set("d1.chores_done", choresDone);
            SignalMemory.Record(s.B, "item_placed:hand_mirror@fireplace");
            s.Run(20);
            Assert.AreEqual(!choresDone, s.A.Log.Contains("think P_d1_mirror_card"));
        }

        [TestCase(false, 1)]   // put there the same day
        [TestCase(true, 0)]    // after the tea started: not now ...
        public void TheMirrorOnTheMantelIsThankedOnce(bool late, int expected)
        {
            var s = MakeSim(LoadShipped(), 10f, autoReactions: true);
            s.B.Set("d1.chores_started", true);
            s.B.Set("d1.mirror_done", true);
            s.B.Set("d1.afternoon_done", late);
            s.Run(2);
            CollectionAssert.DoesNotContain(s.A.Log, "say L_d1_mirror_there", "not placed yet");
            SignalMemory.Record(s.B, "item_placed:hand_mirror@fireplace");
            s.Run(20);
            Assert.AreEqual(expected, s.A.Log.Count(e => e == "say L_d1_mirror_there"));
            s.B.Set("d2.wake", true);   // ... but the next morning
            s.Run(20);
            Assert.AreEqual(1, s.A.Log.Count(e => e == "say L_d1_mirror_there"), "once");
        }
    }
}
