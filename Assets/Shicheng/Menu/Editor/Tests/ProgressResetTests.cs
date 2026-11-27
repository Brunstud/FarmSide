using System.IO;
using FarmSide.Story.Runtime;
using NUnit.Framework;

namespace FarmSide.Menu.Tests
{
    // Pure logic of Settings > Reset Progress. Touches the real persistent files, so it saves and restores them.
    public sealed class ProgressResetTests
    {
        string endingBackup, storyBackup;

        [SetUp]
        public void SetUp()
        {
            endingBackup = Stash(EndingProgress.FilePath);
            storyBackup = Stash(StorySaveFile.Path);
        }

        [TearDown]
        public void TearDown()
        {
            EndingProgress.DeleteFiles();
            StorySaveFile.Delete();
            Restore(EndingProgress.FilePath, endingBackup);
            Restore(StorySaveFile.Path, storyBackup);
        }

        static string Stash(string path) => File.Exists(path) ? File.ReadAllText(path) : null;
        static void Restore(string path, string text) { if (text != null) File.WriteAllText(path, text); }

        [Test]
        public void ResetRemovesFilesAndReadsBackDefaults()
        {
            var progress = EndingProgress.Fresh();
            progress.RecordCompletion(false);
            progress.RecordCompletion(true);   // second save also produces the .bak
            Assert.IsTrue(StorySaveFile.Write("{\"x\":1}"));
            Assert.IsTrue(File.Exists(EndingProgress.FilePath));
            Assert.IsTrue(StorySaveFile.Exists);
            Assert.IsTrue(EndingProgress.Read().farmLifeUnlocked);
            Assert.AreEqual(MenuTitleMode.Revealed, ProgressReset.TitleModeFor(EndingProgress.Read(), false, false));

            var receipt = ProgressReset.ClearFiles();

            Assert.IsTrue(receipt.Ok);
            Assert.IsFalse(File.Exists(EndingProgress.FilePath));
            Assert.IsFalse(File.Exists(EndingProgress.FilePath + ".tmp"));
            Assert.IsFalse(File.Exists(EndingProgress.FilePath + ".bak"));
            Assert.IsFalse(StorySaveFile.Exists);
            var back = EndingProgress.Read();
            Assert.IsFalse(back.endingACompleted || back.endingBCompleted || back.farmLifeUnlocked || back.revealedMenuUnlocked || back.farmLifeHinted);
            Assert.AreEqual(MenuTitleMode.Initial, ProgressReset.TitleModeFor(back, false, false));
            StringAssert.Contains("No team save", receipt.teamSave);
        }

        [Test]
        public void SecondTapWithinFiveSecondsExecutes()
        {
            var prompt = new ProgressReset.Prompt();
            Assert.IsFalse(prompt.Tap(10f));
            Assert.AreEqual(ProgressReset.ConfirmLabel, prompt.Label);
            Assert.IsTrue(prompt.Tap(14.9f));
            Assert.AreEqual(ProgressReset.ClearedLabel, prompt.Label);
            Assert.IsFalse(prompt.Tap(15f));   // no double run while "Cleared" shows
            prompt.Tick(16.6f);
            Assert.AreEqual(ProgressReset.IdleLabel, prompt.Label);
        }

        [Test]
        public void ConfirmLapsesAfterFiveSeconds()
        {
            var prompt = new ProgressReset.Prompt();
            prompt.Tap(0f);
            prompt.Tick(5f);
            Assert.AreEqual(ProgressReset.IdleLabel, prompt.Label);
            Assert.IsFalse(prompt.Tap(5.5f));   // a late second tap only re-arms
            Assert.AreEqual(ProgressReset.Phase.Confirm, prompt.Current);
        }
    }
}
