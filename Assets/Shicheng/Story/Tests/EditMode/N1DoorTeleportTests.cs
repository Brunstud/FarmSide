using System.IO;
using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Story.Tests
{
    /// <summary>
    /// N1: pure logic only. Pre-open distance, the path distance to a door, the start gate (never longer than 1 s), the warp
    /// whitelist and the "reason=" option of the warp command (including the shipped scripts).
    /// </summary>
    public class N1DoorTeleportTests : StoryTestBase
    {
        // ------------------------------------------------------------------ pre-open distance

        [Test]
        public void PreOpenDistance_WalkingIsTheTuningMinimum_RunningNeedsMore()
        {
            Assert.AreEqual(2.0f, NpcDoorMath.PreOpenDistance(1.2f, 0.7f, 2.0f), 1e-4f, "1.2 x 0.8 + 0.5 = 1.46 < 2.0");
            Assert.AreEqual(3.2f * 0.8f + 0.5f, NpcDoorMath.PreOpenDistance(3.2f, 0.7f, 2.0f), 1e-4f, "running: speed x (open + scan) + margin");
            Assert.AreEqual(2.0f, NpcDoorMath.PreOpenDistance(-1f, -1f, 2.0f), 1e-4f, "bad input never goes below the minimum");
        }

        // ------------------------------------------------------------------ path distance to a door

        [Test]
        public void PathDistanceTo_DoorAheadOnTheWay_GivesDistanceAlongThePath()
        {
            var corners = new[] { new Vector3(0f, 0f, 6f) };
            var door = new Vector3(0.3f, 0f, 1.5f);
            Assert.IsTrue(NpcDoorMath.PathDistanceTo(Vector3.zero, corners, 1, door, 0.8f, 10f, out float d));
            Assert.AreEqual(1.5f, d, 1e-3f);
        }

        [Test]
        public void PathDistanceTo_BehindOffThePathOrTooFar_IsFalse()
        {
            var corners = new[] { new Vector3(0f, 0f, 6f) };
            Assert.IsFalse(NpcDoorMath.PathDistanceTo(new Vector3(0f, 0f, 3f), corners, 1, new Vector3(0f, 0f, 1.5f), 0.8f, 10f, out _), "behind her");
            Assert.IsFalse(NpcDoorMath.PathDistanceTo(Vector3.zero, corners, 1, new Vector3(1.5f, 0f, 1.5f), 0.8f, 10f, out _), "walking past it (1.5 m aside)");
            Assert.IsFalse(NpcDoorMath.PathDistanceTo(Vector3.zero, corners, 1, new Vector3(0f, 0f, 5f), 0.8f, 3f, out _), "beyond the look-ahead");
        }

        [Test]
        public void PathDistanceTo_AroundACorner_AddsTheSegments()
        {
            var corners = new[] { new Vector3(0f, 0f, 2f), new Vector3(4f, 0f, 2f) };
            Assert.IsTrue(NpcDoorMath.PathDistanceTo(Vector3.zero, corners, 2, new Vector3(3f, 0f, 2.2f), 0.8f, 10f, out float d));
            Assert.AreEqual(5f, d, 1e-3f);
        }

        // ------------------------------------------------------------------ start gate

        [Test]
        public void StartGate_WaitsForTheDoorButNeverLongerThanOneSecond()
        {
            var gate = new StartGateTimer();
            Assert.IsTrue(gate.Hold(true, 10.0f, StartGateTimer.DefaultMaxWait, out bool t0));
            Assert.IsTrue(gate.Hold(true, 10.5f, StartGateTimer.DefaultMaxWait, out bool t1));
            Assert.IsTrue(gate.Hold(true, 10.95f, StartGateTimer.DefaultMaxWait, out bool t2));
            Assert.IsFalse(t0 || t1 || t2);
            Assert.IsFalse(gate.Hold(true, 11.0f, StartGateTimer.DefaultMaxWait, out bool timedOut), "1 s is the limit");
            Assert.IsTrue(timedOut);
            Assert.IsFalse(gate.IsWaiting, "ready for the next door");
        }

        [Test]
        public void StartGate_DoorOnItsWayEndsTheWaitAtOnce()
        {
            var gate = new StartGateTimer();
            Assert.IsTrue(gate.Hold(true, 5f, 1f, out _));
            Assert.IsFalse(gate.Hold(false, 5.2f, 1f, out bool timedOut));
            Assert.IsFalse(timedOut);
            Assert.AreEqual(0f, gate.Waited(5.3f), 1e-4f);
        }

        // ------------------------------------------------------------------ warp whitelist

        [Test]
        public void WarpWhitelist_TheSevenStoryReasonsPass_UnspecifiedIsAViolation()
        {
            foreach (var r in new[] { WarpReason.Day1Morning, WarpReason.Day2Morning, WarpReason.EndingB, WarpReason.BeforeFinalRoom,
                                      WarpReason.DeathReset, WarpReason.OldDoorFlash, WarpReason.FinaleReset })
            {
                Assert.IsTrue(WarpRules.IsWhitelisted(r), r.ToString());
                Assert.IsFalse(WarpRules.IsViolation(r), r.ToString());
            }
            Assert.IsFalse(WarpRules.IsWhitelisted(WarpReason.Unspecified));
            Assert.IsTrue(WarpRules.IsViolation(WarpReason.Unspecified), "no reason = error in development builds");
            foreach (var r in new[] { WarpReason.SaveLoad, WarpReason.Onstage, WarpReason.AppearBehind, WarpReason.Rebind })
            {
                Assert.IsFalse(WarpRules.IsWhitelisted(r), r.ToString());
                Assert.IsFalse(WarpRules.IsViolation(r), r + " is mechanical");
            }
        }

        [Test]
        public void WarpReason_Parse()
        {
            Assert.IsTrue(WarpRules.TryParse("OldDoorFlash", out var r));
            Assert.AreEqual(WarpReason.OldDoorFlash, r);
            Assert.IsFalse(WarpRules.TryParse("Unspecified", out _));
            Assert.IsFalse(WarpRules.TryParse("Teleport", out _));
            Assert.IsFalse(WarpRules.TryParse("", out _));
        }

        [Test]
        public void WarpCommand_ParsesReason_AndRejectsUnknown()
        {
            var lib = Load("task t\n  warp bed_side reason=DeathReset\n  warp bed_side\nend\n");
            var s = lib.Find("t").Steps;
            Assert.AreEqual(WarpReason.DeathReset, ((WarpStep)s[0]).Reason);
            Assert.AreEqual(WarpReason.Unspecified, ((WarpStep)s[1]).Reason);

            var bad = new StoryLibrary();
            bad.AddScript("bad.story", "task t\n  warp bed_side reason=Whoops\nend\n");
            Assert.IsTrue(bad.Issues.Any(e => e.IsError), "unknown reason is a parse error");
        }

        [Test]
        public void ShippedScripts_EveryWarpNamesAWhitelistedReason()
        {
            string[] files =
            {
                "Assets/Shicheng/Story/Data/Scripts/day1.story", "Assets/Shicheng/Story/Data/Scripts/day2.story",
                "Assets/Shicheng/Story/Data/Scripts/d3_main.story", "Assets/Shicheng/Story/Data/Scripts/reactions.story",
            };
            int warps = 0;
            foreach (var path in files)
            {
                if (!File.Exists(path)) Assert.Inconclusive("run from the project root: " + path);
                foreach (var line in File.ReadAllLines(path).Select(l => l.Trim()).Where(l => l.StartsWith("warp ")))
                {
                    warps++;
                    int at = line.IndexOf("reason=", System.StringComparison.Ordinal);
                    Assert.GreaterOrEqual(at, 0, path + ": " + line);
                    string name = new string(line.Substring(at + 7).TakeWhile(char.IsLetterOrDigit).ToArray());
                    Assert.IsTrue(WarpRules.TryParse(name, out var reason) && WarpRules.IsWhitelisted(reason), path + ": " + line);
                }
            }
            Assert.AreEqual(4, warps);
        }
    }
}
