using System;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class HydraulicErosionTests
    {
        private const int Resolution = 129;
        private static readonly Vector3 Size = new Vector3(600f, 120f, 600f);

        // Smooth rolling ground made of sines, with no Burst version, so both execution modes start erosion from exactly
        // the same heights and any difference is the erosion's own.
        [Serializable]
        internal sealed class SineHillsLayer : HeightLayer
        {
            public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
            {
                for (var y = 0; y < heights.GetLength(0); y++)
                for (var x = 0; x < heights.GetLength(1); x++)
                {
                    var u = context.Normalized(x);
                    var v = context.Normalized(y);
                    heights[y, x] = 0.5f + 0.25f * Mathf.Sin(u * 17f) * Mathf.Cos(v * 13f) + 0.15f * Mathf.Sin((u + v) * 31f) + 0.1f * u;
                }
            }
        }

        private TerrainProfile profile;
        private HydraulicErosionLayer erosion;

        [SetUp]
        public void SetUp()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<SineHillsLayer>();
            erosion = profile.Add<HydraulicErosionLayer>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(profile);
        }

        private float[,] Generate(int seed = 1, ExecutionMode mode = ExecutionMode.Managed) =>
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(seed), mode);

        private static float MaxDifference(float[,] a, float[,] b)
        {
            var worst = 0f;
            for (var y = 0; y < a.GetLength(0); y++)
            for (var x = 0; x < a.GetLength(1); x++)
                worst = Mathf.Max(worst, Mathf.Abs(a[y, x] - b[y, x]));
            return worst;
        }

        [Test]
        public void ItChangesTheGround_AndKeepsItInRange()
        {
            erosion.Enabled = false;
            var before = Generate();
            erosion.Enabled = true;
            var after = Generate();

            Assert.That(MaxDifference(before, after), Is.GreaterThan(0.001f));
            foreach (var h in after)
            {
                Assert.That(float.IsNaN(h), Is.False);
                Assert.That(h, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void SameSeedSameErosion_DifferentSeedDifferent()
        {
            Assert.That(MaxDifference(Generate(3), Generate(3)), Is.EqualTo(0f));
            Assert.That(MaxDifference(Generate(3), Generate(4)), Is.GreaterThan(0f));
        }

        [Test]
        public void ZeroDropletsOrZeroStrength_DoNothing()
        {
            erosion.Enabled = false;
            var before = Generate();
            erosion.Enabled = true;

            erosion.DropletsPer1000Cells = 0f;
            Assert.That(MaxDifference(before, Generate()), Is.EqualTo(0f));

            erosion.DropletsPer1000Cells = 200f;
            erosion.Strength = 0f;
            Assert.That(MaxDifference(before, Generate()), Is.EqualTo(0f));
        }

        [Test]
        public void Strength_BlendsBetweenTheGroundAndTheErodedGround()
        {
            erosion.Enabled = false;
            var before = Generate();
            erosion.Enabled = true;
            erosion.Strength = 1f;
            var full = Generate();
            erosion.Strength = 0.5f;
            var half = Generate();

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(half[y, x], Is.EqualTo((before[y, x] + full[y, x]) / 2f).Within(1e-5f));
        }

        [Test]
        public void MoreDroplets_ErodeMore()
        {
            erosion.Enabled = false;
            var before = Generate();
            erosion.Enabled = true;

            erosion.DropletsPer1000Cells = 5f;
            var few = MaxDifference(before, Generate());
            erosion.DropletsPer1000Cells = 300f;
            var many = MaxDifference(before, Generate());

            Assert.That(many, Is.GreaterThan(few));
        }

        [Test]
        public void DropletCount_ScalesWithTheHeightmap()
        {
            erosion.DropletsPer1000Cells = 200f;

            Assert.That(erosion.DropletCount(513), Is.EqualTo(52634));
            Assert.That(erosion.DropletCount(1025), Is.EqualTo(Mathf.RoundToInt(200f * 1025 * 1025 / 1000f)));
            Assert.That(erosion.GetInfo(513), Does.Contain("52,634").Or.Contain("52.634").Or.Contain("52634"));
        }

        private static void Statistics(float[,] map, out float mean, out float deviation)
        {
            double sum = 0, squares = 0;
            foreach (var h in map)
            {
                sum += h;
                squares += (double)h * h;
            }

            var count = map.Length;
            mean = (float)(sum / count);
            deviation = Mathf.Sqrt((float)(squares / count - (double)mean * mean));
        }

        [Test]
        public void Burst_GivesTheSameKindOfGroundAsManaged()
        {
            // Thousands of droplets don't match cell by cell (see HydraulicErosionJob), but the terrain has the same
            // overall height and the same roughness.
            foreach (var seed in new[] { 1, 7, 99 })
            {
                Statistics(Generate(seed, ExecutionMode.Managed), out var managedMean, out var managedDeviation);
                Statistics(Generate(seed, ExecutionMode.Burst), out var burstMean, out var burstDeviation);

                Assert.That(burstMean, Is.EqualTo(managedMean).Within(0.002f), $"mean height, seed {seed}");
                Assert.That(burstDeviation, Is.EqualTo(managedDeviation).Within(0.002f), $"roughness, seed {seed}");
            }
        }

        [Test]
        public void Burst_IsDeterministic()
        {
            Assert.That(MaxDifference(Generate(5, ExecutionMode.Burst), Generate(5, ExecutionMode.Burst)), Is.EqualTo(0f));
        }

        [Test]
        public void Burst_DrawsTheSameRandomNumbers()
        {
            var managed = new SeededRandom(4);
            var burst = new SeededRandom(4);
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, managed, ExecutionMode.Managed);
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, burst, ExecutionMode.Burst);

            Assert.That(burst.NextUInt(), Is.EqualTo(managed.NextUInt()));
        }

        [Test]
        public void AdvancedSettings_ChangeTheResult_AndAreClamped()
        {
            var baseline = Generate();
            erosion.Advanced.BrushRadius = 6;
            Assert.That(MaxDifference(baseline, Generate()), Is.GreaterThan(0f));

            erosion.Advanced.BrushRadius = 99;
            erosion.Advanced.Inertia = 5f;
            erosion.Advanced.Capacity = -1f;
            erosion.Lifetime = 0;
            erosion.Evaporation = 3f;
            Assert.That(erosion.Advanced.BrushRadius, Is.EqualTo(8));
            Assert.That(erosion.Advanced.Inertia, Is.EqualTo(0.95f));
            Assert.That(erosion.Advanced.Capacity, Is.EqualTo(0.1f));
            Assert.That(erosion.Lifetime, Is.EqualTo(1));
            Assert.That(erosion.Evaporation, Is.EqualTo(0.5f));
        }

        [Test]
        public void ChangingTheSeaLevel_DoesNotChangeTheErosion()
        {
            profile.SeaLevel = 0.1f;
            var low = Generate();
            profile.SeaLevel = 0.9f;
            var high = Generate();

            Assert.That(MaxDifference(low, high), Is.EqualTo(0f));
        }

        [Test]
        public void Warnings_SayWhenThereIsNothingToErode()
        {
            // The sine layer doesn't report that it raises heights, so there is "nothing" above the erosion.
            Assert.That(erosion.GetWarning(profile.Layers, 1), Does.Contain("nothing to erode"));

            profile.Layers.Insert(0, new NoiseLayer());
            Assert.That(erosion.GetWarning(profile.Layers, 2), Is.Null);

            erosion.DropletsPer1000Cells = 0f;
            Assert.That(erosion.GetWarning(profile.Layers, 2), Does.Contain("Droplets"));
        }
    }
}
