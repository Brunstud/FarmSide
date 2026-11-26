using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>P0: the shipped day1.story, lines.csv and routine tables validate with 0 errors against the story points.</summary>
    public class P0Day1Tests : StoryTestBase
    {
        // Relative to the project root (the Editor's working directory).
        const string DataFolder = "Assets/Shicheng/Story/Data";

        // NPCNavigation ids of StoryPoints.md (StoryPointsSetup.Points).
        static readonly string[] NavigationPoints =
        {
            "bedroom_door", "bed_side", "living_room", "fireplace", "farmhouse_door", "sheep_pen", "sheep_fence", "farm_junction", "farm_field", "stargaze_return",
            "kitchen_stove", "kitchen_counter", "dining_table", "house_rear_right", "house_rear_left", "stargazing_kuri", "cemetery", "study_room",
            "knife_rack", "task_board_kuri", "basement_entrance", "maze_entrance", "maze_return_gate",
        };

        static string Read(string relative) => File.ReadAllText(Path.Combine(DataFolder, relative));

        static StoryLibrary LoadShipped()
        {
            var lib = new StoryLibrary();
            lib.AddScript("day1.story", Read("Scripts/day1.story"));
            lib.AddScript("reactions.story", Read("Scripts/reactions.story"));
            lib.LoadLines(Read("lines.csv"), "lines.csv");
            return lib;
        }

        [Test]
        public void Day1ScriptValidatesWithoutErrors()
        {
            var lib = LoadShipped();
            var issues = StoryValidator.Validate(lib, NavigationPoints);
            var errors = issues.Where(i => i.IsError).Select(i => i.ToString()).ToList();
            Assert.IsEmpty(errors, string.Join("\n", errors));

            var intro = lib.Find("intro_wake");
            Assert.IsNotNull(intro, "intro_wake is the Day 1 entry (NpcDirector.BeginDay1)");
            Assert.AreEqual(TaskPriority.Story, intro.Priority);
            Assert.IsTrue(intro.Once);
        }

        [Test]
        public void Day1LinesAreStableEnglishLinesWithATone()
        {
            var lib = LoadShipped();
            var day1 = lib.InlineLines.Where(l => l.File == "day1.story" && LineTable.IsVoiced(l)).ToList();
            Assert.Greater(day1.Count, 40);
            foreach (var line in day1)
            {
                Assert.IsFalse(line.Draft, line.Id + " must have a stable id");
                StringAssert.StartsWith("L_d1_", line.Id);
                Assert.IsNotEmpty(line.Tone, line.Id + " needs tone=\"...\" (Fish Audio S2 prompt)");
                string clean = TtsScript.CleanText(line.Text);
                Assert.IsFalse(clean.Any(c => c >= 0x4E00 && c <= 0x9FFF), line.Id + ": player-facing text is English");
            }
        }

        [Test]
        public void RoutineTablesMatchTheStoryPoints()
        {
            var errors = new List<StoryError>();
            var routine = new RoutineData
            {
                Schedule = Schedule.Parse(Read("schedule.csv"), "schedule.csv", errors),
                Routes = RouteTable.Parse(Read("routes.csv"), "routes.csv", errors),
                Activities = ActivityTable.Parse(Read("activities.csv"), "activities.csv", errors),
            };
            routine.Validate(NavigationPoints, errors, new NpcStatsSettings().sleepPoint);
            Assert.IsEmpty(errors, string.Join("\n", errors));
            Assert.AreEqual("study_room", new NpcStatsSettings().sleepPoint);
            Assert.AreEqual("sleep", routine.Schedule.Find(3f).Activity);
            Assert.AreEqual("study_room", routine.Schedule.Find(3f).Target);
            Assert.IsTrue(routine.Activities.TryGet("cook", out var cook));
            Assert.AreEqual("Cooking…", cook.Label);
        }

        [Test]
        public void GravesToStargazeWalkHasEnoughChatLines()
        {
            // P2-10: cemetery -> house_rear_right -> house_rear_left -> stargazing_kuri is about 45 s at 1.2 m/s (about 54 m of path);
            // chat fires every 8-12 s (10 s average) and each line is spoken once, so the pool must cover at least 45 / 12 lines.
            const double EstimatedWalkSeconds = 45, SlowestChatGap = 12;
            var pool = Regex.Matches(Read("Scripts/day1.story"), @"^line (L_d1_talk_stars_\w+) ", RegexOptions.Multiline)
                .Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.GreaterOrEqual(pool.Count, EstimatedWalkSeconds / SlowestChatGap, string.Join(", ", pool));
            Assert.GreaterOrEqual(pool.Count, 5);
        }
    }
}
