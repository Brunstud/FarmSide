using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>P3: pure rules of the door approach (when door_in is inserted, the accept radius, the stuck fallback).</summary>
    public class P3DoorApproachTests
    {
        [TestCase(1f)]
        [TestCase(-1f)]
        public void ApertureRequiresOppositeSidesAndMatchingFloor(float sign)
        {
            Vector3 start = Vector3.forward * sign;
            Vector3[] path = { Vector3.zero, -start };
            Assert.IsTrue(NpcDoorMath.Crossing(start,path,2,Vector3.zero,Vector3.forward,0.6f,0.3f,out float d,out int side));
            Assert.AreEqual(1f,d,0.001f);
            Assert.AreEqual((int)sign,side);
            path[1]=start;
            Assert.IsFalse(NpcDoorMath.Crossing(start,path,2,Vector3.zero,Vector3.forward,0.6f,0.3f,out _,out _));
            foreach(var offset in new[]{Vector3.up*2.8f,Vector3.right*0.7f})
                Assert.IsFalse(NpcDoorMath.Crossing(start+offset,new[]{-start+offset},1,Vector3.zero,Vector3.forward,0.6f,0.3f,out _,out _));
        }

        [Test]
        public void DoorApproach_InsertRule_AcceptRadius_AndStuckFallback()
        {
            // The door is at z = -6; the waypoint (door_in) lies 1 m inside it (+Z); outside is -Z.
            var door = new Vector3(0f, 0f, -6f);
            var doorIn = new Vector3(0f, 0f, -5f);
            var taskBoardSide = new Vector3(-1.5f, 0f, -5.1f);   // inside, 1.5 m from door_in, shallow angle to the door
            var outside = new Vector3(0f, 0f, -8.5f);
            var deepInside = new Vector3(0f, 0f, 2f);

            // Leaving: inside -> outside inserts the waypoint.
            Assert.IsTrue(DoorApproachMath.ShouldInsert(taskBoardSide, outside, door, doorIn, false));
            // Entering is off by default and on with applyWhenEntering; staying on one side never inserts.
            Assert.IsFalse(DoorApproachMath.ShouldInsert(outside, deepInside, door, doorIn, false));
            Assert.IsTrue(DoorApproachMath.ShouldInsert(outside, deepInside, door, doorIn, true));
            Assert.IsFalse(DoorApproachMath.ShouldInsert(taskBoardSide, deepInside, door, doorIn, true));
            // Already within 1.2 m of the waypoint: no detour (she would not even start walking that close).
            Assert.IsFalse(DoorApproachMath.ShouldInsert(new Vector3(0.3f, 0f, -5.2f), outside, door, doorIn, false));
            // A waypoint on top of the door has no side: never inserted.
            Assert.IsFalse(DoorApproachMath.ShouldInsert(taskBoardSide, outside, door, door + new Vector3(0.1f, 0f, 0f), false));

            // Accept radius 0.7 m, flat (height ignored).
            Assert.IsTrue(DoorApproachMath.Reached(new Vector3(0.7f, 3f, -5f), doorIn));
            Assert.IsFalse(DoorApproachMath.Reached(new Vector3(0.71f, 0f, -5f), doorIn));

            // Stuck fallback: near the door, wants to walk, moved < 0.1 m for 2 s.
            var watch = new DoorStuckWatch();
            var spot = new Vector3(0.4f, 0f, -5.5f);
            Assert.IsFalse(watch.Update(spot, true, true, 10f));
            Assert.IsFalse(watch.Update(spot, true, true, 11.9f));
            Assert.IsTrue(watch.Update(spot + new Vector3(0.05f, 0f, 0f), true, true, 12.0f));
            // Moving 0.1 m or more restarts the 2 s; leaving the door area or standing on purpose clears it.
            watch.Reset();
            Assert.IsFalse(watch.Update(spot, true, true, 20f));
            Assert.IsFalse(watch.Update(spot + new Vector3(0.2f, 0f, 0f), true, true, 21.5f));
            Assert.IsFalse(watch.Update(spot + new Vector3(0.2f, 0f, 0f), true, true, 23.4f));
            Assert.IsTrue(watch.Update(spot + new Vector3(0.2f, 0f, 0f), true, true, 23.5f));
            Assert.IsFalse(watch.Update(spot, false, true, 30f), "not near a door");
            Assert.IsFalse(watch.Update(spot, true, false, 33f), "no intention to walk");
            Assert.IsFalse(watch.Update(spot, true, true, 34f));
            Assert.IsFalse(watch.Update(spot, true, true, 35.9f));
            Assert.IsTrue(watch.Update(spot, true, true, 36f));
        }
    }
}
