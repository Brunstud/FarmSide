using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>V0.3 P2: Menu song choice, the one-time Farm Life hint, and the shape of menu.story (pure logic / shipped data).</summary>
    public class P2MenuTests
    {
        class Song { }

        [Test]
        public void InitialMenuPlaysTheFirstSongRevealedForeverTheSecond()
        {
            var maken = new Song();
            var mita = new Song();
            Assert.AreSame(maken, MenuLogic.PickMenuSong(false, maken, mita), "never cleared Ending A: MakenCat");
            Assert.AreSame(mita, MenuLogic.PickMenuSong(true, maken, mita), "cleared once: the Ending A song, MakenCat never again");
            Assert.AreSame(mita, MenuLogic.PickMenuSong(true, maken, mita), "every later Menu entry (Restart included) is the same");
            // a missing file falls back to the other one, never null while one exists
            Assert.AreSame(maken, MenuLogic.PickMenuSong(true, maken, null));
            Assert.AreSame(mita, MenuLogic.PickMenuSong(false, null, mita));
            Assert.IsNull(MenuLogic.PickMenuSong<Song>(true, null, null));
        }

        [Test]
        public void FarmLifeHintOnlyOnceRevealedAndAfterTheCredits()
        {
            Assert.IsTrue(MenuLogic.ShouldHintFarmLife(true, true, false, true));
            Assert.IsFalse(MenuLogic.ShouldHintFarmLife(true, true, false, false), "credits still running: not yet");
            Assert.IsFalse(MenuLogic.ShouldHintFarmLife(false, true, false, true), "Initial never mentions it");
            Assert.IsFalse(MenuLogic.ShouldHintFarmLife(true, false, false, true), "not unlocked");

            // the flow: ask, the line starts and the save flag is set, every later ask says no
            bool hinted = false;
            int spoken = 0;
            for (int menuEntry = 0; menuEntry < 3; menuEntry++)
                if (MenuLogic.ShouldHintFarmLife(true, true, hinted, true)) { spoken++; hinted = true; }
            Assert.AreEqual(1, spoken, "once per save");
        }

        [Test]
        public void TheHintWaitsForAGap()
        {
            Assert.IsTrue(MenuLogic.IsGap(false, false, true, false, false));
            Assert.IsFalse(MenuLogic.IsGap(true, false, true, false, false), "she is performing a line");
            Assert.IsFalse(MenuLogic.IsGap(false, true, true, false, false), "she is speaking");
            Assert.IsFalse(MenuLogic.IsGap(false, false, false, false, false), "the player is on Settings / Credits");
            Assert.IsFalse(MenuLogic.IsGap(false, false, true, true, false), "a button click is pending");
            Assert.IsFalse(MenuLogic.IsGap(false, false, true, false, true), "a transition runs");
        }

        [Test]
        public void MenuStoryDeclaresEveryMenuLineWithATone()
        {
            string path = Path.Combine("Assets/Shicheng/Story/Data/Scripts", "menu.story");
            var lib = new StoryLibrary();
            lib.AddScript("menu.story", File.ReadAllText(path));
            Assert.IsFalse(lib.HasErrors, string.Join("; ", lib.Issues.Select(i => i.ToString())));
            var lines = lib.InlineLines;
            Assert.AreEqual(25, lines.Count, "25 Menu lines (welcome revealed, M01-M14, 9 hovers, the Farm Life hint)");
            Assert.IsTrue(lines.All(l => l.Id.StartsWith("L_menu_") && !string.IsNullOrWhiteSpace(l.Tone) && !string.IsNullOrWhiteSpace(l.Text)));
            Assert.AreEqual(lines.Count, lines.Select(l => l.Id).Distinct().Count(), "ids are unique");
            Assert.IsTrue(lines.Any(l => l.Id == "L_menu_farmlife_unlock" && TtsScript.CleanText(l.Text).StartsWith("Oh, and one more thing")),
                "the export strips the leading expression tag");
        }

        [Test]
        public void MenuWelcomeRoutesInitialToM01ThroughM03AndEndingAToM14Only()
        {
            CollectionAssert.AreEqual(new[] { "L_menu_m01_hello", "L_menu_m02_goods", "L_menu_m03_inside" },
                MenuLogic.WelcomeLineIds(endingReturn: false, isInitial: true, playRevealedWelcome: false));
            CollectionAssert.AreEqual(new[] { "L_menu_m14_ending_welcome_1" },
                MenuLogic.WelcomeLineIds(endingReturn: true, isInitial: false, playRevealedWelcome: true),
                "Ending A return plays M14 only and never chains revealed welcome");
            CollectionAssert.IsEmpty(MenuLogic.WelcomeLineIds(endingReturn: false, isInitial: false, playRevealedWelcome: false));

            var lib = new StoryLibrary();
            lib.AddScript("menu.story", File.ReadAllText(Path.Combine("Assets/Shicheng/Story/Data/Scripts", "menu.story")));
            Assert.IsTrue(lib.Lines.TryGet("L_menu_m01_hello", out var m01));
            Assert.IsTrue(m01.Text.Contains("FarmSide"));
            Assert.IsFalse(m01.Text.Contains("Sunshine"));
            Assert.IsFalse(lib.Lines.Contains("L_menu_welcome_initial"));
            Assert.IsFalse(lib.Lines.Contains("L_menu_m15_ending_welcome_2"));
        }

        [Test]
        public void MultiFaceLinesStripAllTagsForTts()
        {
            string tagged = "[joy]You know what I love? A little honey in my tea! [shy]Hehe… but this is really good, too.";
            string clean = TtsScript.CleanText(tagged);
            Assert.AreEqual("You know what I love? A little honey in my tea! Hehe… but this is really good, too.", clean);
            Assert.IsFalse(clean.Contains("["));
            Assert.AreEqual("[warm] " + clean, TtsScript.S2Text(tagged, "warm"));
            Assert.AreEqual("joy", TtsScript.FirstEmotion(tagged));
        }
    }
}
