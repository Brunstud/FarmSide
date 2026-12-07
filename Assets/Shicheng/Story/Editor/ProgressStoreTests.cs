using System;
using System.Collections.Generic;
using System.IO;
using FarmSide.Menu;
using FarmSide.Story.Runtime;
using NUnit.Framework;

namespace FarmSide.Story.EditorTools
{
    public sealed class ProgressStoreTests
    {
        string root;
        ProgressStore store, previousStore;
        EndingProgress previousEnding;
        readonly List<string> warnings = new List<string>();

        [SetUp]
        public void Before()
        {
            root = Path.Combine(Path.GetTempPath(), "FarmSide-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            warnings.Clear();
            store = new ProgressStore(root, warnings.Add);
            previousStore = ProgressService.StorageOverride;
            previousEnding = EndingProgress.Live;
            EndingProgress.Live = null;
            ProgressService.StorageOverride = store;
        }

        [TearDown]
        public void After()
        {
            ProgressService.StorageOverride = previousStore;
            EndingProgress.Live = previousEnding;
            Directory.Delete(root, true);
        }

        static StorySaveData Sample(string id = "morning") => new StorySaveData
        {
            day = 2, hour = 18, checkpointLabel = "Day 2 · Evening", currentStory = id,
            statsModelVersion = NpcStatsConfig.NpcStatsModelVersion, savedAt = "2026-01-02T18:00:00Z",
        };

        [Test]
        public void ContinueIsVisibleOnlyWithAUsableStorySlot()
        {
            bool Visible() => MenuProgressRules.ShowContinue(ProgressService.TryReadSummary().valid);
            Assert.IsFalse(Visible());
            Assert.IsTrue(store.Change(d => d.story = Sample()));
            Assert.IsTrue(Visible());
            File.WriteAllText(store.PathName, "{");
            Assert.IsFalse(Visible());
            File.WriteAllText(store.PathName, new ProgressDocument { story = Sample(), statsModelVersion = 999 }.Encode());
            Assert.IsFalse(Visible());
        }

        [Test]
        public void ReturnGestureConsumesOnlyShortPressesInEligibleScenes()
        {
            var gesture = new MenuProgressRules.ReturnGesture();
            gesture.Press(true, 0);
            Assert.IsTrue(gesture.Release(true, 0.79));
            Assert.IsFalse(gesture.Release(true, 0.79));
            gesture.Press(true, 0);
            Assert.IsFalse(gesture.Release(true, 0.8));
            gesture.Press(false, 1);
            Assert.IsFalse(gesture.Release(true, 1.1));
            gesture.Press(true, 2);
            gesture.Cancel();
            Assert.IsFalse(gesture.Release(true, 2.1));
            gesture.Press(true, 3);
            Assert.IsFalse(gesture.Release(false, 3.1));
            Assert.AreEqual("Save & Return", MenuProgressRules.SaveReturnLabel(true, "Day 2"));
            Assert.AreEqual("Return (last auto-save: Day 2)", MenuProgressRules.SaveReturnLabel(false, "Day 2"));
        }

        [Test]
        public void WristHintPersistsAcrossReopenAndResetClearsIt()
        {
            bool Offer(bool wearing, bool idle) => MenuProgressRules.CanOfferSaveHint(wearing, idle, ProgressService.HasHint("saveTap"));
            Assert.IsFalse(Offer(false, true));
            Assert.IsFalse(Offer(true, false));
            Assert.IsTrue(Offer(true, true));
            Assert.IsTrue(ProgressService.MarkHintShown("saveTap"));
            ProgressService.StorageOverride = new ProgressStore(root, warnings.Add);
            Assert.IsFalse(Offer(true, true));
            Assert.IsTrue(ProgressService.ResetAll());
            Assert.IsTrue(Offer(true, true));
        }

        [Test]
        public void LegacyPairMigratesOnlyAfterBothRead()
        {
            string ending = Path.Combine(root, "farm_side_ending_progress.json");
            string story = Path.Combine(root, "farmside_story.json");
            File.WriteAllText(ending, "{\"version\":1,\"endingACompleted\":true}");
            File.WriteAllText(story, "broken");
            Assert.IsFalse(store.TryRead(out _));
            Assert.IsFalse(File.Exists(store.PathName));
            Assert.IsTrue(File.Exists(ending));
            File.WriteAllText(story, "{\"version\":1,\"blackboard\":[{\"key\":\"day\",\"kind\":\"int\",\"value\":\"3\"}]}");
            Assert.IsTrue(store.TryRead(out var migrated));
            Assert.AreEqual(2, migrated.story.version);
            Assert.AreEqual(3, ProgressService.TryReadSummary().day);
            Assert.IsTrue(migrated.ending.farmLifeUnlocked);
            Assert.IsTrue(File.Exists(ending + ".old") && File.Exists(story + ".old"));
            Assert.IsFalse(File.Exists(ending) || File.Exists(story));
        }

        [Test]
        public void ExpiredStatsWarnOnceAndKeepEndingAndUi()
        {
            var data = new ProgressDocument { story = Sample(), statsModelVersion = 99 };
            data.ending.endingBCompleted = true;
            data.ui.hintsShown.Add("saveTap");
            File.WriteAllText(store.PathName, data.Encode());
            Assert.IsFalse(ProgressService.TryReadSummary().valid);
            Assert.IsTrue(ProgressService.HasHint("saveTap"));
            Assert.IsTrue(EndingProgress.Read().endingBCompleted);
            Assert.AreEqual(1, warnings.Count);
        }

        [Test]
        public void InterruptedReplaceReadsBackupAndKeepsItOnNextWrite()
        {
            Assert.IsTrue(store.Change(d => d.story = Sample()));
            File.Move(store.PathName, store.PathName + ".bak");
            Assert.IsTrue(ProgressService.TryReadSummary().valid);
            Assert.IsTrue(ProgressService.MarkHintShown("saveTap"));
            Assert.IsTrue(File.Exists(store.PathName + ".bak"));
            Assert.IsTrue(ProgressService.TryReadSummary().valid);
        }

        [TestCase("{")]
        [TestCase("{}")]
        [TestCase("{\"version\":999}")]
        public void InvalidDocumentsPreservePrimaryAndBackup(string content)
        {
            File.WriteAllText(store.PathName, content);
            File.WriteAllText(store.PathName + ".bak", "backup");
            EndingProgress.Read().RecordCompletion(false);
            Assert.IsFalse(ProgressService.MarkHintShown("saveTap"));
            Assert.AreEqual(content, File.ReadAllText(store.PathName));
            Assert.AreEqual("backup", File.ReadAllText(store.PathName + ".bak"));
        }

        [Test]
        public void CompletionClearsStoryInSameCommitIncludingRepeatEnding()
        {
            var ending = EndingProgress.Read();
            ending.RecordCompletion(false);
            Assert.IsTrue(store.Change(d => d.story = Sample()));
            Assert.IsTrue(ProgressService.MarkHintShown("saveTap"));
            string previous = File.ReadAllText(store.PathName);
            ending.RecordCompletion(false);
            Assert.AreEqual(previous, File.ReadAllText(store.PathName + ".bak"));
            Assert.IsFalse(ProgressService.TryReadSummary().valid);
            StringAssert.Contains("\"story\":null", File.ReadAllText(store.PathName));
            Assert.IsTrue(ending.endingACompleted && ProgressService.HasHint("saveTap"));
        }

        [Test]
        public void EndingOnlyResetAndShiftF9PreserveSiblingBlocks()
        {
            var ending = EndingProgress.Read();
            ending.RecordCompletion(false);
            store.Change(d => d.story = Sample());
            ProgressService.MarkHintShown("saveTap");
            Assert.IsTrue(EndingProgress.ResetEndingOnly());
            Assert.IsTrue(ProgressService.TryReadSummary().valid);
            Assert.IsFalse(ending.farmLifeUnlocked);
            ending.RecordCompletion(true);
            store.Change(d => d.story = Sample());
            Assert.IsTrue(StorySaveFile.Delete());
            Assert.IsTrue(EndingProgress.Read().endingBCompleted);
            Assert.IsTrue(ProgressService.HasHint("saveTap"));
            Assert.IsFalse(ProgressService.TryReadSummary().valid);
        }

        [Test]
        public void NewRunAndMenuPlanPreserveLastCheckpointAndResetClearsLiveEnding()
        {
            var ending = EndingProgress.Read();
            ending.RecordCompletion(true);
            store.Change(d => d.story = Sample());
            StoryGameplay.StartNewRun();
            Assert.AreEqual("Day 2 · Evening", ProgressService.ReturnToMenuPlan(true));
            CheckpointLibrary.Record(Sample());
            File.WriteAllText(store.PathName + ".tmp", "");
            Assert.IsTrue(ProgressService.ResetAll());
            Assert.IsFalse(ending.endingBCompleted || ProgressService.TryReadSummary().valid);
            foreach (var suffix in new[] { "", ".tmp", ".bak" }) Assert.IsFalse(File.Exists(store.PathName + suffix));
            Assert.IsTrue(File.Exists(Path.Combine(root, "debug_checkpoints", "morning.json")));
        }

        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        [TestCase(false, false, false)]
        public void HourAndManualSaveRequireIdleSession(bool ready, bool storyRunning, bool allowed)
        {
            Assert.AreEqual(allowed, ProgressService.CanManualSave(ready, storyRunning, out string reason));
            Assert.AreEqual(allowed, string.IsNullOrEmpty(reason));
        }

        [Test]
        public void CheckpointsListInStoryOrderAndLoadOnlyCurrentModel()
        {
            var lib = new StoryLibrary();
            foreach (var id in new[] { "z", "a", "missing" }) lib.Tasks.Add(new StoryTask { Id = id });
            CheckpointLibrary.Record(Sample("z"));
            var old = Sample("a");
            old.statsModelVersion++;
            CheckpointLibrary.Record(old);
            string dir = Path.Combine(root, "debug_checkpoints");
            var entries = CheckpointLibrary.List(dir, lib);
            CollectionAssert.AreEqual(new[] { "z", "a", "missing" }, entries.ConvertAll(e => e.taskId));
            Assert.IsTrue(entries[0].hasSnapshot && !entries[0].expired);
            Assert.IsTrue(entries[1].expired);
            Assert.IsFalse(entries[2].hasSnapshot);
            Assert.IsTrue(CheckpointLibrary.Load(dir, "z", data => data.currentStory == "z" && data.day == 2));
            Assert.IsFalse(CheckpointLibrary.Load(dir, "a", data => throw new Exception("expired snapshot applied")));
        }
    }
}
