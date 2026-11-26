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
        public void RequestCancellationPreservesOtherRequestAndOriginalRange()
        {
            var a = new GameObject("A");
            var b = new GameObject("B");
            try
            {
                float range = door.range;
                var first = new NpcDoorOpener();
                var second = new NpcDoorOpener();
                Assert.IsTrue(first.Request(door,a.transform));
                first.Request(door,a.transform);
                second.Request(door,b.transform);
                Assert.AreEqual(2,door.RequestCount);
                first.ReleaseAll();
                Assert.AreEqual(1,door.RequestCount);
                second.ReleaseAll();
                Assert.AreEqual(0,door.RequestCount);
                Assert.AreEqual(range,door.range);
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }

        [Test]
        public void HalfOpenLeafAndDeniedPermissionDoNotGrantClearance()
        {
            door.doorLeaf.localRotation=Quaternion.AngleAxis(55,Vector3.up);
            Assert.IsFalse(door.StableForPassage);
            door.doorLeaf.localRotation=Quaternion.AngleAxis(90,Vector3.up);
            Assert.IsTrue(door.StableForPassage);
            door.allowNpcOpening=false;
            Assert.IsFalse(door.StableForPassage);
            Assert.IsFalse(door.RequestOpen(root.transform));
        }

        [Test]
        public void PathCrossingSecretDoorAfterSeveralCornersIsRejected()
        {
            Vector3[] path = { new Vector3(5,0,-1), new Vector3(6.6f,0,-1), new Vector3(6.6f,0,1) };
            Assert.IsTrue(NpcRoutePolicy.SecretCrossing(Vector3.left,path,path.Length));
            Assert.IsFalse(NpcRoutePolicy.SecretCrossing(Vector3.left,path,2));
        }

        [Test]
        public void BlockedCapsuleAndHeadroomAreIndependentOfDoorAngle()
        {
            var npc = new GameObject("NPC");
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var body=npc.AddComponent<CapsuleCollider>();
                body.center=Vector3.up*0.85f; body.radius=0.15f; body.height=1.7f;
                npc.transform.position=Vector3.right*10;
                var probe=new NpcBodyClearance();
                obstacle.transform.position=npc.transform.position+Vector3.up*1.65f+Vector3.forward*0.55f;
                obstacle.transform.localScale=new Vector3(1,0.1f,0.1f);
                Physics.SyncTransforms();
                Assert.IsFalse(probe.Clear(body,npc.transform.position,npc.transform.position+Vector3.forward,0.04f));
                obstacle.GetComponent<Collider>().isTrigger=true;
                Assert.IsTrue(probe.Clear(body,npc.transform.position,npc.transform.position+Vector3.forward,0.04f));
            }
            finally { Object.DestroyImmediate(npc); Object.DestroyImmediate(obstacle); }
        }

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
