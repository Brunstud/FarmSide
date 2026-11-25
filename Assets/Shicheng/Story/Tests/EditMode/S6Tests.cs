using System.Linq;
using FarmSide.Story.Steps;
using NUnit.Framework;

namespace FarmSide.Story.Tests
{
    /// <summary>S6: the VR anchor rules (AnchorLogic) and where the scripts ask for them.</summary>
    public class S6Tests : R2P1TestBase
    {
        [Test]
        public void EnterSignalNamesParse()
        {
            Assert.AreEqual("stargaze", AnchorLogic.ParseEnter("anchor:enter:stargaze"));
            Assert.IsNull(AnchorLogic.ParseEnter("anchor:enter:"));
            Assert.IsNull(AnchorLogic.ParseEnter("anchor:release"));
            Assert.IsNull(AnchorLogic.ParseEnter(null));
            foreach (var def in AnchorLogic.Defs) Assert.AreSame(def, AnchorLogic.Find(def.Name.ToUpperInvariant()), def.Name);
            Assert.IsNull(AnchorLogic.Find("moon"));
        }

        [Test]
        public void EveryLockEndsAndNobodyIsStuck()
        {
            var star = AnchorLogic.Find("stargaze");
            Assert.AreEqual(AnchorLogic.EndKind.Normal, AnchorLogic.Classify(star, "stargaze:end"));
            Assert.AreEqual(AnchorLogic.EndKind.Normal, AnchorLogic.Classify(star, AnchorLogic.Release));
            Assert.AreEqual(AnchorLogic.EndKind.Abort, AnchorLogic.Classify(star, "chase:start"));
            Assert.AreEqual(AnchorLogic.EndKind.Abort, AnchorLogic.Classify(star, "chase:caught"));
            Assert.AreEqual(AnchorLogic.EndKind.UnlockOnly, AnchorLogic.Classify(star, "sleep:start"));
            Assert.AreEqual(AnchorLogic.EndKind.UnlockOnly, AnchorLogic.Classify(star, "player_awake"));
            Assert.AreEqual(AnchorLogic.EndKind.None, AnchorLogic.Classify(star, "task_done:d2_lunch"), "another anchor's end signal");
            Assert.AreEqual(AnchorLogic.EndKind.None, AnchorLogic.Classify(null, "stargaze:end"));
            Assert.AreEqual(AnchorLogic.EndKind.Normal, AnchorLogic.Classify(AnchorLogic.Find("lunch"), "task_done:d2_lunch"));
            Assert.AreEqual(AnchorLogic.EndKind.Normal, AnchorLogic.Classify(AnchorLogic.Find("fireside"), "task_done:d2_fireside"));
            foreach (var def in AnchorLogic.Defs)
                Assert.Greater(AnchorLogic.WatchdogSeconds(def), def.ExpectedSeconds, def.Name + ": the watchdog waits longer than the scene");
            // First Step is 107.77 s: the watchdog must not cut it
            Assert.Greater(AnchorLogic.WatchdogSeconds(star), 108f);
        }

        [Test]
        public void OnlyANearbyPlacedPointSnaps()
        {
            Assert.IsTrue(AnchorLogic.CloseEnough(2.4f));
            Assert.IsFalse(AnchorLogic.CloseEnough(AnchorLogic.MaxSnapDistance + 0.1f));
            Assert.IsTrue(AnchorLogic.LooksUnplaced(0f, 0f, 0f));
            Assert.IsFalse(AnchorLogic.LooksUnplaced(0f, 0.3f, 0f));
        }

        [Test]
        public void ScriptsAskForTheAnchorsInTheRightPlace()
        {
            var lib = LoadShipped();
            // Day 1: after the player is next to her, before the music and stargaze:start
            var stars = lib.Find("d1_stars").Steps;
            int near = stars.FindIndex(s => s is WaitPlayerStep);
            int enter = stars.FindIndex(s => s is EmitStep e && e.Signal == "anchor:enter:stargaze");
            int ready = stars.FindIndex(s => s is WaitSignalStep w && w.Pattern == "anchor:ready:stargaze");
            int music = stars.FindIndex(s => s is EmitStep e && e.Signal == "bgm:stargazing");
            int start = stars.FindIndex(s => s is EmitStep e && e.Signal == "stargaze:start");
            Assert.Less(near, enter);
            Assert.Less(enter, ready);
            Assert.Less(ready, music);
            Assert.Less(music, start);
            Assert.IsTrue(((WaitSignalStep)stars[ready]).Timeout > 0f, "the wait always ends");

            // Day 2: lunch and fireside enter after the player came over, and release at the end of the scene
            foreach (var (task, name) in new[] { ("d2_lunch", "lunch"), ("d2_fireside", "fireside") })
            {
                var steps = lib.Find(task).Steps;
                int e = steps.FindIndex(s => s is EmitStep x && x.Signal == "anchor:enter:" + name);
                int r = steps.FindIndex(s => s is WaitSignalStep w && w.Pattern == "anchor:ready:" + name);
                int rel = steps.FindIndex(s => s is EmitStep x && x.Signal == AnchorLogic.Release);
                Assert.GreaterOrEqual(e, 0, task);
                Assert.Less(e, r, task);
                Assert.Less(r, rel, task);
                Assert.Greater(steps.OfType<SayStep>().Count(), 3, task + " keeps its lines");
            }
            // the fireside chores (candle, fire, radio) need the player's feet: the lock comes after them
            var fire = lib.Find("d2_fireside").Steps;
            int radio = fire.FindIndex(s => s is TeachStep t && t.WaitPattern.Contains("radio_on"));
            Assert.Less(radio, fire.FindIndex(s => s is EmitStep x && x.Signal == "anchor:enter:fireside"));
        }

        [Test]
        public void AnchorSignalsHaveAnOwner()
        {
            foreach (var signal in new[] { "anchor:enter:stargaze", "anchor:ready:lunch", "anchor:release", "anchor:released" })
                StringAssert.StartsWith("Shicheng", SignalCatalog.SuggestOwner(signal, SignalUseKind.Wait, new string[0]), signal);
        }
    }
}
