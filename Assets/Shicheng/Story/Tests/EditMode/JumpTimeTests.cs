using System.IO;
using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>U-E: the Story Debug Panel's jump restores day, time and clock mode of the node (pure resolver of Core/StoryNodeTime.cs).</summary>
    public class JumpTimeTests
    {
        const string Data = "Assets/Shicheng/Story/Data";

        static StoryLibrary LoadShipped()
        {
            var lib = new StoryLibrary();
            foreach (var path in Directory.GetFiles(Data + "/Scripts", "*.story").OrderBy(p => p, System.StringComparer.Ordinal))
                lib.AddScript(Path.GetFileName(path), File.ReadAllText(path).Replace("\r\n", "\n"));
            return lib;
        }

        [Test]
        public void EveryJumpNodeHasAStartInTheOutlinesOrderAndTheRightClockMode()
        {
            var lib = LoadShipped();
            var story = lib.Tasks.Where(t => t.Priority == TaskPriority.Story).ToList();
            Assert.Greater(story.Count, 25);

            var starts = story.ToDictionary(t => t.Id, t => StoryNodeTime.Resolve(lib, t));
            foreach (var t in story)
            {
                var n = starts[t.Id];
                if (!n.HasTime) { Assert.AreEqual("kuri_social.story", t.File, t.Id + ": only the body-holder helpers have no time"); continue; }
                Assert.That(n.Hour, Is.InRange(0f, 24f), t.Id);
                Assert.AreEqual(n.Day >= 3 ? IdleClockMode.Flow : IdleClockMode.Fixed, n.Mode, t.Id + ": Day 1-2 Fixed, Day 3+ Flow");
                Assert.AreEqual(StoryNodeTime.DayOfFile(t.File), n.Day, t.Id);
            }

            // the table rows, in the table's order: the beats' own nodes never go backwards inside one day (06:00 = the start of a story day)
            var beatNode = new[]
            {
                (1, "intro_wake"), (1, "d1_chores"), (1, "d1_field"), (1, "d1_tea"), (1, "d1_graves"), (1, "d1_stars"),
                (2, "d2_wake"), (2, "d2_sheep"), (2, "d2_harvest"), (2, "d2_lunch"), (2, "d2_fireside"), (2, "d2_leave"),
            };
            foreach (int day in new[] { 1, 2 })
            {
                float last = -1f;
                foreach (var (d, id) in beatNode)
                {
                    if (d != day) continue;
                    float order = StoryNodeTime.DayOrder(starts[id].Hour);
                    Assert.GreaterOrEqual(order, last, $"{id} must not start before the beat before it");
                    last = order;
                }
                // and every node of the day's file, in file order
                float prev = -1f;
                foreach (var t in story.Where(t => StoryNodeTime.DayOfFile(t.File) == day))
                {
                    float order = StoryNodeTime.DayOrder(starts[t.Id].Hour);
                    Assert.GreaterOrEqual(order, prev, $"{t.File}: {t.Id} starts before the node before it");
                    prev = order;
                }
            }

            // the three ways, in order of priority
            Assert.AreEqual(NodeTimeSource.Script, starts["d1_stars"].Source);
            Assert.AreEqual(21f, starts["d1_stars"].Hour, 1e-4f);
            Assert.AreEqual(NodeTimeSource.Script, starts["d1_afternoon"].Source, "free_time from= is a time setter too");
            Assert.AreEqual(14.5f, starts["d1_afternoon"].Hour, 1e-4f);
            Assert.AreEqual(NodeTimeSource.Table, starts["d1_dress"].Source);
            Assert.AreEqual(8.5f, starts["d1_dress"].Hour, 1e-4f);
            Assert.AreEqual(NodeTimeSource.Table, starts["d3_tea_run"].Source);
            Assert.AreEqual(3, starts["d3_tea_run"].Day);
            Assert.AreEqual(IdleClockMode.Flow, starts["d3_tea_run"].Mode);
            Assert.AreEqual(NodeTimeSource.Inherited, starts["d1_bedtime"].Source, "no row, no clock: it keeps the start of the node before it");
            Assert.AreEqual(starts["d1_goodnight"].Hour, starts["d1_bedtime"].Hour, 1e-4f);

            // a clock gate in when: used when the task sets no time itself, the lowest lower bound; a script jump still wins; an upper bound is no start
            var synthetic = new StoryLibrary();
            synthetic.AddScript("day1.story",
                "task gated priority=story when hour >= 14.5 and hour < 20 and !x\n  wait 1\nend\n" +
                "task both priority=story when hour > 16\n  clock jump 9\nend\n" +
                "task upper priority=story when hour < 20\n  wait 1\nend\n");
            Assert.AreEqual(14.5f, StoryNodeTime.Resolve(synthetic, synthetic.Find("gated")).Hour, 1e-4f);
            Assert.AreEqual(NodeTimeSource.WhenGate, StoryNodeTime.Resolve(synthetic, synthetic.Find("gated")).Source);
            Assert.AreEqual(NodeTimeSource.Script, StoryNodeTime.Resolve(synthetic, synthetic.Find("both")).Source);
            Assert.AreEqual(9f, StoryNodeTime.Resolve(synthetic, synthetic.Find("both")).Hour, 1e-4f);
            Assert.AreNotEqual(NodeTimeSource.WhenGate, StoryNodeTime.Resolve(synthetic, synthetic.Find("upper")).Source);
        }
    }
}
