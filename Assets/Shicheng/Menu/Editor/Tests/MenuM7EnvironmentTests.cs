using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace FarmSide.Menu.Tests
{
    // EditMode tests for the M7 meadow shape and the instanced grass layout.
    public sealed class MenuM7EnvironmentTests
    {
        MenuConfig config;
        MenuMeadowShape.Shape shape;

        [SetUp]
        public void SetUp()
        {
            config = ScriptableObject.CreateInstance<MenuConfig>();
            shape = config.MeadowShape;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(config);

        MenuGrassField.KeepOut StandKeepOut() => new()
        {
            standCentre = Vector2.zero,
            standSector = new Vector3(config.counterRadii.x - 0.06f, config.counterRadii.y + 0.08f, config.counterHalfAngle + 4f),
            circles = new[] { new Vector3(-7f, 4.5f, 0.45f) },
            road = config.roadPoints.Take(3).ToArray(),
            roadClearance = config.roadWidth * 0.5f + 0.12f,
        };

        [Test]
        public void CourtyardFloorIsExactlyFlat()
        {
            // The Courtyard BoxCollider top sits at y = 0 over the same rectangle.
            foreach (var point in new[] { Vector2.zero, new Vector2(2.49f, 0.6f), new Vector2(-2.49f, 3.09f), new Vector2(0f, -1.89f) })
                Assert.AreEqual(0f, MenuMeadowShape.Height(point, shape), 1e-6f, point.ToString());
        }

        [Test]
        public void BoundaryDistanceIsSigned()
        {
            Assert.Less(MenuMeadowShape.BoundaryDistance(new Vector2(0f, 0.6f), shape), 0f);
            Assert.AreEqual(0.5f, MenuMeadowShape.BoundaryDistance(new Vector2(3.0f, 0.6f), shape), 1e-4f);
            Assert.AreEqual(Mathf.Sqrt(0.5f), MenuMeadowShape.BoundaryDistance(new Vector2(3.0f, 3.6f), shape), 1e-4f, "corner");
        }

        [Test]
        public void GroundDipsGentlyPastTheFreeRoamBoundary()
        {
            float near = MenuMeadowShape.Height(new Vector2(2.7f, 0.6f), shape);
            float settled = MenuMeadowShape.Height(new Vector2(3.9f, 0.6f), shape);
            Assert.Less(near, 0f);
            Assert.Greater(near, -config.boundaryDip);
            Assert.AreEqual(-config.boundaryDip, settled, 0.05f, "a shallow step, not a cliff");
        }

        [Test]
        public void HilltopFallsAwayToTheValley()
        {
            float hill = MenuMeadowShape.Height(new Vector2(0f, 10f), shape);
            float valley = MenuMeadowShape.Height(new Vector2(0f, 120f), shape);
            Assert.Greater(hill, -1f);
            Assert.Less(valley, -config.meadowDescent * 0.6f);
        }

        [Test]
        public void GrassRespectsTheCapAndTheKeepOutZones()
        {
            var keepOut = StandKeepOut();
            var plan = MenuGrassField.BuildPlan(config, keepOut, 417);
            Assert.LessOrEqual(plan.Clumps, config.grassMaxClumps);
            Assert.Greater(plan.Clumps, config.grassMaxClumps / 2, "the field should not come out sparse");
            Assert.LessOrEqual(plan.Flowers, config.wildflowerCount);
            foreach (var matrix in plan.grass.SelectMany(chunk => chunk).Concat(plan.flowers.SelectMany(chunk => chunk)))
            {
                Vector3 position = matrix.GetColumn(3);
                var flat = new Vector2(position.x, position.z);
                Assert.IsFalse(MenuGrassField.IsKeptOut(flat, keepOut), $"instance inside a keep-out zone at {flat}");
                Assert.LessOrEqual(flat.magnitude, config.grassRadius + 1e-3f);
                Assert.AreEqual(MenuMeadowShape.Height(flat, shape), position.y, 1e-4f, "instances sit on the ground");
            }
        }

        [Test]
        public void GrassIsTallerAtTheFreeRoamEdge()
        {
            var plan = MenuGrassField.BuildPlan(config, StandKeepOut(), 417);
            var all = plan.grass.SelectMany(chunk => chunk).ToArray();
            float Height(Matrix4x4 matrix) => matrix.GetColumn(1).magnitude;
            float Edge(Matrix4x4 matrix)
            {
                Vector3 p = matrix.GetColumn(3);
                return MenuMeadowShape.BoundaryDistance(new Vector2(p.x, p.z), shape);
            }
            float inside = all.Where(matrix => Edge(matrix) < -1f).Average(Height);
            float outside = all.Where(matrix => Edge(matrix) > 1f).Average(Height);
            Assert.Greater(outside, inside * 1.6f);
        }

        static Vector3 TowardSun(float hour) => -(Quaternion.Euler((hour - 6f) * 15f, 170f, 0f) * Vector3.forward);

        [Test]
        public void NoonHorizonMatchesTheProceduralSkyReference()
        {
            // Reference values from an independent port of Skybox/Procedural (default tint 0.5, exposure 1.3).
            var horizon = MenuSkyHorizon.Horizon(new Color(0.5f, 0.5f, 0.5f), 1.3f, 1f, TowardSun(12f)).gamma;
            Assert.AreEqual(0.787f, horizon.r, 0.03f);
            Assert.AreEqual(0.896f, horizon.g, 0.03f);
            Assert.AreEqual(0.938f, horizon.b, 0.03f);
        }

        [Test]
        public void HorizonIsPalerThanTheZenithAndDarkAtNight()
        {
            var tint = new Color(0.5f, 0.5f, 0.5f);
            var horizon = MenuSkyHorizon.Horizon(tint, 1.3f, 1f, TowardSun(12f));
            var zenith = MenuSkyHorizon.Sky(tint, 1.3f, 1f, TowardSun(12f), Vector3.up);
            Assert.Greater(horizon.grayscale, zenith.grayscale, "a clear sky is palest at the horizon");
            var night = MenuSkyHorizon.Horizon(new Color(0.18f, 0.24f, 0.45f), 0.3f, 0.6f, TowardSun(0f));
            Assert.Less(night.grayscale, horizon.grayscale * 0.2f);
        }

        [Test]
        public void GrassLayoutIsDeterministicAndWithinBudget()
        {
            var keepOut = StandKeepOut();
            var a = MenuGrassField.BuildPlan(config, keepOut, 417);
            var b = MenuGrassField.BuildPlan(config, keepOut, 417);
            Assert.AreEqual(a.Clumps, b.Clumps);
            Assert.AreEqual(a.grass[0][0], b.grass[0][0]);

            var clump = MenuGrassField.BuildClump(417);
            var flower = MenuGrassField.BuildFlower(Color.white);
            try
            {
                int triangles = a.Clumps * (int)(clump.GetIndexCount(0) / 3) + a.Flowers * (int)(flower.GetIndexCount(0) / 3);
                Assert.LessOrEqual(triangles, 50000, "grass and flowers stay within their share of the 150k budget");
                Assert.LessOrEqual(a.DrawCalls, 14);
            }
            finally
            {
                Object.DestroyImmediate(clump);
                Object.DestroyImmediate(flower);
            }
        }
    }
}
