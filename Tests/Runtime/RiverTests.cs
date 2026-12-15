using System;
using System.Linq;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class RiverTests
    {
        private const int Resolution = 129;
        private static readonly Vector3 Size = new Vector3(600f, 120f, 600f);

        // Test terrains with no Burst version, so both execution modes start from exactly the same heights.
        [Serializable]
        internal abstract class ShapeLayer : HeightLayer
        {
            protected abstract float Height(float u, float v);

            public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
            {
                for (var y = 0; y < heights.GetLength(0); y++)
                for (var x = 0; x < heights.GetLength(1); x++)
                    heights[y, x] = Mathf.Clamp01(Height(context.Normalized(x), context.Normalized(y)));
            }
        }

        // A peak in the middle that slopes down to the sea in every direction: rivers run radially to the coast.
        [Serializable]
        internal sealed class ConeLayer : ShapeLayer
        {
            protected override float Height(float u, float v) => 0.9f - 1.6f * Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
        }

        // A bowl: high all round, with the lowest point in the middle. Everything drains into one basin.
        [Serializable]
        internal sealed class BowlLayer : ShapeLayer
        {
            protected override float Height(float u, float v) => 0.2f + 0.7f * Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
        }

        // A valley with a gutter along its middle that runs down to the sea at the bottom edge.
        [Serializable]
        internal sealed class ValleyLayer : ShapeLayer
        {
            protected override float Height(float u, float v) => 0.15f + 0.9f * Mathf.Abs(u - 0.5f) + 0.3f * (1f - v);
        }

        // A cone with a crater at the top: a rim at 0.08 of the terrain from the middle, and a bowl inside it.
        [Serializable]
        internal sealed class CraterConeLayer : ShapeLayer
        {
            protected override float Height(float u, float v)
            {
                var r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
                return r < 0.08f ? 0.9f - 0.128f - 1.6f * (0.08f - r) : 0.9f - 1.6f * r;
            }
        }

        private TerrainProfile profile;
        private RiverLayer rivers;

        private void Use<T>() where T : HeightLayer, new()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<T>();
            rivers = profile.Add<RiverLayer>();
            rivers.RiverMouthHeight = 0.15f;
            rivers.Count = 3;
            rivers.MinLength = 100f;
        }

        [TearDown]
        public void TearDown()
        {
            if (profile != null)
                Object.DestroyImmediate(profile);
        }

        private float[,] Generate(int seed = 1, ExecutionMode mode = ExecutionMode.Managed) =>
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(seed), mode);

        private float[,] Without(int seed = 1)
        {
            rivers.Enabled = false;
            var heights = Generate(seed);
            rivers.Enabled = true;
            return heights;
        }

        // Height in meters of the carved terrain under a river point, from the nearest cell.
        private static float GroundAt(float[,] heights, Vector3 point)
        {
            var cell = Size.x / (Resolution - 1f);
            var x = Mathf.Clamp(Mathf.RoundToInt(point.x / cell), 0, Resolution - 1);
            var y = Mathf.Clamp(Mathf.RoundToInt(point.z / cell), 0, Resolution - 1);
            return heights[y, x] * Size.y;
        }

        [Test]
        public void OnAPeak_RiversRunFromTheHighGroundDownToTheMouth()
        {
            Use<ConeLayer>();
            var before = Without();
            Generate();

            Assert.That(rivers.LastRivers.Count, Is.EqualTo(3));
            Assert.That(rivers.LastLakes.Count, Is.EqualTo(0));
            var highest = before.Cast<float>().Max();
            var line = 0.15f + 0.6f * (highest - 0.15f);
            foreach (var river in rivers.LastRivers)
            {
                Assert.That(river.End, Is.EqualTo(RiverEnd.Mouth));
                Assert.That(river.Length, Is.GreaterThanOrEqualTo(100f));
                Assert.That(river.Width, Is.EqualTo(12f));
                Assert.That(GroundAt(before, river.Points[0]) / Size.y, Is.GreaterThanOrEqualTo(line - 0.02f), "starts on the high ground");
                Assert.That(GroundAt(before, river.Points[river.Points.Count - 1]) / Size.y, Is.LessThanOrEqualTo(0.15f + 0.05f), "ends near the mouth height");
            }
        }

        [Test]
        public void StartAtTop_ClimbsFromEverySourceToThePeak()
        {
            Use<ConeLayer>();
            rivers.SourceMinHeight = 0f;
            var before = Without();
            var highest = before.Cast<float>().Max() * Size.y;

            Generate(2);
            var low = rivers.LastRivers.Min(r => GroundAt(before, r.Points[0]));
            Assert.That(low, Is.LessThan(highest - 15f), "without it, sources are anywhere on the slope");

            rivers.StartAtTop = true;
            Generate(2);
            Assert.That(rivers.LastRivers.Count, Is.EqualTo(3));
            foreach (var river in rivers.LastRivers)
            {
                // Rivers don't cross, so the later ones stop next to the first one at the very top.
                Assert.That(GroundAt(before, river.Points[0]), Is.GreaterThan(highest - 8f), "starts at the peak");
                Assert.That(river.End, Is.EqualTo(RiverEnd.Mouth));
            }
        }

        [Test]
        public void StartAtTop_OnACrater_StartsAtTheRimAndRunsOutside()
        {
            Use<CraterConeLayer>();
            rivers.SourceMinHeight = 0f;
            rivers.StartAtTop = true;
            var before = Without();
            var rim = before.Cast<float>().Max() * Size.y;
            Generate(4);

            Assert.That(rivers.LastRivers.Count, Is.EqualTo(3));
            Assert.That(rivers.LastLakes.Count, Is.EqualTo(0), "no river falls into the crater");
            foreach (var river in rivers.LastRivers)
            {
                var start = river.Points[0];
                var fromMiddle = new Vector2(start.x - Size.x / 2f, start.z - Size.z / 2f).magnitude / Size.x;
                Assert.That(GroundAt(before, start), Is.GreaterThan(rim - 5f), "starts on the rim");
                Assert.That(fromMiddle, Is.GreaterThan(0.06f), "not inside the crater");
                Assert.That(river.End, Is.EqualTo(RiverEnd.Mouth));
            }
        }

        [Test]
        public void TheBedNeverRisesDownstream()
        {
            Use<ConeLayer>();
            rivers.Meander = 0.8f;
            Generate(3);

            foreach (var river in rivers.LastRivers)
            {
                var previous = float.PositiveInfinity;
                foreach (var point in river.Points)
                {
                    Assert.That(point.y, Is.LessThanOrEqualTo(previous + 1e-4f));
                    previous = point.y;
                }
            }
        }

        [Test]
        public void TheGroundAlongARiver_FallsDownstream_AndRiversOnlyEverLowerTheTerrain()
        {
            Use<ConeLayer>();
            var before = Without();
            var after = Generate();

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(after[y, x], Is.LessThanOrEqualTo(before[y, x] + 1e-6f));

            foreach (var river in rivers.LastRivers)
            {
                var step = Mathf.Max(1, river.Points.Count / 12);
                var previous = float.PositiveInfinity;
                for (var i = 0; i < river.Points.Count; i += step)
                {
                    var ground = GroundAt(after, river.Points[i]);
                    Assert.That(ground, Is.LessThanOrEqualTo(previous + 2f), "the carved ground does not climb along the river");
                    previous = Mathf.Min(previous, ground);
                }
            }
        }

        [Test]
        public void TheChannelIsCutIntoTheGround()
        {
            Use<ConeLayer>();
            rivers.Count = 1;
            rivers.Depth = 6f;
            var before = Without();
            var after = Generate();

            var river = rivers.LastRivers[0];
            var middle = river.Points[river.Points.Count / 2];
            Assert.That(GroundAt(before, middle) - GroundAt(after, middle), Is.GreaterThan(3f), "cut down by a good part of the depth");

            // Far from every river the ground is untouched.
            var untouched = 0;
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                if (after[y, x] == before[y, x])
                    untouched++;
            Assert.That(untouched, Is.GreaterThan(Resolution * Resolution * 9 / 10));
        }

        [Test]
        public void SameSeedSameRivers_DifferentSeedDifferent()
        {
            Use<ConeLayer>();
            Generate(5);
            var first = rivers.LastRivers.Select(r => r.Points[0]).ToArray();
            Generate(5);
            var again = rivers.LastRivers.Select(r => r.Points[0]).ToArray();
            Generate(6);
            var other = rivers.LastRivers.Select(r => r.Points[0]).ToArray();

            Assert.That(again, Is.EqualTo(first));
            Assert.That(other, Is.Not.EqualTo(first));
        }

        [Test]
        public void ABowl_DrainsIntoOneLake()
        {
            Use<BowlLayer>();
            rivers.SourceMinHeight = 0.7f;
            Generate();

            Assert.That(rivers.LastLakes.Count, Is.EqualTo(1), "all the rivers end in the same basin");
            Assert.That(rivers.LastRivers.Count, Is.GreaterThan(0));
            foreach (var river in rivers.LastRivers)
                Assert.That(river.End, Is.EqualTo(RiverEnd.Lake).Or.EqualTo(RiverEnd.Joined));

            var lake = rivers.LastLakes[0];
            Assert.That(lake.Area, Is.GreaterThan(1000f));
            Assert.That(lake.Level, Is.GreaterThan(0.2f * Size.y), "above the bottom of the bowl");
            Assert.That(lake.Center.x, Is.EqualTo(Size.x / 2f).Within(40f));
            Assert.That(lake.Center.y, Is.EqualTo(Size.z / 2f).Within(40f));
            Assert.That(lake.Radius, Is.GreaterThan(10f));
        }

        [Test]
        public void ABasinShallowerThanMinLakeDepth_IsCrossed_NotALake()
        {
            Use<BowlLayer>();
            rivers.SourceMinHeight = 0.7f;
            rivers.MinLakeDepth = 500f; // the bowl is about 42 m deep

            Generate();

            Assert.That(rivers.LastLakes.Count, Is.EqualTo(0));
            Assert.That(rivers.LastRivers.Count, Is.GreaterThan(0));
            Assert.That(rivers.LastRivers.All(r => r.End != RiverEnd.Lake), Is.True);
        }

        [Test]
        public void RiversThatMeetJoinTheOneBeforeThem()
        {
            Use<ValleyLayer>();
            rivers.Count = 6;
            rivers.SourceMinHeight = 0.4f;
            rivers.Meander = 0f;
            Generate(2);

            Assert.That(rivers.LastRivers.Count, Is.GreaterThan(1));
            Assert.That(rivers.LastRivers.Any(r => r.End == RiverEnd.Joined), Is.True);
            Assert.That(rivers.LastRivers.Any(r => r.End == RiverEnd.Mouth || r.End == RiverEnd.Edge), Is.True);
        }

        [Test]
        public void RiversShorterThanMinLength_AreDropped()
        {
            Use<ConeLayer>();
            rivers.MinLength = 5000f;

            Generate();

            Assert.That(rivers.LastRivers.Count, Is.EqualTo(0));
        }

        [Test]
        public void NoRivers_WhenCountIsZero_OrNothingRisesAboveTheMouth()
        {
            Use<ConeLayer>();
            var before = Without();
            rivers.Count = 0;
            var none = Generate();
            Assert.That(rivers.LastRivers.Count, Is.EqualTo(0));

            rivers.Count = 3;
            rivers.RiverMouthHeight = 1f;
            var flat = Generate();
            Assert.That(rivers.LastRivers.Count, Is.EqualTo(0));

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                Assert.That(none[y, x], Is.EqualTo(before[y, x]));
                Assert.That(flat[y, x], Is.EqualTo(before[y, x]));
            }
        }

        [Test]
        public void SourceMinHeight_KeepsSourcesHigh()
        {
            Use<ConeLayer>();
            var before = Without();
            var highest = before.Cast<float>().Max();

            rivers.SourceMinHeight = 0.95f;
            Generate();

            Assert.That(rivers.LastRivers.Count, Is.GreaterThan(0));
            foreach (var river in rivers.LastRivers)
                Assert.That(GroundAt(before, river.Points[0]) / Size.y, Is.GreaterThanOrEqualTo(0.15f + 0.95f * (highest - 0.15f) - 0.02f));
        }

        [Test]
        public void Strength_BlendsBetweenTheGroundAndTheCarvedGround()
        {
            Use<ConeLayer>();
            var before = Without();
            rivers.Strength = 1f;
            var full = Generate();
            rivers.Strength = 0.5f;
            var half = Generate();
            rivers.Strength = 0f;
            var none = Generate();

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                Assert.That(none[y, x], Is.EqualTo(before[y, x]));
                Assert.That(half[y, x], Is.EqualTo((before[y, x] + full[y, x]) / 2f).Within(1e-5f));
            }
        }

        [Test]
        public void ChangingTheSeaLevel_DoesNotChangeTheRiversOrTheTerrain()
        {
            Use<ConeLayer>();
            profile.SeaLevel = 0.05f;
            var low = Generate();
            var lowRivers = rivers.LastRivers.Select(r => r.Points[0]).ToArray();
            profile.SeaLevel = 0.9f;
            var high = Generate();

            Assert.That(rivers.LastRivers.Select(r => r.Points[0]).ToArray(), Is.EqualTo(lowRivers));
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(high[y, x], Is.EqualTo(low[y, x]));
        }

        [Test]
        public void Burst_CarvesTheSameRivers_AsManaged()
        {
            foreach (var shape in new[] { 0, 1, 2 })
            {
                if (profile != null)
                    Object.DestroyImmediate(profile);
                if (shape == 0) Use<ConeLayer>();
                else if (shape == 1) Use<BowlLayer>();
                else Use<ValleyLayer>();
                rivers.SourceMinHeight = shape == 1 ? 0.7f : 0.5f;
                rivers.Meander = 0.5f;

                var managed = Generate(4, ExecutionMode.Managed);
                var managedRivers = rivers.LastRivers.Select(r => r.Points[0]).ToArray();
                var burst = Generate(4, ExecutionMode.Burst);

                Assert.That(rivers.LastRivers.Select(r => r.Points[0]).ToArray(), Is.EqualTo(managedRivers), $"shape {shape}: same sources");
                for (var y = 0; y < Resolution; y++)
                for (var x = 0; x < Resolution; x++)
                    Assert.That(burst[y, x], Is.EqualTo(managed[y, x]).Within(2f / 65535f), $"shape {shape} at [{y}, {x}]");
            }
        }

        [Test]
        public void Burst_DrawsTheSameRandomNumbers()
        {
            Use<ConeLayer>();
            var managed = new SeededRandom(8);
            var burst = new SeededRandom(8);
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, managed, ExecutionMode.Managed);
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, burst, ExecutionMode.Burst);

            Assert.That(burst.NextUInt(), Is.EqualTo(managed.NextUInt()));
        }

        [Test]
        public void PlanRivers_ReportsTheRiversWithoutChangingTheHeights()
        {
            Use<ConeLayer>();
            var heights = Without();
            var copy = (float[,])heights.Clone();
            var context = new HeightContext(Resolution, Size, 0.15f);

            var (planned, lakes) = rivers.PlanRivers(heights, context, new SeededRandom(1));

            Assert.That(planned.Count, Is.EqualTo(3));
            Assert.That(lakes.Count, Is.EqualTo(0));
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(heights[y, x], Is.EqualTo(copy[y, x]));

            Assert.Throws<ArgumentNullException>(() => rivers.PlanRivers(null, context, new SeededRandom(1)));
        }

        [Test]
        public void WorldPositions_FollowTheTerrain()
        {
            Use<BowlLayer>();
            rivers.SourceMinHeight = 0.7f;
            Generate();
            var terrainObject = new GameObject("Terrain");
            terrainObject.transform.position = new Vector3(1000f, 50f, -300f);
            var data = new TerrainData { size = Size };
            var terrain = terrainObject.AddComponent<Terrain>();
            terrain.terrainData = data;
            try
            {
                var river = rivers.LastRivers[0];
                Assert.That(river.WorldPoint(terrain, 0), Is.EqualTo(river.Points[0] + terrainObject.transform.position));

                var lake = rivers.LastLakes[0];
                var center = lake.WorldCenter(terrain);
                Assert.That(center.y, Is.EqualTo(50f + lake.Level).Within(1e-3f));
                Assert.That(center.x, Is.EqualTo(1000f + lake.Center.x).Within(1e-3f));
                Assert.That(center.z, Is.EqualTo(-300f + lake.Center.y).Within(1e-3f));
                Assert.Throws<ArgumentNullException>(() => river.WorldPoint(null, 0));
            }
            finally
            {
                Object.DestroyImmediate(terrainObject);
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void SettingsAreClamped_AndWarningsExplainANoOp()
        {
            Use<ConeLayer>();
            rivers.Count = -3;
            rivers.Width = 0f;
            rivers.Depth = -1f;
            rivers.Meander = 4f;
            rivers.SourceMinHeight = -1f;
            rivers.RiverMouthHeight = 3f;
            Assert.That(rivers.Count, Is.EqualTo(0));
            Assert.That(rivers.Width, Is.EqualTo(1f));
            Assert.That(rivers.Depth, Is.EqualTo(0f));
            Assert.That(rivers.Meander, Is.EqualTo(1f));
            Assert.That(rivers.SourceMinHeight, Is.EqualTo(0f));
            Assert.That(rivers.RiverMouthHeight, Is.EqualTo(1f));
            Assert.That(rivers.GetWarning(profile.Layers, 1), Does.Contain("Count is 0"));

            rivers.Count = 3;
            Assert.That(rivers.GetWarning(profile.Layers, 1), Does.Contain("nothing to carve"), "the cone test layer doesn't report that it raises heights");
            profile.Layers.Insert(0, new NoiseLayer());
            Assert.That(rivers.GetWarning(profile.Layers, 2), Is.Null);
        }

        [Test]
        public void TheLayerReportsWhatItMadeLastTime()
        {
            Use<ConeLayer>();
            Assert.That(rivers.GetInfo(129), Is.Null, "nothing yet");

            Generate();

            Assert.That(rivers.GetInfo(129), Does.Contain("3 rivers"));
        }
    }
}
