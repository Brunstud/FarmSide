using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>Debug-lite: Director.InterruptRoutine and Director.Suspended (panel interrupt / Follow Mode).</summary>
    public class DebugLiteTests : StoryTestBase
    {
        const string Script =
            "task r priority=routine\n" +
            "  goto field_a\n" +
            "  act till 100\n" +
            "end\n" +
            "task s priority=story once\n" +
            "  say S1\n" +
            "end\n";

        static Director Make(FakeActor actor, bool withRoutine)
        {
            var lib = Load(Script);
            var d = new Director(lib, new Blackboard(), actor);
            d.AutoRunStory = false;   // the test story task has no trigger: without this the first Tick would start it
            if (withRoutine)
            {
                var r = lib.Find("r");
                d.RoutineProvider = () => r;
            }
            return d;
        }

        static void TickAt(Director d, FakeActor a, double t)
        {
            a.Now = t;
            d.Tick();
        }

        [Test]
        public void InterruptRoutineStopsTheActivityAndFreesTheBody()
        {
            var actor = new FakeActor();
            var d = Make(actor, true);
            TickAt(d, actor, 0);
            Assert.IsTrue(d.Routine.IsActive);
            Assert.AreEqual(Layer.Routine, d.ActiveLayer);

            Assert.IsTrue(d.InterruptRoutine());
            Assert.IsFalse(d.Routine.IsActive);
            Assert.AreEqual(Layer.None, d.ActiveLayer);
            Assert.IsFalse(d.InterruptRoutine(), "nothing left to interrupt");
        }

        [Test]
        public void InterruptRoutineLeavesAStoryAlone()
        {
            var actor = new FakeActor();
            var d = Make(actor, true);
            TickAt(d, actor, 0);
            Assert.IsTrue(d.StartTaskById("s"));
            TickAt(d, actor, 0.1);
            Assert.IsTrue(d.Story.IsActive);

            d.InterruptRoutine();
            Assert.IsFalse(d.Routine.IsActive);
            Assert.IsTrue(d.Story.IsActive, "the story keeps running");
        }

        [Test]
        public void SuspendedDirectorStartsNothing()
        {
            var actor = new FakeActor();
            var d = Make(actor, true);
            d.Suspended = true;
            TickAt(d, actor, 0);
            TickAt(d, actor, 1);
            Assert.IsFalse(d.Routine.IsActive);
            Assert.AreEqual(Layer.None, d.ActiveLayer);

            d.Suspended = false;
            TickAt(d, actor, 2);
            Assert.IsTrue(d.Routine.IsActive, "the routine returns when the suspension ends");
        }
    }
}
