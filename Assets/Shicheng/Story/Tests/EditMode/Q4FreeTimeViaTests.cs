using System.Linq;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>Q4: free_time via=: the waypoint is walked past, then the real spot (pure logic).</summary>
    public class Q4FreeTimeViaTests : StoryTestBase
    {
        [Test]
        public void ViaIsVisitedFirst_ThenTheSpotWithoutAStop()
        {
            var lib = Load("task t once\n  free_time blk from=14.5 to=17.5 at=sheep_pen via=farm_junction act=tend_sheep\nend\n");
            var a = new FakeActor { StatusAfterMoveCommand = MoveStatus.Moving };
            var r = StartTask(lib, "t", a, new Blackboard());
            TickAt(r, a, 0);
            Assert.AreEqual("goto farm_junction", a.Log.First(e => e.StartsWith("goto ")), "via first");
            CollectionAssert.DoesNotContain(a.Log, "goto sheep_pen");
            a.PointDistance["farm_junction"] = 5f;
            TickAt(r, a, 1);
            CollectionAssert.DoesNotContain(a.Log, "goto sheep_pen", "still on the way");
            a.PointDistance["farm_junction"] = 1.2f;
            int stops = a.Log.Count(e => e == "stop");
            TickAt(r, a, 2);
            CollectionAssert.Contains(a.Log, "goto sheep_pen", "switched at once when near the via point");
            Assert.AreEqual(stops, a.Log.Count(e => e == "stop"), "no stop at the waypoint");
        }
    }
}
