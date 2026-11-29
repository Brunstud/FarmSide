using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>Q2: when the study is sealed to the player's body, teleport landings and the eject point (pure logic).</summary>
    public class Q2StudyGateTests
    {
        [Test]
        public void Day1_IsSealedWholeDay()
        {
            Assert.IsTrue(StudyGate.IsSealed(1, false, false, false));
            Assert.IsTrue(StudyGate.IsSealed(0, false, false, false), "an unset day counts as Day 1");
            Assert.IsTrue(StudyGate.IsSealed(1, true, true, false), "the Day 2 night latches do not matter on Day 1");
        }

        [Test]
        public void Day2_IsSealedUntilTheKeyIsPicked()
        {
            Assert.IsTrue(StudyGate.IsSealed(2, false, false, false), "morning, afternoon, fireside, her leaving, key not yet found");
            Assert.IsFalse(StudyGate.IsSealed(2, true, false, false), "night: key picked up");
            Assert.IsFalse(StudyGate.IsSealed(2, false, true, false), "night: safe already opened (jumped / loaded)");
        }

        [Test]
        public void Day3On_NeverSealed()
        {
            Assert.IsFalse(StudyGate.IsSealed(3, false, false, false));
            Assert.IsFalse(StudyGate.IsSealed(5, false, false, false));
        }

        [Test]
        public void DebugUnlock_OpensEverything()
        {
            Assert.IsFalse(StudyGate.IsSealed(1, false, false, true));
            Assert.IsFalse(StudyGate.IsSealed(2, false, false, true));
        }

        [Test]
        public void Teleport_RefusedOnlyWhenSealedAndLandingInTheStudy()
        {
            Assert.IsTrue(StudyGate.TeleportBlocked(true, true, false), "feet point in the zone");
            Assert.IsTrue(StudyGate.TeleportBlocked(true, false, true), "only the head point in the zone");
            Assert.IsFalse(StudyGate.TeleportBlocked(true, false, false), "landing outside");
            Assert.IsFalse(StudyGate.TeleportBlocked(false, true, true), "study open");
        }

        [Test]
        public void Eject_OnlyWhenSealedAndHeadInside()
        {
            Assert.IsTrue(StudyGate.ShouldEject(true, true));
            Assert.IsFalse(StudyGate.ShouldEject(true, false));
            Assert.IsFalse(StudyGate.ShouldEject(false, true));
        }

        [Test]
        public void SafePoint_IsOneMetreOutsideTheDoor_OnTheSideAwayFromTheStudy()
        {
            var door = new Vector3(2f, 0.4f, 10f);
            var zoneCenter = new Vector3(2f, 1f, 12.5f);   // the study lies in +z of the door
            float sign = StudyGate.OutwardSign(door, zoneCenter, Vector3.forward);
            Assert.AreEqual(-1f, sign);
            var p = StudyGate.SafePoint(door, Vector3.forward, sign, 1f, 0f);
            Assert.AreEqual(2f, p.x, 1e-4f);
            Assert.AreEqual(9f, p.z, 1e-4f);
            Assert.AreEqual(0f, p.y, 1e-4f, "on the floor, not at the door's height");

            Assert.AreEqual(1f, StudyGate.OutwardSign(door, new Vector3(2f, 1f, 7f), Vector3.forward), "study in -z: outside is +z");
            Assert.AreEqual(1f, StudyGate.OutwardSign(door, new Vector3(0f, 1f, 10f), Vector3.right), "axis along x");
        }
    }
}
