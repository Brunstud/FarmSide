using System.IO;
using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// O2: the outfit commands in the shipped scripts follow the O1 stage table, the Day 1 change happens before the walk to the
    /// graves, the afternoon rest asks for the sleepwear only once she has arrived, and the Sora lines are wired in.
    /// </summary>
    public class O2OutfitWiringTests : StoryTestBase
    {
        const string DataFolder = "Assets/Shicheng/Story/Data";   // relative to the project root

        static StoryLibrary LoadAll()
        {
            var lib = new StoryLibrary();
            foreach (var file in Directory.GetFiles(Path.Combine(DataFolder, "Scripts"), "*.story").OrderBy(f => f))
                lib.AddScript(Path.GetFileName(file), File.ReadAllText(file));
            lib.AddScript("reactions.story", File.ReadAllText(Path.Combine(DataFolder, "reactions.story")));
            lib.LoadLines(File.ReadAllText(Path.Combine(DataFolder, "lines.csv")), "lines.csv");
            return lib;
        }

        [Test]
        public void ScriptOutfitCommandsMatchTheStageTable()
        {
            var lib = LoadAll();
            var table = new NpcOutfitSchedule();

            // Every outfit request in every script (the Day 3+ routine, reactions and the endings never change clothes).
            var requests = lib.Tasks
                .SelectMany(t => t.Steps.Select(s => (task: t.Id, key: s is OutfitStep o ? o.Key : s is FreeTimeStep f ? f.OutfitKey : null)))
                .Where(r => r.key != null).ToList();
            CollectionAssert.AreEqual(new[] { ("d1_graves", OutfitKeys.Stargazing), ("d2_afternoon", OutfitKeys.Sleepwear) }, requests);

            var board = new Blackboard();
            board.Set("day", 1);
            board.Set("d1.tea_done", true);
            Assert.AreEqual(OutfitKeys.Stargazing, table.KeyFor(board, true), "Day 1 after the tea");
            board.Set("day", 2);
            board.Set("d2.lunch_done", true);
            Assert.AreEqual(OutfitKeys.Sleepwear, table.KeyFor(board, true), "Day 2 afternoon rest");

            // Sleep (black screen) is covered by the table, not by script commands: Day 2 morning kitchen, Day 3 morning work clothes.
            Assert.AreEqual(OutfitKeys.Kitchen, table.KeyForMorning(2));
            Assert.AreEqual(OutfitKeys.Work, table.KeyForMorning(3));
            Assert.AreEqual(OutfitKeys.Work, table.KeyForMorning(9), "Day 3 on: no daily change");
        }

        [Test]
        public void Day1ChangesBeforeTheWalkToTheGraves()
        {
            var task = LoadAll().Find("d1_graves");
            int say = task.Steps.FindIndex(s => s is SayStep x && x.LineId == "L_d1_change");
            int go = task.Steps.FindIndex(s => s is GotoStep g && g.PointId == "study_room");
            int outfit = task.Steps.FindIndex(s => s is OutfitStep o && o.Key == OutfitKeys.Stargazing);
            int lead = task.Steps.FindIndex(s => s is LeadStep l && l.PointId == "cemetery");
            Assert.That(new[] { say, go, outfit, lead }, Is.Ordered.And.All.GreaterThanOrEqualTo(0), "say, goto study_room, outfit stargazing, lead cemetery");
            Assert.That(task.Steps.FindIndex(s => s is ApproachStep), Is.InRange(outfit, lead), "she walks back to the player before leading");
            Assert.That(task.Steps.Take(lead).Count(s => s is Steps.WaitStep), Is.EqualTo(0), "no waiting / nudging while she is away");
        }

        [Test]
        public void SoraLinesComeBetweenFamilyAndAloneAndTheSunshineLineStays()
        {
            var lib = LoadAll();
            var say = lib.Find("d1_graves").Steps.OfType<SayStep>().Select(s => s.LineId).ToList();
            CollectionAssert.AreEqual(
                new[] { "L_d1_graves_family", "L_d1_graves_flowers", "L_d1_graves_sora", "L_d1_graves_alone", "L_d1_graves_tonight", "L_d1_graves_today" },
                say.Where(id => id.StartsWith("L_d1_graves_")).ToList());
            CollectionAssert.Contains(lib.Find("d1_graves").Steps.OfType<LookStep>().Select(s => s.Target), "obj:grave_sora_focus");
            Assert.IsTrue(lib.Lines.Contains("L_d1_change") && lib.Lines.Contains("L_d1_graves_flowers"));
            foreach (var id in new[] { "L_d1_change", "L_d1_graves_flowers" })
            {
                Assert.IsTrue(lib.Lines.TryGet(id, out var line));
                Assert.IsTrue(string.IsNullOrEmpty(line.Audio), id + ": no audio until the English is reviewed");
            }
            Assert.IsTrue(lib.Vars.Any(v => v.Key == "use_grave_flowers_line" && v.Default.AsBool), "the switch exists and is on");
        }

        const string Rest =
            "var how \"none\"\n" +
            "task t once\n" +
            "  free_time blk from=14 to=18 at=study_room act=rest pose=sit outfit=sleepwear on_contact=found\n" +
            "end\n" +
            "task found priority=routine\n" +
            "  set how \"contact\"\n" +
            "end\n";

        static (TaskRunner runner, FakeActor actor, Blackboard board) StartRest(MoveStatus status, bool swaps = true)
        {
            var lib = Load(Rest);
            var board = new Blackboard();
            lib.ApplyDefaults(board);
            var actor = new FakeActor { StatusAfterMoveCommand = status, OutfitSwaps = swaps };
            var runner = new TaskRunner(lib, board, actor);
            runner.Start(lib.Find("t"));
            return (runner, actor, board);
        }

        [Test]
        public void RestAsksForTheSleepwearOnceSheHasArrivedAndNeverBlocks()
        {
            var (runner, actor, _) = StartRest(MoveStatus.Arrived);
            TickAt(runner, actor, 0.1);
            TickAt(runner, actor, 0.2);
            Assert.AreEqual(1, actor.Count("outfit sleepwear"));
            Assert.AreEqual(OutfitKeys.Sleepwear, actor.Outfit);
            Assert.IsTrue(runner.IsActive, "the rest goes on: the request does not hold the block");

            // The player can see her through the whole rest: still pending, the block carries on and nothing is warned.
            var (runner2, actor2, _) = StartRest(MoveStatus.Arrived, swaps: false);
            TickAt(runner2, actor2, 0.1);
            TickAt(runner2, actor2, 5);
            Assert.IsTrue(actor2.OutfitPending);
            Assert.IsTrue(runner2.IsActive);
            Assert.AreEqual(OutfitKeys.Work, actor2.Outfit);
        }

        [Test]
        public void ContactBeforeSheIsInTheStudyChangesNothing()
        {
            var (runner, actor, board) = StartRest(MoveStatus.Moving);
            TickAt(runner, actor, 0.1);
            board.SetSystem(FreeTime.RequestKey, StoryValue.From(FreeTime.RequestContact));
            TickAt(runner, actor, 0.2);
            TickAt(runner, actor, 0.3);
            Assert.AreEqual("contact", board.GetString("how"));
            Assert.AreEqual(0, actor.Count("outfit sleepwear"));
            Assert.AreEqual(OutfitKeys.Work, actor.Outfit);
        }

        [Test]
        public void FreeTimeOutfitKeyIsValidatedByTheParser()
        {
            var lib = new StoryLibrary();
            lib.AddScript("bad.story", "task t once\n  free_time blk from=14 to=18 at=p act=a outfit=armor\nend\n");
            Assert.IsTrue(lib.Issues.Any(i => i.IsError && i.ToString().Contains("armor")));
        }
    }
}
