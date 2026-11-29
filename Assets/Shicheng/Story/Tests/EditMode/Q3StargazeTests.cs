using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>Q3: stargazing lie-down / get-up rules and the sky subtitle switch.</summary>
    public class Q3StargazeTests : R2P1TestBase
    {
        [Test]
        public void SubtitleSpotFollowsTheStargazeAnchor()
        {
            Assert.AreEqual(SubtitleSpot.Sky, SubtitleSpotRules.Resolve(SubtitleMode.Auto, "stargaze", true));
            Assert.AreEqual(SubtitleSpot.Sky, SubtitleSpotRules.Resolve(SubtitleMode.Auto, "Stargaze", true));
            Assert.AreEqual(SubtitleSpot.Npc, SubtitleSpotRules.Resolve(SubtitleMode.Auto, null, true), "anchor skipped / not placed / released");
            Assert.AreEqual(SubtitleSpot.Npc, SubtitleSpotRules.Resolve(SubtitleMode.Auto, "lunch", true), "other anchors keep her subtitles");
            Assert.AreEqual(SubtitleSpot.Npc, SubtitleSpotRules.Resolve(SubtitleMode.Npc, "stargaze", true), "script override npc");
            Assert.AreEqual(SubtitleSpot.Sky, SubtitleSpotRules.Resolve(SubtitleMode.Sky, null, true), "script override sky");
            Assert.AreEqual(SubtitleSpot.Npc, SubtitleSpotRules.Resolve(SubtitleMode.Sky, "stargaze", false), "no camera: nowhere to put it");
            Assert.Greater(SubtitleSpotRules.Lift(0.1f, 0.3f, true), SubtitleSpotRules.Lift(0.1f, 0.3f, false), "steps aside for the inner voice");
        }

        [Test]
        public void SkyDirectionIsRaisedButNeverTheZenith()
        {
            var d = SubtitleSpotRules.SkyDirection(Vector3.forward, Vector3.up, 50f);
            Assert.AreEqual(50f, Vector3.Angle(new Vector3(d.x, 0f, d.z), d), 0.01f);
            Assert.Greater(d.z, 0f);
            // lying and looking straight up: the heading comes from the top of the head (which points back)
            var up = SubtitleSpotRules.SkyDirection(Vector3.up, Vector3.back, 50f);
            Assert.Greater(up.z, 0f);
            Assert.Less(Vector3.Angle(Vector3.up, SubtitleSpotRules.SkyDirection(Vector3.forward, Vector3.up, 90f)), 11f);
            Assert.Greater(Vector3.Angle(Vector3.up, SubtitleSpotRules.SkyDirection(Vector3.forward, Vector3.up, 90f)), 9f, "clamped at 80 degrees");
        }

        [Test]
        public void SubtitleCommandParsesAndBadValuesAreReported()
        {
            var lib = new StoryLibrary();
            lib.AddScript("q3.story", "task t\n  subtitle sky\n  subtitle npc\n  subtitle auto\nend\n");
            Assert.IsEmpty(lib.Issues.Select(i => i.ToString()).ToArray());
            var modes = lib.Tasks.Single().Steps.OfType<SubtitleStep>().Select(s => s.Mode).ToArray();
            CollectionAssert.AreEqual(new[] { SubtitleMode.Sky, SubtitleMode.Npc, SubtitleMode.Auto }, modes);

            var bad = new StoryLibrary();
            bad.AddScript("bad.story", "task t\n  subtitle moon\n  subtitle\nend\n");
            Assert.AreEqual(2, StoryValidator.Validate(bad).Count(i => i.Severity == StorySeverity.Error));
        }

        [Test]
        public void LieDownUsesTheSeatOnlyWhenOneIsPlaced()
        {
            Assert.IsTrue(PoseRules.UsesSeat(NpcPose.Lie, "stargazing_kuri", true));
            Assert.IsFalse(PoseRules.UsesSeat(NpcPose.Lie, "stargazing_kuri", false), "no placed Seat_Stargaze: plain pose");
            Assert.IsFalse(PoseRules.UsesSeat(NpcPose.Lie, null, true));
            Assert.IsFalse(PoseRules.UsesSeat(NpcPose.Stand, "stargazing_kuri", true));
            // a seat point left at y = 0 under a 1.26 m mound is taken at the floor height; a small offset is kept
            Assert.AreEqual(1.26f, PoseRules.SeatHeight(0f, 1.26f, PoseRules.MaxSeatHeightGap, out bool fixedUp), 1e-5f);
            Assert.IsTrue(fixedUp);
            Assert.AreEqual(0.45f, PoseRules.SeatHeight(0.45f, 0.1f, PoseRules.MaxSeatHeightGap, out bool kept), 1e-5f);
            Assert.IsFalse(kept);
        }

        [Test]
        public void GetUpHasItsOwnTimeoutAndThenStandsAtOnce()
        {
            Assert.AreEqual(20f, PoseRules.SettleLimit(NpcPose.Stand, false));
            Assert.AreEqual(45f, PoseRules.SettleLimit(NpcPose.Lie, true));
            Assert.AreEqual(8f, PoseRules.SettleLimit(NpcPose.Lie, false));
            Assert.IsTrue(PoseRules.ForceStandOnTimeout(NpcPose.Stand));
            Assert.IsFalse(PoseRules.ForceStandOnTimeout(NpcPose.Lie), "a slow lie-down is not cut");
        }

        [Test]
        public void StargazingLiesBeforeTheTalkAndStandsBeforeTheWalkHome()
        {
            var lib = LoadShipped();
            var stars = lib.Tasks.Single(t => t.Id == "d1_stars").Steps;
            int lie = stars.FindIndex(s => s is PoseStep p && p.Pose == NpcPose.Lie && p.PointId == "stargazing_kuri");
            int firstTalk = stars.FindIndex(s => s is WaitPlayerStep);
            int sleepy = stars.FindIndex(s => s is ThinkStep);
            int stand = stars.FindLastIndex(s => s is PoseStep p && p.Pose == NpcPose.Stand);
            Assert.GreaterOrEqual(lie, 0);
            Assert.Less(lie, firstTalk);
            Assert.Greater(stand, sleepy, "she gets up only after the inner voice");
            Assert.AreEqual(stars.Count, stars.Count(s => !(s is PoseStep p) || p.Pose != NpcPose.Stand || stars.IndexOf(s) == stand),
                "no other get-up inside the scene");
        }
    }
}
