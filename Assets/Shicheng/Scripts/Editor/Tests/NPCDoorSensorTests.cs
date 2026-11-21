using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>C: NPCDoorSensor opening direction and the chase-mode pause (EditMode, no frames needed).</summary>
    public class NPCDoorSensorTests
    {
        GameObject root;
        NPCDoorSensor door;

        [SetUp]
        public void Build()
        {
            // Frame at the origin; leaf pivot on the hinge at x = 0, the panel extends along +x (0.9 m wide), closed in the XY plane.
            root = new GameObject("Door");
            var leaf = new GameObject("Leaf").transform;
            leaf.SetParent(root.transform, false);
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.transform.SetParent(leaf, false);
            panel.transform.localPosition = new Vector3(0.45f, 1f, 0f);
            panel.transform.localScale = new Vector3(0.9f, 2f, 0.05f);
            door = root.AddComponent<NPCDoorSensor>();
            door.doorLeaf = leaf;
            door.openAngle = 90f;
            door.Prepare();
        }

        [TearDown]
        public void Clean()
        {
            NPCDoorSensor.ChaseMode = false;
            Object.DestroyImmediate(root);
        }

        static Vector3 SwungCenter(float angle) => Quaternion.AngleAxis(angle, Vector3.up) * new Vector3(0.45f, 1f, 0f);

        [Test]
        public void OpensAwayFromTheSideSheComesFrom()
        {
            foreach (var npc in new[] { new Vector3(0.45f, 0f, 1f), new Vector3(0.45f, 0f, -1f) })
            {
                float angle = door.AwayAngle(npc);
                Assert.AreEqual(90f, Mathf.Abs(angle), 1e-3f);
                Vector3 c = SwungCenter(angle);
                Assert.Less(Mathf.Sign(c.z) * Mathf.Sign(npc.z), 0f, $"NPC at z={npc.z}: the leaf must swing to the other side");
            }
            Assert.AreEqual(new Vector3(0.45f, 1f, 0f).x, door.Center.x, 1e-3f, "measured from the closed leaf's centre");
        }

        [Test]
        public void ChaseModePausesInFrontOfAClosedDoorOnly()
        {
            var doors = new[] { door };
            var front = new Vector3(0.45f, 0f, 1f);
            Assert.IsFalse(NPCDoorSensor.ShouldWait(front, Vector3.back, doors, out _), "normal mode: never pause");

            NPCDoorSensor.ChaseMode = true;
            Assert.IsTrue(NPCDoorSensor.ShouldWait(front, Vector3.back, doors, out var which));
            Assert.AreSame(door, which);
            Assert.IsFalse(NPCDoorSensor.ShouldWait(front, Vector3.forward, doors, out _), "walking away from the door");
            Assert.IsFalse(NPCDoorSensor.ShouldWait(new Vector3(0.45f, 0f, 3f), Vector3.back, doors, out _), "out of range");
            Assert.AreEqual(NPCDoorSensor.DoorState.Closed, door.State);
        }
    }
}
