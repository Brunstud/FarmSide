using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>R2-B / R2-E: the Day 2 harvest and cooking guidance after the change, read from the shipped files (run from the project root).</summary>
    public class R2StoryTests
    {
        const string Day2 = "Assets/Shicheng/Story/Data/Scripts/day2.story";
        const string Lines = "Assets/Shicheng/Story/Data/lines.csv";

        static string[] StepLines() => File.ReadAllText(Day2).Replace("\r\n", "\n").Split('\n')
            .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#") && !l.StartsWith("line ")).ToArray();

        static bool Uses(string[] steps, string lineId) => steps.Any(l => l.Contains(lineId));

        [Test]
        public void TheWaterAndStoveStepsAreDisabledButTheirIdsStay()
        {
            var steps = StepLines();
            Assert.IsFalse(Uses(steps, "L_d2_harvest_water"), "the water step is gone");
            Assert.IsFalse(Uses(steps, "L_d2_harvest_bag"), "the bag hint is merged into the basket hint");
            Assert.IsFalse(Uses(steps, "L_d2_cook_stove"), "no stove guidance");
            Assert.IsFalse(Uses(steps, "L_d2_cook_nudge_stove"), "no stove nudge");
            string csv = File.ReadAllText(Lines);
            foreach (string id in new[] { "L_d2_harvest_water", "L_d2_harvest_bag", "L_d2_cook_stove", "L_d2_cook_nudge_stove" })
                Assert.IsTrue(csv.Contains("\n" + id + ",") || csv.StartsWith(id + ","), "id kept in lines.csv: " + id);
        }

        [Test]
        public void SaltComesBeforeTheStirAndTheBasketHintReplacesTheBag()
        {
            var steps = StepLines();
            string cook = steps.Single(l => l.StartsWith("teach intro=L_d2_cook_pot"));
            Assert.Less(cook.IndexOf("L_d2_cook_salt"), cook.IndexOf("L_d2_cook_stir"));
            Assert.Less(cook.IndexOf("L_d2_cook_nudge_salt"), cook.IndexOf("L_d2_cook_nudge_stir"));
            Assert.IsTrue(steps.Any(l => l == "say L_d2_harvest_basket"));
            string csv = File.ReadAllText(Lines).Replace("\r\n", "\n");
            foreach (string id in new[] { "L_d2_harvest_basket", "L_d2_cook_salt", "L_d2_cook_nudge_salt" })
            {
                string row = csv.Split('\n').Single(l => l.StartsWith(id + ","));
                StringAssert.Contains("pending", row, id + " is marked pending (no TTS)");
                StringAssert.DoesNotContain("StoryAudio", row, id + " has no audio yet");
            }
        }

        [Test]
        public void TheNightInvestigationNeverHangsOnTheSmallPrint()
        {
            string text = File.ReadAllText(Day2).Replace("\r\n", "\n");
            int hint = text.IndexOf("think L_d2_hint_magnifier");
            int note = text.IndexOf("wait_until seen.clue.safe_note or seen.task_done.read_map timeout=120");
            Assert.Greater(hint, 0, "right after the safe: the inner voice points at the tiny print / the magnifier");
            Assert.Greater(note, hint, "a timeout on the second wait: she comes back even if the small print is never read");
            int door = text.IndexOf("emit sfx:front_door", note);
            int three = text.IndexOf("think L_d2_note_three", note);
            int back = text.IndexOf("think L_d2_think_back", note);
            int set = text.IndexOf("set d2.note_read true", note);
            Assert.Greater(door, note, "she starts back when the print has been read");
            Assert.Greater(three, door, "the three things come after it");
            Assert.Greater(back, three, "then: she is back, do not let her find me");
            Assert.Greater(set, back);
            string ret = text.Substring(text.IndexOf("task d2_return"));
            Assert.IsFalse(ret.Split((char)10).Take(12).Any(l => l.Trim().StartsWith("emit sfx:front_door") || l.Trim().StartsWith("think L_d2_think_back")),
                "d2_return no longer repeats the door / the thought");
        }
    }
}
