using System;
using System.Collections.Generic;
using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// V0.5 pure-logic tests for lead tolerance hysteresis (6.5 m / 3.5 m), doorway clearance before waiting,
    /// personal-space catch-up stop (>= 1.5 m, outside talk distance), and walk chatter first-line timing (~1 s) &amp;
    /// short-route suppression (&lt; 6 s).
    /// </summary>
    public class V05LeadDoorTests : StoryTestBase
    {
        sealed class Rig
        {
            public FakeActor Actor;
            public Blackboard Board;
            public TaskRunner Runner;
        }

        Rig MakeRig(string taskBody, Action<FakeActor> configure = null)
        {
            LeadStep.Random = new Random(17);
            var lib = Load(
                "line L_wait \"Over here!\"\n" +
                "line L_back \"There you are!\"\n" +
                "line L_walk_1 \"First chat line.\"\n" +
                "line L_walk_2 \"Second chat line.\"\n" +
                "line L_walk_3 \"Third chat line.\"\n" +
                "task t\n" + taskBody + "\n  set done true\nend\n");
            var actor = new FakeActor
            {
                StatusAfterMoveCommand = MoveStatus.Moving,
                PathDistance = 2f,
                PlayerDistance = 2f,
                LineDuration = 1.5,
                EstimatedLeadSeconds = 20f,
            };
            configure?.Invoke(actor);
            var rig = new Rig
            {
                Actor = actor,
                Board = new Blackboard(),
            };
            rig.Runner = StartTask(lib, "t", rig.Actor, rig.Board);
            TickAt(rig.Runner, rig.Actor, 0);
            return rig;
        }

        [Test]
        public void LeadHysteresis_WaitsAbove6_5_ResumesInside3_5_NoJitterInBand()
        {
            var r = MakeRig("  lead sheep_pen else=L_wait");
            Assert.AreEqual(6.5f, LeadStep.DefaultWait, 1e-4f);
            Assert.AreEqual(3.5f, LeadStep.DefaultNear, 1e-4f);

            // Up to 6.5 m: keeps advancing without waiting or turning back.
            r.Actor.PathDistance = 6.4f;
            TickAt(r.Runner, r.Actor, 1);
            Assert.AreEqual(LeadStep.Phase.Advance, LeadStep.PhaseOf(r.Runner.CurrentContext));

            // Beyond 6.5 m: stops and waits.
            r.Actor.PathDistance = 6.6f;
            TickAt(r.Runner, r.Actor, 2);
            Assert.AreEqual(LeadStep.Phase.Wait, LeadStep.PhaseOf(r.Runner.CurrentContext));

            // Moving between 3.6 m and 6.4 m stays in Wait (hysteresis prevents push-pull oscillation).
            for (int i = 0; i < 6; i++)
            {
                r.Actor.PathDistance = i % 2 == 0 ? 3.6f : 6.4f;
                TickAt(r.Runner, r.Actor, 3 + i);
                Assert.AreEqual(LeadStep.Phase.Wait, LeadStep.PhaseOf(r.Runner.CurrentContext));
            }

            // Coming within 3.5 m resumes advancing.
            r.Actor.PathDistance = 3.5f;
            TickAt(r.Runner, r.Actor, 10);
            Assert.AreEqual(LeadStep.Phase.Advance, LeadStep.PhaseOf(r.Runner.CurrentContext));
        }

        [Test]
        public void LeadHysteresis_UsesConfigurableTuningValues()
        {
            var r = MakeRig("  lead sheep_pen else=L_wait", a =>
            {
                a.LeadWait = 7.0f;
                a.LeadResume = 3.2f;
            });

            r.Actor.PathDistance = 6.9f;
            TickAt(r.Runner, r.Actor, 1);
            Assert.AreEqual(LeadStep.Phase.Advance, LeadStep.PhaseOf(r.Runner.CurrentContext));

            r.Actor.PathDistance = 7.1f;
            TickAt(r.Runner, r.Actor, 2);
            Assert.AreEqual(LeadStep.Phase.Wait, LeadStep.PhaseOf(r.Runner.CurrentContext));

            r.Actor.PathDistance = 3.4f;
            TickAt(r.Runner, r.Actor, 3);
            Assert.AreEqual(LeadStep.Phase.Wait, LeadStep.PhaseOf(r.Runner.CurrentContext));

            r.Actor.PathDistance = 3.2f;
            TickAt(r.Runner, r.Actor, 4);
            Assert.AreEqual(LeadStep.Phase.Advance, LeadStep.PhaseOf(r.Runner.CurrentContext));
        }

        [Test]
        public void LeadDoesNotStopInsideDoorway_WaitsOnlyAfterBodyClears()
        {
            var r = MakeRig("  lead sheep_pen else=L_wait", a => a.InDoorway = true);

            // Player lags far behind while she is still inside the doorway: she keeps walking through.
            r.Actor.PathDistance = 8.0f;
            TickAt(r.Runner, r.Actor, 1);
            Assert.AreEqual(LeadStep.Phase.Advance, LeadStep.PhaseOf(r.Runner.CurrentContext));

            // Body clears the doorway completely: now she stops and waits for the player.
            r.Actor.InDoorway = false;
            TickAt(r.Runner, r.Actor, 2);
            Assert.AreEqual(LeadStep.Phase.Wait, LeadStep.PhaseOf(r.Runner.CurrentContext));
        }

        [Test]
        public void LeadCatchUp_StopsOutsidePersonalSpaceAndTalkDistance_NeverPushes()
        {
            var r = MakeRig("  lead sheep_pen else=L_wait catchup=L_back", a =>
            {
                a.Talk = 2.6f;
                a.LeadMinSpace = 1.5f;
            });

            // Within wait distance: slight player detour does not trigger catch-up.
            r.Actor.PathDistance = 5.0f;
            r.Actor.PlayerToTarget = 20f;
            TickAt(r.Runner, r.Actor, 1);
            r.Actor.PlayerToTarget = 23f;
            TickAt(r.Runner, r.Actor, 5);
            Assert.AreEqual(LeadStep.Phase.Advance, LeadStep.PhaseOf(r.Runner.CurrentContext));

            // Far behind (> back): starts catch-up with stop distance > talk distance and >= 1.5 m.
            r.Actor.PathDistance = 13f;
            r.Actor.PlayerDistance = 13f;
            TickAt(r.Runner, r.Actor, 6);
            Assert.AreEqual(LeadStep.Phase.CatchUp, LeadStep.PhaseOf(r.Runner.CurrentContext));
            float expectedStop = LeadStep.EffectiveCatchUpStop(r.Actor);
            Assert.GreaterOrEqual(expectedStop, 2.85f);
            Assert.GreaterOrEqual(expectedStop, 1.5f);

            // Player walks into safe gap while she is still Moving: she stops immediately instead of pushing.
            r.Actor.PlayerDistance = expectedStop;
            r.Actor.PathDistance = expectedStop;
            TickAt(r.Runner, r.Actor, 7);
            Assert.AreEqual(LeadStep.Phase.CatchUpTalk, LeadStep.PhaseOf(r.Runner.CurrentContext));
            Assert.AreEqual(MoveStatus.Idle, r.Actor.MoveStatus);
        }

        [Test]
        public void WalkChatter_FirstLineWithinOneSecond_ThenConfigurableInterval_NoRepeats()
        {
            var r = MakeRig("  lead stargazing_kuri chat=L_walk_", a =>
            {
                a.LeadChatFirst = 0.8f;
                a.LeadChatMin = 8f;
                a.LeadChatMax = 12f;
                a.EstimatedLeadSeconds = 35f;
            });

            var said = new List<(double t, string id)>();
            for (double t = 0.2; t <= 45; t += 0.2)
            {
                int before = r.Actor.Log.Count;
                TickAt(r.Runner, r.Actor, t);
                foreach (var entry in r.Actor.Log.Skip(before))
                    if (entry.StartsWith("say ")) said.Add((t, entry.Substring(4)));
            }

            Assert.AreEqual(3, said.Count, "all 3 unique pool lines spoken, then quiet");
            Assert.LessOrEqual(said[0].t, 1.0, "first line spoken within ~1 s of lead start");
            Assert.GreaterOrEqual(said[0].t, 0.75);
            Assert.AreEqual(3, said.Select(x => x.id).Distinct().Count(), "no duplicates before pool exhaustion");
            for (int i = 1; i < said.Count; i++)
                Assert.That(said[i].t - said[i - 1].t, Is.InRange(7.8, 12.4), "subsequent intervals stay in 8-12 s");
        }

        [Test]
        public void WalkChatter_SkippedOnShortRoutesUnderSixSeconds()
        {
            var r = MakeRig("  lead living_room chat=L_walk_", a =>
            {
                a.EstimatedLeadSeconds = 4.5f;   // < 6 s short route
            });

            for (double t = 0.5; t <= 15; t += 0.5)
                TickAt(r.Runner, r.Actor, t);

            Assert.AreEqual(0, r.Actor.Log.Count(e => e.StartsWith("say L_walk_")));
        }

        [Test]
        public void WalkChatter_ChainedViaLegs_SpeaksEarlyOnceAndRespectsIntervalAcrossLegs()
        {
            var r = MakeRig(
                "  lead house_rear_right via chat=L_walk_\n" +
                "  lead house_rear_left via chat=L_walk_\n" +
                "  lead stargazing_kuri chat=L_walk_",
                a =>
                {
                    a.EstimatedLeadSeconds = 30f;
                    a.PointDistance["house_rear_right"] = 10f;
                    a.PointDistance["house_rear_left"] = 10f;
                });

            // Leg 1 speaks first line within ~1 s.
            TickAt(r.Runner, r.Actor, 1.0);
            Assert.AreEqual(1, r.Actor.Log.Count(e => e.StartsWith("say L_walk_")));

            // Pass leg 1 at t = 4.0 -> leg 2 must NOT immediately speak a second line at t = 5.0.
            r.Actor.PointDistance["house_rear_right"] = 1.0f;
            TickAt(r.Runner, r.Actor, 4.0);
            TickAt(r.Runner, r.Actor, 5.5);
            Assert.AreEqual(1, r.Actor.Log.Count(e => e.StartsWith("say L_walk_")), "no back-to-back chatter on via leg switch");

            // After 8-12 s interval elapses (by t = 14 s), leg 2 speaks a different line.
            for (double t = 6.0; t <= 14.0; t += 0.5)
                TickAt(r.Runner, r.Actor, t);
            var lines = r.Actor.Log.Where(e => e.StartsWith("say L_walk_")).ToList();
            Assert.AreEqual(2, lines.Count);
            Assert.AreNotEqual(lines[0], lines[1]);
        }
    }
}
