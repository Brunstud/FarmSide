using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    public class StageTimelineTests : StoryTestBase
    {
        const string Data = "Assets/Shicheng/Story/Data/";
        StageTimeline Timeline() => new StageTimeline(File.ReadAllText(Data+"StageTimeline.csv"));

        [TestCase(1,8.5f,"intro_wake")]
        [TestCase(2,8.5f,"d2_wake")]
        [TestCase(2,9.5f,"d2_morning")]
        [TestCase(2,10.75f,"d2_sheep")]
        [TestCase(2,11f,"d2_harvest")]
        [TestCase(2,0.17f,"d2_investigate")]
        public void TimeSelectsScriptStage(int day,float hour,string task) =>
            Assert.AreEqual(task,Timeline().Resolve(day,hour).Id);

        Director Create()
        {
            var lib = new StoryLibrary();
            foreach (string file in new[]{"day1.story","day2.story","reactions.story"})
                lib.AddScript(file,File.ReadAllText(Data+"Scripts/"+file));
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            return new Director(lib,board,new FakeActor()) { Timeline=Timeline() };
        }

        [Test]
        public void ForwardAndBackwardPreserveEventHistoryAndRewardOnce()
        {
            var d=Create();
            int emitted=0;
            d.Emitted+=_ => emitted++;
            d.Board.SetSystem("seen.test",StoryValue.From(true));
            d.Board.SetSystem("held.hoe",StoryValue.From(true));
            Assert.IsNotNull(d.EnterStage("d2_lunch"));
            Assert.IsTrue(d.Board.GetBool("d1.done"));
            Assert.IsTrue(d.Board.GetBool("d2.harvest_done"));
            Assert.IsFalse(d.Board.GetBool("seen.task_done.harvest"));
            Assert.AreEqual("d2_lunch",d.Story.Task.Id);
            Assert.Contains("d2_harvest",d.Completed.ToList());
            d.Board.Set("d2.spotted",true);
            int reward=d.Board.GetInt("affection");
            Assert.Greater(reward,0);
            d.EnterStage("d1_chores");
            Assert.IsFalse(d.Board.GetBool("d2.harvest_done"));
            Assert.IsFalse(d.Board.GetBool("d1.chores_done"));
            Assert.IsFalse(d.Board.GetBool("d2.spotted"));
            Assert.IsTrue(d.Board.GetBool("d1.dressed"));
            CollectionAssert.DoesNotContain(d.Completed,"d2_harvest");
            d.EnterStage("d2_lunch");
            Assert.AreEqual(reward,d.Board.GetInt("affection"));
            Assert.IsTrue(d.Board.GetBool("seen.test") && d.Board.GetBool("held.hoe"));
            Assert.AreEqual(0,emitted);
        }

        [Test]
        public void OnlyExternalTimeStartsAStage()
        {
            var d=Create();
            d.SeekToTime(1,13f,TimeSource.Story);
            Assert.IsFalse(d.Story.IsActive);
            d.SeekToTime(1,13f,TimeSource.Debug);
            Assert.AreEqual("d1_field",d.Story.Task.Id);
            d.SeekToTime(4,9f,TimeSource.Debug);
            Assert.IsFalse(d.Story.IsActive);
            Assert.AreEqual(4,d.Board.GetInt("day"));
        }

        [Test]
        public void ExactSnapshotPrecedesProjection()
        {
            var d = Create();
            d.LoadCheckpoint = id => id == "d1_tea";
            d.StagePlacement = s => throw new System.Exception("exact snapshot was overwritten");
            StringAssert.Contains("exact",d.EnterStage("d1_tea"));
            Assert.IsEmpty(d.Completed);
        }

        [Test]
        public void DeferredRewardsAndOptionalAssumptions()
        {
            var d = Create();
            d.EnterStage("d1_tea",assumeOccurred:true,applySkippedRewards:false);
            Assert.AreEqual(0,d.Board.GetInt("affection"));
            Assert.IsTrue(d.Board.GetBool("seen.task_done.water_houseplant"));
            Assert.IsFalse(d.Board.Snapshot().Any(kv => kv.Key=="seen.task_done.water_houseplant"));
            d.EnterStage("d1_tea");
            Assert.Greater(d.Board.GetInt("affection"),0);
            Assert.IsFalse(d.Board.GetBool("seen.task_done.water_houseplant"));
        }

        [Test]
        public void DemoEndsAtInvestigation()
        {
            var table=Timeline();
            var list=table.DemoAfter(1,13,"d1_field",new string[0]);
            Assert.AreEqual("d1_afternoon",list.First().Id);
            Assert.AreEqual("d2_investigate",list.Last().Id);
            Assert.IsEmpty(table.DemoAfter(2,23,"d2_investigate",new string[0]));
            Assert.IsEmpty(table.DemoAfter(3,9,null,new string[0]));
            Assert.AreEqual("d2_wake",table.NextMorning(1).Id);
            Assert.AreEqual("d3_new",table.NextMorning(2).Id);
            Assert.IsNull(table.NextMorning(3));
        }

        sealed class TestClock : IClockDevice
        {
            public bool Available => true;
            public float Hour { get; set; }
            public bool Flowing { get; set; }
            public float MinutesPerSecond { get; set; }
            public void JumpTo(float hour, float seconds) => Hour = hour;
            public void StartFlow(float minutesPerSecond) { Flowing = true; MinutesPerSecond = minutesPerSecond; }
            public void StopFlow() { Flowing = false; MinutesPerSecond = 0f; }
        }

        [Test]
        public void SkipToNextMorningAdvancesDayAndMorningTask()
        {
            var d = Create();
            var clock = new TestClock();
            d.Clock = new StoryClock(clock) { ControlClock = true };
            StoryStage placed = null;
            d.StagePlacement = s => { placed = s; return null; };

            d.Board.Set("day", 1);
            Assert.IsNotNull(d.SkipToNextMorning());
            Assert.AreEqual(2, d.Board.GetInt("day"));
            Assert.AreEqual(8.5f, clock.Hour, 0.001f);
            Assert.AreEqual("d2_wake", d.Story.Task.Id);
            Assert.IsTrue(d.Board.GetBool("d1.done"));
            Assert.AreEqual("WakeSpawn", placed.PlayerPoint);
            Assert.AreEqual("bedroom_door", placed.NpcPoint);

            Assert.IsNotNull(d.SkipToNextMorning());
            Assert.AreEqual(3, d.Board.GetInt("day"));
            Assert.AreEqual(8.5f, clock.Hour, 0.001f);
            Assert.AreEqual("react_good_morning", d.Reaction.Task.Id);
            Assert.AreEqual("WakeSpawn", placed.PlayerPoint);
            Assert.AreEqual("bedroom_door", placed.NpcPoint);

            d.Board.Set("d3.fuse", true);
            d.Board.Set("wake.after_death", true);
            Assert.IsNotNull(d.SkipToNextMorning());
            Assert.AreEqual(4, d.Board.GetInt("day"));
            Assert.AreEqual(8.5f, clock.Hour, 0.001f);
            Assert.AreEqual("react_good_morning", d.Reaction.Task.Id);
            Assert.IsFalse(d.Board.GetBool("wake.after_death"));
            Assert.IsTrue(d.Board.GetBool("d3.fuse"));
        }

        [Test]
        public void BedPanelVisibilityRules()
        {
            var board = new Blackboard();
            Assert.IsTrue(DemoStages.CanShowBedPanel(true, false, 1, 13f, false, true, false, true, false, false, false, board, true));
            Assert.IsFalse(DemoStages.CanShowBedPanel(false, false, 1, 13f, false, true, false, true, false, false, false, board, true));
            Assert.IsTrue(DemoStages.CanShowBedPanel(false, true, 1, 13f, false, true, false, true, false, false, false, board, true));
            Assert.IsFalse(DemoStages.CanShowBedPanel(true, false, 3, 13f, false, true, false, true, false, false, false, board, true));
            Assert.IsFalse(DemoStages.CanShowBedPanel(true, false, 2, 22.5f, false, true, false, true, false, false, false, board, true));
            Assert.IsFalse(DemoStages.CanShowBedPanel(true, false, 2, 13f, false, true, false, true, true, false, false, board, true));
            Assert.IsFalse(DemoStages.CanShowBedPanel(true, false, 2, 13f, false, true, false, true, false, true, false, board, true));
            Assert.IsFalse(DemoStages.CanShowBedPanel(true, false, 2, 13f, false, true, false, true, false, false, true, board, true));
            board.Set(SleepRules.LockedKey, true);
            Assert.IsFalse(DemoStages.CanShowBedPanel(true, false, 2, 13f, false, true, false, true, false, false, false, board, true));
            board.Set(SleepRules.LockedKey, false);
            board.Set(SleepRules.AllowedKey, true);
            Assert.IsFalse(DemoStages.CanShowBedPanel(true, false, 1, 13f, false, true, false, true, false, false, false, board, true));
        }
    }
}
