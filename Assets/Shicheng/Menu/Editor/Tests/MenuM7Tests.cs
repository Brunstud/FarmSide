using System;
using System.Linq;
using FarmSide.Story;
using FarmSide.Story.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FarmSide.Menu.Tests
{
    // EditMode tests for the M7 menu layout data and the stand height fit.
    public sealed class MenuM7Tests
    {
        MenuConfig config;

        [SetUp]
        public void SetUp() => config = ScriptableObject.CreateInstance<MenuConfig>();

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(config);

        // ---------- Button commands ----------

        [Test]
        public void EveryCommandHasExactlyOneButton()
        {
            var commands = (MenuButton.Command[])Enum.GetValues(typeof(MenuButton.Command));
            Assert.AreEqual(7, commands.Length, "MenuButton.Command changed; update the M7 button table.");
            foreach (var command in commands)
                Assert.AreEqual(1, MenuSceneBuilder.M7Buttons.Count(spec => spec.command == command), command.ToString());
            Assert.AreEqual(commands.Length, MenuSceneBuilder.M7Buttons.Length);
        }

        [Test]
        public void FourCratesWithQuitRightmostAndFarmLifeOnTheBasket()
        {
            var crates = MenuSceneBuilder.M7Buttons.Where(spec => spec.place == MenuSceneBuilder.ButtonPlace.Crate).ToArray();
            Assert.AreEqual(4, crates.Length);
            CollectionAssert.AreEquivalent(new[] { MenuButton.Command.Start, MenuButton.Command.Settings, MenuButton.Command.Credits,
                MenuButton.Command.Quit }, crates.Select(spec => spec.command));
            Assert.AreEqual(crates.Length, crates.Select(spec => spec.slot).Distinct().Count());
            int Slot(MenuButton.Command command) => crates.Single(spec => spec.command == command).slot;
            Assert.AreEqual(crates.Max(spec => spec.slot), Slot(MenuButton.Command.Quit), "Quit is next to Kuri.");
            Assert.AreEqual(crates.Min(spec => spec.slot), Slot(MenuButton.Command.Start), "Start/Restart is leftmost.");
            Assert.IsTrue(crates.All(spec => spec.goods != MenuSceneBuilder.CrateGoods.None));
            Assert.AreEqual(MenuSceneBuilder.ButtonPlace.Basket,
                MenuSceneBuilder.M7Buttons.Single(spec => spec.command == MenuButton.Command.FarmLife).place);
        }

        [Test]
        public void CreditsControlsArePlanks()
        {
            foreach (var command in new[] { MenuButton.Command.ToggleCreditsPause, MenuButton.Command.Back })
                Assert.AreEqual(MenuSceneBuilder.ButtonPlace.CreditsPlank,
                    MenuSceneBuilder.M7Buttons.Single(spec => spec.command == command).place, command.ToString());
        }

        [Test]
        public void HoverPerformancesCoverTheHomeChoicesAndRevealedFarmLife()
        {
            foreach (var set in new[] { config.initial, config.revealed })
            {
                foreach (var command in new[] { MenuButton.Command.Start, MenuButton.Command.Settings,
                    MenuButton.Command.Credits, MenuButton.Command.Quit })
                    Assert.IsNotNull(set.For(command), command.ToString());
                foreach (var command in new[] { MenuButton.Command.Back, MenuButton.Command.ToggleCreditsPause })
                    Assert.IsNull(set.For(command), command.ToString());
            }
            Assert.IsNull(config.initial.For(MenuButton.Command.FarmLife), "Farm Life only appears once Revealed.");
            var farmLife = config.revealed.For(MenuButton.Command.FarmLife);
            Assert.IsNotNull(farmLife);
            Assert.AreEqual(KuriMenuReaction.Calm, farmLife.reaction);
            Assert.AreEqual("Just us and the farm. No rush.", farmLife.line.text);
        }

        [Test]
        public void AnEmptyFarmLifeEntryFromAnOldAssetGivesNoReaction()
        {
            // Unity creates an empty entry for a field missing from an older asset.
            config.revealed.farmLife = new MenuConfig.HoverPerformance(KuriMenuReaction.Idle, 0f, Vector2.zero, null);
            Assert.IsNull(config.revealed.For(MenuButton.Command.FarmLife));
        }

        // ---------- Crate arc reach ----------

        static float HalfAngle(float halfWidth, float radius) => Mathf.Asin(halfWidth / radius) * Mathf.Rad2Deg;

        [Test]
        public void EveryCrateSignIsWithinReachAndOnTheCounter()
        {
            Assert.LessOrEqual(config.crateArcRadius, 0.55f, "Signs must be pokeable from the spawn point.");
            foreach (var spec in MenuSceneBuilder.M7Buttons.Where(spec => spec.place == MenuSceneBuilder.ButtonPlace.Crate))
            {
                float angle = MenuSceneBuilder.SlotAngle(spec.slot, config.crateSlotDegrees);
                Assert.LessOrEqual(Mathf.Abs(angle) + HalfAngle(config.crateSignSize.x * 0.5f, config.crateArcRadius), config.counterHalfAngle,
                    $"{spec.command} overhangs the counter.");
            }
        }

        [Test]
        public void FourCratesAreCentred()
        {
            float slot = config.crateSlotDegrees;
            Assert.AreEqual(-MenuSceneBuilder.SlotAngle(4, slot), MenuSceneBuilder.SlotAngle(1, slot), 1e-4f);
        }

        [Test]
        public void FarmLifePlankIsWithinReachAndClearOfTheStartSign()
        {
            // The plank face sits on the crate arc, so it is no further than the crate signs (0.55 m).
            Assert.LessOrEqual(config.crateArcRadius, 0.55f);
            float plankHalf = HalfAngle(config.farmLifeSignSize.x * 0.5f, config.crateArcRadius);
            float startEdge = MenuSceneBuilder.SlotAngle(1, config.crateSlotDegrees) - HalfAngle(config.crateSignSize.x * 0.5f, config.crateArcRadius);
            Assert.Less(config.farmLifeAngle + plankHalf, startEdge - 0.5f, "a gap between the plank and the Start sign");
            Assert.LessOrEqual(-(config.farmLifeAngle - plankHalf), config.counterHalfAngle, "the plank stays over the counter");

            // The tomato basket behind it stays on the counter and clear of the Start crate's front corner.
            const float basketRim = 0.088f;
            float basketHalf = HalfAngle(basketRim, config.basketRadius);
            float crateCorner = MenuSceneBuilder.SlotAngle(1, config.crateSlotDegrees) -
                Mathf.Atan2(config.crateSize.x * 0.5f, config.crateArcRadius + 0.02f) * Mathf.Rad2Deg;
            Assert.Less(config.farmLifeAngle + basketHalf, crateCorner);
            Assert.LessOrEqual(-(config.farmLifeAngle - basketHalf), config.counterHalfAngle);
            Assert.Greater(config.basketRadius - basketRim, config.crateArcRadius, "the plank stands in front of the basket");
        }

        // ---------- Height fit ----------

        static void AssertLayout(MenuStandAdapter.Layout layout, float counter, float sign)
        {
            Assert.AreEqual(counter, layout.counter, 1e-4f, "counter");
            Assert.AreEqual(sign, layout.sign, 1e-4f, "sign");
        }

        [Test]
        public void SeatedPlayerGetsTheLowestCounterAndAClearSign()
        {
            // h = 1.20: counter clamps to 0.80; the clearance rule lifts the sign to 0.80 + 0.30 + 0.37.
            AssertLayout(MenuStandAdapter.Compute(1.20f, config.StandFit), 0.80f, 1.47f);
        }

        [Test]
        public void CounterReachesTheLowerClampExactly()
        {
            AssertLayout(MenuStandAdapter.Compute(1.25f, config.StandFit), 0.80f, 1.47f);
        }

        [Test]
        public void MidHeightFollowsTheEye()
        {
            AssertLayout(MenuStandAdapter.Compute(1.45f, config.StandFit), 1.00f, 1.67f);
        }

        [Test]
        public void CounterReachesTheUpperClampExactly()
        {
            AssertLayout(MenuStandAdapter.Compute(1.60f, config.StandFit), 1.15f, 1.82f);
        }

        [Test]
        public void SignRuleSwitchesFromClearanceToEyeHeight()
        {
            // At 1.72 m both rules give 1.82 m; above it the sign follows h + 0.10.
            AssertLayout(MenuStandAdapter.Compute(1.72f, config.StandFit), 1.15f, 1.82f);
            AssertLayout(MenuStandAdapter.Compute(1.90f, config.StandFit), 1.15f, 2.00f);
        }

        [Test]
        public void SignAlwaysClearsTheCounter()
        {
            var fit = config.StandFit;
            for (float eye = config.fitTrackedEyeRange.x; eye <= config.fitTrackedEyeRange.y; eye += 0.01f)
            {
                var layout = MenuStandAdapter.Compute(eye, fit);
                Assert.GreaterOrEqual(layout.sign - fit.signHalfHeight, layout.counter + fit.signClearance - 1e-4f, $"eye {eye:F2}");
                Assert.GreaterOrEqual(layout.counter, fit.counterMin - 1e-4f);
                Assert.LessOrEqual(layout.counter, fit.counterMax + 1e-4f);
            }
        }

        [Test]
        public void UntrackedHeightsAreIgnored()
        {
            var range = config.fitTrackedEyeRange;
            Assert.IsFalse(MenuStandAdapter.IsTrackedEye(0f, range));
            Assert.IsFalse(MenuStandAdapter.IsTrackedEye(range.x - 0.01f, range));
            Assert.IsTrue(MenuStandAdapter.IsTrackedEye(range.x, range));
            Assert.IsTrue(MenuStandAdapter.IsTrackedEye(range.y, range));
            Assert.IsFalse(MenuStandAdapter.IsTrackedEye(range.y + 0.01f, range));
        }

        [Test]
        public void TitleDefaultsMatchTheStandConcept()
        {
            Assert.AreEqual("Sunshine Farm", config.initialTitle);
            Assert.AreEqual("a cozy farm life sim", config.initialSubtitle);
            Assert.AreEqual("CS 417 Project", config.initialProjectLabel);
            Assert.AreEqual("FarmSide", config.revealedTitle);
            Assert.AreEqual("A Tribute to MiSide", config.revealedSubtitle);
            Assert.GreaterOrEqual(config.revealedTitleScale, 1.3f);
            Assert.AreEqual(new Color(1f, 0.878f, 0.541f), config.revealedTitleColor, "#FFE08A");
            Assert.AreEqual(0.35f, config.erasedTitleColor.a, 1e-3f);
            var credits = ScriptableObject.CreateInstance<CreditsConfig>();
            try { Assert.AreEqual("Sunshine Farm", credits.initialTitle); }
            finally { UnityEngine.Object.DestroyImmediate(credits); }
        }

        [Test]
        public void FarmLifeKeepsRoutineEnabledWhileSandboxDisablesItInDebug()
        {
            var go = new GameObject("TestDirector");
            try
            {
                var director = go.AddComponent<NpcDirector>();
                LogAssert.Expect(LogType.Log, "[FarmLife] routine ON, clock flowing");
                director.ConfigureFarmSession(true, debugLiteRoutine: false);
                Assert.IsTrue(director.routineEnabled);
                Assert.AreEqual(IdleClockMode.Flow, director.idleMode);
                Assert.IsFalse(director.autoSave);
                Assert.IsFalse(director.controlClock);

                director.ConfigureFarmSession(true, debugLiteRoutine: true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Assert.IsFalse(director.routineEnabled);
#else
                Assert.IsTrue(director.routineEnabled);
#endif
                Assert.AreEqual(IdleClockMode.Flow, director.idleMode);
                Assert.IsFalse(director.autoSave);
                Assert.IsFalse(director.controlClock);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
