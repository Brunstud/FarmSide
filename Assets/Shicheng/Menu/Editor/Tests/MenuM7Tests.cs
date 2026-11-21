using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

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
        public void CratesUseUniqueSlotsWithQuitRightmostAndFarmLifeBesideStart()
        {
            var crates = MenuSceneBuilder.M7Buttons.Where(spec => spec.place == MenuSceneBuilder.ButtonPlace.Crate).ToArray();
            Assert.AreEqual(5, crates.Length);
            Assert.AreEqual(crates.Length, crates.Select(spec => spec.slot).Distinct().Count());
            int Slot(MenuButton.Command command) => crates.Single(spec => spec.command == command).slot;
            Assert.AreEqual(crates.Max(spec => spec.slot), Slot(MenuButton.Command.Quit), "Quit is next to Kuri.");
            Assert.AreEqual(Slot(MenuButton.Command.Start) - 1, Slot(MenuButton.Command.FarmLife), "Farm Life sits left of Start/Restart.");
            Assert.IsTrue(crates.All(spec => spec.goods != MenuSceneBuilder.CrateGoods.None));
        }

        [Test]
        public void CreditsControlsArePlanks()
        {
            foreach (var command in new[] { MenuButton.Command.ToggleCreditsPause, MenuButton.Command.Back })
                Assert.AreEqual(MenuSceneBuilder.ButtonPlace.CreditsPlank,
                    MenuSceneBuilder.M7Buttons.Single(spec => spec.command == command).place, command.ToString());
        }

        [Test]
        public void HoverPerformancesCoverOnlyTheFourHomeChoices()
        {
            foreach (var set in new[] { config.initial, config.revealed })
            {
                foreach (var command in new[] { MenuButton.Command.Start, MenuButton.Command.Settings,
                    MenuButton.Command.Credits, MenuButton.Command.Quit })
                    Assert.IsNotNull(set.For(command), command.ToString());
                foreach (var command in new[] { MenuButton.Command.FarmLife, MenuButton.Command.Back,
                    MenuButton.Command.ToggleCreditsPause })
                    Assert.IsNull(set.For(command), command.ToString());
            }
        }

        // ---------- Crate arc reach ----------

        [Test]
        public void EveryCrateSignIsWithinReachInBothRowLayouts()
        {
            Assert.LessOrEqual(config.crateArcRadius, 0.6f, "Signs must be pokeable from the spawn point.");
            foreach (bool farmLife in new[] { false, true })
            {
                float turn = farmLife ? config.crateSlotDegrees * 0.5f : 0f;
                var visible = MenuSceneBuilder.M7Buttons.Where(spec => spec.place == MenuSceneBuilder.ButtonPlace.Crate &&
                    (farmLife || spec.command != MenuButton.Command.FarmLife));
                foreach (var spec in visible)
                {
                    float angle = MenuSceneBuilder.SlotAngle(spec.slot, config.crateSlotDegrees) + turn;
                    float halfWidth = Mathf.Asin(config.crateSize.x * 0.5f / config.crateArcRadius) * Mathf.Rad2Deg;
                    Assert.LessOrEqual(Mathf.Abs(angle) + halfWidth, config.counterHalfAngle,
                        $"{spec.command} overhangs the counter (farm life {farmLife}).");
                }
            }
        }

        [Test]
        public void FarmLifeRecentresTheRowSymmetrically()
        {
            float slot = config.crateSlotDegrees;
            float left = MenuSceneBuilder.SlotAngle(0, slot) + slot * 0.5f;
            float right = MenuSceneBuilder.SlotAngle(4, slot) + slot * 0.5f;
            Assert.AreEqual(-right, left, 1e-4f);
            Assert.AreEqual(-MenuSceneBuilder.SlotAngle(4, slot), MenuSceneBuilder.SlotAngle(1, slot), 1e-4f,
                "Without Farm Life the four crates are centred.");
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
            var credits = ScriptableObject.CreateInstance<CreditsConfig>();
            try { Assert.AreEqual("Sunshine Farm", credits.initialTitle); }
            finally { UnityEngine.Object.DestroyImmediate(credits); }
        }
    }
}
