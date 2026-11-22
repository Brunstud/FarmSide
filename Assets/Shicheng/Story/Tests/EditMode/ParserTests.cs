using System.Collections.Generic;
using System.IO;
using FarmSide.Story.Steps;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    public class ParserTests : StoryTestBase
    {
        static List<string> ErrorStrings(ParseResult r)
        {
            var list = new List<string>();
            foreach (var e in r.Errors) if (e.IsError) list.Add(e.ToString());
            return list;
        }

        [Test]
        public void ParsesTaskHeaderAndSteps()
        {
            var r = StoryParser.Parse(
                "# comment\n" +
                "var trust 10\n" +
                "task intro priority=reaction once cooldown=30\n" +
                "  when !intro_done and trust >= 5   # trailing comment\n" +
                "  goto bed_side\n" +
                "  say L1 nowait\n" +
                "  wait_player 3 timeout=20 else=L_nudge nudges=1\n" +
                "  wait_signal enter:field_* timeout=60 else=L_hurry\n" +
                "  hint \"go # to the kitchen\"\n" +
                "end\n", "a.story");

            Assert.IsEmpty(ErrorStrings(r));
            Assert.AreEqual(1, r.Tasks.Count);
            Assert.AreEqual(1, r.Vars.Count);
            Assert.AreEqual(StoryValue.From(10), r.Vars[0].Default);

            var t = r.Tasks[0];
            Assert.AreEqual("intro", t.Id);
            Assert.AreEqual(TaskPriority.Reaction, t.Priority);
            Assert.IsTrue(t.Once);
            Assert.AreEqual(30f, t.Cooldown);
            Assert.AreEqual("!intro_done and trust >= 5", t.When.Source);
            Assert.AreEqual(5, t.Steps.Count);

            Assert.AreEqual("bed_side", ((GotoStep)t.Steps[0]).PointId);
            Assert.AreEqual(5, t.Steps[0].Line);
            Assert.IsTrue(((SayStep)t.Steps[1]).NoWait);
            var wp = (WaitPlayerStep)t.Steps[2];
            Assert.AreEqual(3f, wp.Distance);
            Assert.AreEqual(20f, wp.Timeout);
            Assert.AreEqual("L_nudge", wp.ElseLine);
            Assert.AreEqual(1, wp.MaxNudges);
            Assert.AreEqual("enter:field_*", ((WaitSignalStep)t.Steps[3]).Pattern);
            Assert.AreEqual("hint:go # to the kitchen", ((EmitStep)t.Steps[4]).Signal, "'#' inside quotes is not a comment");
        }

        [Test]
        public void ErrorsCarryFileAndLine()
        {
            var r = StoryParser.Parse(
                "task t\n" +          // 1
                "  goto a\n" +        // 2
                "  dance wildly\n" +  // 3
                "  say\n" +           // 4
                "  wait soon\n" +     // 5
                "end\n", "x.story");  // 6

            var errors = ErrorStrings(r);
            Assert.AreEqual(3, errors.Count, string.Join("\n", errors));
            Assert.AreEqual("x.story:3 unknown command 'dance'", errors[0]);
            StringAssert.StartsWith("x.story:4 missing argument", errors[1]);
            StringAssert.StartsWith("x.story:5 bad seconds", errors[2]);
            Assert.AreEqual(1, r.Tasks[0].Steps.Count, "bad lines are dropped, good ones kept");
        }

        [Test]
        public void StructureErrors()
        {
            var r = StoryParser.Parse(
                "goto a\n" +                 // 1 outside task
                "task t\n" +                 // 2
                "  else\n" +                 // 3 else without if
                "  if trust >\n" +           // 4 bad condition
                "  say L1\n" +               // 5
                "  when a\n" +               // 6 when after steps
                "task u\n" +                 // 7 missing end for t
                "  if a\n" +                 // 8 if without end
                "end\n" +                    // 9 closes the if
                "", "s.story");              //   u is missing end

            var errors = ErrorStrings(r);
            CollectionAssert.Contains(errors, "s.story:1 'goto' outside a task (expected 'task <id>' or 'var <key> <value>')");
            CollectionAssert.Contains(errors, "s.story:3 'else' without 'if'");
            Assert.IsTrue(errors.Exists(e => e.StartsWith("s.story:4 bad condition")), string.Join("\n", errors));
            CollectionAssert.Contains(errors, "s.story:6 'when' must come before the first step of the task");
            CollectionAssert.Contains(errors, "s.story:7 task 't' (line 2) is missing 'end' before the next task");
            CollectionAssert.Contains(errors, "s.story:7 task 'u' is missing 'end'");
        }

        [Test]
        public void OptionErrors()
        {
            var r = StoryParser.Parse(
                "task t priority=urgent\n" +            // 1
                "  wait_player 2 else=L1\n" +           // 2 else without timeout
                "  say L1 later\n" +                    // 3
                "  follow maybe\n" +                    // 4
                "  approach kitchen 2\n" +              // 5
                "  goto a speed=2\n" +                  // 6
                "end\n", "o.story");
            var errors = ErrorStrings(r);
            Assert.AreEqual(6, errors.Count, string.Join("\n", errors));
            for (int line = 1; line <= 6; line++)
                Assert.IsTrue(errors.Exists(e => e.StartsWith($"o.story:{line} ")), $"no error on line {line}:\n" + string.Join("\n", errors));
        }

        [Test]
        public void DuplicateTaskIdsAcrossFiles()
        {
            var lib = new StoryLibrary();
            lib.AddScript("a.story", "task t\n  wait 1\nend\n");
            lib.AddScript("b.story", "\n\ntask t\n  wait 2\nend\n");
            Assert.AreEqual(1, lib.Tasks.Count);
            Assert.AreEqual(1, lib.Issues.Count);
            Assert.AreEqual("b.story:3 duplicate task id 't' (first defined at a.story:1)", lib.Issues[0].ToString());
        }

        [Test]
        public void ValidatorFindsUnknownIdsKeysAndCycles()
        {
            var lib = new StoryLibrary();
            lib.LoadLines("id,text\nL1,hello\n", "lines.csv");
            lib.AddScript("v.story",
                "task t once\n" +              // 1
                "  when !intro_done\n" +       // 2  intro_done is set below: no warning
                "  say L1\n" +                 // 3
                "  say L404\n" +               // 4  unknown line
                "  goto nowhere\n" +           // 5  unknown point
                "  call ghost\n" +             // 6  unknown task
                "  if mystery > 1\n" +         // 7  never-set key: warning
                "    call loop_a\n" +          // 8
                "  end\n" +
                "  set intro_done true\n" +
                "end\n" +
                "task loop_a priority=routine\n" +
                "  call loop_b\n" +            // 13
                "end\n" +
                "task loop_b priority=routine\n" +
                "  call loop_a\n" +            // 16 cycle
                "end\n");
            Assert.IsFalse(lib.HasErrors, string.Join("\n", lib.Issues));

            var issues = StoryValidator.Validate(lib, new HashSet<string> { "bed_side" });
            var errors = new List<string>();
            var warnings = new List<string>();
            foreach (var e in issues) (e.IsError ? errors : warnings).Add(e.ToString());

            CollectionAssert.Contains(errors, "v.story:4 unknown line id 'L404' (not in the line table)");
            CollectionAssert.Contains(errors, "v.story:5 unknown NPCPoint 'nowhere' (not found in the open scenes)");
            CollectionAssert.Contains(errors, "v.story:6 call to undefined task 'ghost'");
            Assert.IsTrue(errors.Exists(e => e.StartsWith("v.story:16 recursive call: loop_a -> loop_b -> loop_a")), string.Join("\n", errors));
            Assert.AreEqual(4, errors.Count, string.Join("\n", errors));
            Assert.IsTrue(warnings.Exists(w => w.StartsWith("v.story:7 blackboard key 'mystery'")), string.Join("\n", warnings));
            Assert.IsFalse(warnings.Exists(w => w.Contains("'intro_done'")));
        }

        /// <summary>P1-a patch: the test lines (L_p1_*, L_csv_demo) live in Fixtures/test_lines.csv, not in the shipped lines.csv.</summary>
        [Test]
        public void FixtureTestScriptValidatesAgainstFixtureLines()
        {
            string fixtures = Path.Combine(Application.dataPath, "Shicheng/Story/Tests/EditMode/Fixtures");
            var lib = new StoryLibrary();
            lib.LoadLines(File.ReadAllText(Path.Combine(fixtures, "test_lines.csv")), "test_lines.csv");
            string fixture = Path.Combine(fixtures, "test_p1.story");
            lib.AddScript("test_p1.story", File.ReadAllText(fixture));

            var issues = StoryValidator.Validate(lib);
            Assert.IsEmpty(issues, string.Join("\n", issues));
            Assert.IsNotNull(lib.Find("test_p1"));
            Assert.IsTrue(lib.Lines.TryGet("L_csv_demo", out var demo));
            StringAssert.Contains("\"引号\"", demo.Text);
            StringAssert.Contains("\n", demo.Text);
        }
    }
}
