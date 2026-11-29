using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class ThermalErosionTests
    {
        private const int Resolution = 129;
        private static readonly Vector3 Size = new Vector3(600f, 120f, 600f);

        private TerrainProfile profile;
        private ThermalErosionLayer thermal;

        [SetUp]
        public void SetUp()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            // Rolling ground with no Burst version, so both execution modes start from exactly the same heights.
            profile.Add<HydraulicErosionTests.SineHillsLayer>();
            thermal = profile.Add<ThermalErosionLayer>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(profile);
        }

        private float[,] Generate(ExecutionMode mode = ExecutionMode.Managed) =>
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(1), mode);

        private float[,] Without()
        {
            thermal.Enabled = false;
            var heights = Generate();
            thermal.Enabled = true;
            return heights;
        }

        // The steepest slope of the heightmap in degrees from flat, between neighbouring cells.
        private static float SteepestSlope(float[,] heights)
        {
            var cell = Size.x / (Resolution - 1f);
            var steepest = 0f;
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = x + dx;
                var ny = y + dy;
                if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= Resolution || ny >= Resolution)
                    continue;

                var run = cell * (dx != 0 && dy != 0 ? Mathf.Sqrt(2f) : 1f);
                var slope = Mathf.Abs(heights[y, x] - heights[ny, nx]) * Size.y / run;
                steepest = Mathf.Max(steepest, slope);
            }

            return Mathf.Atan(steepest) * Mathf.Rad2Deg;
        }

        private static float Sum(float[,] heights)
        {
            double sum = 0;
            foreach (var h in heights)
                sum += h;
            return (float)sum;
        }

        [Test]
        public void SteepGround_BecomesGentler()
        {
            thermal.TalusAngle = 20f;
            thermal.Iterations = 200;
            var before = Without();

            var after = Generate();

            Assert.That(SteepestSlope(before), Is.GreaterThan(35f), "the test ground is steep");
            Assert.That(SteepestSlope(after), Is.LessThan(SteepestSlope(before) - 5f));
            Assert.That(SteepestSlope(after), Is.LessThan(30f), "200 passes settle even this steep ground");
        }

        [Test]
        public void ALowerTalusAngle_GivesGentlerGround()
        {
            thermal.Iterations = 60;
            thermal.TalusAngle = 30f;
            var steeper = SteepestSlope(Generate());
            thermal.TalusAngle = 15f;
            var gentler = SteepestSlope(Generate());

            Assert.That(gentler, Is.LessThan(steeper));
        }

        [Test]
        public void GroundGentlerThanTheTalusAngle_IsLeftAlone()
        {
            var before = Without();
            thermal.TalusAngle = 89f;

            var after = Generate();

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(after[y, x], Is.EqualTo(before[y, x]).Within(1e-6f));
        }

        [Test]
        public void MaterialIsMoved_NotLost()
        {
            thermal.TalusAngle = 20f;
            var before = Without();

            var after = Generate();

            Assert.That(Sum(after), Is.EqualTo(Sum(before)).Within(Resolution * Resolution * 1e-5f));
        }

        [Test]
        public void ItStaysInRange_AndIsDeterministic()
        {
            thermal.TalusAngle = 10f;
            var first = Generate();
            var second = Generate();

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                Assert.That(first[y, x], Is.InRange(0f, 1f));
                Assert.That(second[y, x], Is.EqualTo(first[y, x]));
            }
        }

        [Test]
        public void ZeroStrength_DoesNothing_AndHalfStrengthIsHalfway()
        {
            thermal.TalusAngle = 20f;
            var before = Without();
            thermal.Strength = 1f;
            var full = Generate();
            thermal.Strength = 0.5f;
            var half = Generate();
            thermal.Strength = 0f;
            var none = Generate();

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                Assert.That(none[y, x], Is.EqualTo(before[y, x]));
                Assert.That(half[y, x], Is.EqualTo((before[y, x] + full[y, x]) / 2f).Within(1e-5f));
            }
        }

        [Test]
        public void Burst_GivesTheSameGroundAsManaged()
        {
            foreach (var talus in new[] { 12f, 25f, 40f })
            {
                thermal.TalusAngle = talus;
                thermal.Iterations = 40;
                thermal.Strength = talus > 30f ? 0.7f : 1f;

                var managed = Generate(ExecutionMode.Managed);
                var burst = Generate(ExecutionMode.Burst);

                for (var y = 0; y < Resolution; y++)
                for (var x = 0; x < Resolution; x++)
                    Assert.That(burst[y, x], Is.EqualTo(managed[y, x]).Within(1e-4f), $"talus {talus} at [{y}, {x}]"); // rounding accumulates a little over many passes
            }
        }

        [Test]
        public void ChangingTheSeaLevel_DoesNotChangeIt()
        {
            thermal.TalusAngle = 20f;
            profile.SeaLevel = 0.1f;
            var low = Generate();
            profile.SeaLevel = 0.8f;
            var high = Generate();

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(high[y, x], Is.EqualTo(low[y, x]));
        }

        [Test]
        public void SettingsAreClamped_AndWarningsExplainANoOp()
        {
            thermal.TalusAngle = 500f;
            thermal.Iterations = 0;
            Assert.That(thermal.TalusAngle, Is.EqualTo(89f));
            Assert.That(thermal.Iterations, Is.EqualTo(1));
            thermal.Iterations = 9999;
            Assert.That(thermal.Iterations, Is.EqualTo(500));

            Assert.That(thermal.GetWarning(profile.Layers, 1), Does.Contain("nothing to smooth"));
            profile.Layers.Insert(0, new NoiseLayer());
            Assert.That(thermal.GetWarning(profile.Layers, 2), Is.Null);
        }
    }
}
