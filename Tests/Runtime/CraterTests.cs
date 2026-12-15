using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class CraterTests
    {
        private const int Resolution = 129;
        private static readonly Vector3 Size = new Vector3(512f, 30f, 512f);
        private const float SeaLevel = 1f / 3f;

        private static HeightContext Context() => new HeightContext(Resolution, Size, SeaLevel);

        // A smooth hill: a cone, tallest at (cx, cz) meters from the middle.
        private static float[,] Hill(float cx, float cz, float peak, float radius)
        {
            var heights = new float[Resolution, Resolution];
            var context = Context();
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var offset = context.OffsetFromCenter(x, y);
                var distance = Vector2.Distance(offset, new Vector2(cx, cz));
                heights[y, x] = peak * Mathf.Clamp01(1f - distance / radius);
            }

            return heights;
        }

        private static CraterLayer Layer() => new CraterLayer
        {
            MinHeight = 0.5f, Count = 1, MinRadius = 12f, MaxRadius = 12f, Depth = 0.1f, FloorSize = 0.3f,
            RimHeight = 0.02f, RimWidth = 4f, FloorNoise = 0f, Irregularity = 0f,
        };

        private static (int x, int y) CellAt(float cx, float cz) =>
            (Mathf.RoundToInt((cx / Size.x + 0.5f) * (Resolution - 1)), Mathf.RoundToInt((cz / Size.z + 0.5f) * (Resolution - 1)));

        [Test]
        public void ThePeakGetsABowl_BelowTheRim()
        {
            var layer = Layer();
            var heights = Hill(0f, 0f, 0.9f, 120f);
            layer.Apply(heights, Context(), new SeededRandom(1));

            Assert.That(layer.LastCraters.Count, Is.EqualTo(1));
            var crater = layer.LastCraters[0];
            var (mx, my) = CellAt(crater.Center.x, crater.Center.y);
            Assert.That(heights[my, mx], Is.EqualTo(crater.FloorHeight).Within(2e-3f), "the middle is the floor");
            Assert.That(crater.CrestHeight - crater.FloorHeight, Is.EqualTo(0.1f + 0.02f).Within(1e-4f), "the floor lies Depth below the ground at the rim, which stands RimHeight above it");

            // A cell on the rim is higher than the floor and as high as the crest, within the slope of one cell.
            var rimX = mx + Mathf.RoundToInt(crater.Radius / (Size.x / (Resolution - 1)));
            Assert.That(heights[my, rimX], Is.GreaterThan(crater.FloorHeight + 0.05f));
        }

        [Test]
        public void TheCraterCutsTheTopOffThePeak()
        {
            var layer = Layer();
            var before = Hill(0f, 0f, 0.9f, 120f);
            var heights = Hill(0f, 0f, 0.9f, 120f);
            layer.Apply(heights, Context(), new SeededRandom(1));

            var highestBefore = 0f;
            var highestAfter = 0f;
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                highestBefore = Mathf.Max(highestBefore, before[y, x]);
                highestAfter = Mathf.Max(highestAfter, heights[y, x]);
            }

            Assert.That(highestAfter, Is.LessThan(highestBefore - 0.05f));
        }

        [Test]
        public void GroundFarFromTheCrater_IsUntouched()
        {
            var layer = Layer();
            var before = Hill(0f, 0f, 0.9f, 120f);
            var heights = Hill(0f, 0f, 0.9f, 120f);
            layer.Apply(heights, Context(), new SeededRandom(1));

            var cell = Size.x / (Resolution - 1);
            var reach = 12f + 4f + 2f * cell;
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var offset = Context().OffsetFromCenter(x, y);
                if (offset.magnitude > reach + cell * 2f)
                    Assert.That(heights[y, x], Is.EqualTo(before[y, x]), $"[{y}, {x}]");
            }
        }

        [Test]
        public void PeaksBelowMinHeight_GetNoCrater()
        {
            var layer = Layer();
            layer.MinHeight = 0.8f;
            var heights = Hill(0f, 0f, 0.7f, 120f);
            layer.Apply(heights, Context(), new SeededRandom(1));

            Assert.That(layer.LastCraters, Is.Empty);
        }

        [Test]
        public void TheTallestPeaksGetTheCraters_AtLeastSeparationApart()
        {
            var layer = Layer();
            layer.Count = 2;
            layer.MinSeparation = 100f;
            // Three hills: 0.95 tall at x = -150, 0.9 at x = -120 (too close to the first), 0.8 at x = 150.
            var a = Hill(-150f, 0f, 0.95f, 60f);
            var b = Hill(-120f, 0f, 0.9f, 60f);
            var c = Hill(150f, 0f, 0.8f, 60f);
            var heights = new float[Resolution, Resolution];
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                heights[y, x] = Mathf.Max(a[y, x], Mathf.Max(b[y, x], c[y, x]));
            layer.Apply(heights, Context(), new SeededRandom(1));

            Assert.That(layer.LastCraters.Count, Is.EqualTo(2));
            var centers = new List<float> { layer.LastCraters[0].Center.x, layer.LastCraters[1].Center.x };
            centers.Sort();
            Assert.That(centers[0], Is.EqualTo(-150f).Within(8f), "the tallest peak");
            Assert.That(centers[1], Is.EqualTo(150f).Within(8f), "the next one that is far enough, not the close one");
        }

        [Test]
        public void ChanceZero_DigsNothing_AndChanceOne_DigsEverything()
        {
            var layer = Layer();
            layer.Chance = 0f;
            var heights = Hill(0f, 0f, 0.9f, 120f);
            var before = (float[,])heights.Clone();
            layer.Apply(heights, Context(), new SeededRandom(1));

            Assert.That(layer.LastCraters, Is.Empty);
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(heights[y, x], Is.EqualTo(before[y, x]));

            layer.Chance = 1f;
            layer.Apply(heights, Context(), new SeededRandom(1));
            Assert.That(layer.LastCraters.Count, Is.EqualTo(1));
        }

        [Test]
        public void NoStrength_ChangesNothing_AndTheSeedRepeats()
        {
            var layer = Layer();
            layer.Strength = 0f;
            var heights = Hill(0f, 0f, 0.9f, 120f);
            var before = (float[,])heights.Clone();
            layer.Apply(heights, Context(), new SeededRandom(2));
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(heights[y, x], Is.EqualTo(before[y, x]));

            layer.Strength = 1f;
            layer.MinRadius = 6f;
            layer.MaxRadius = 14f;
            layer.Irregularity = 0.5f;
            layer.FloorNoise = 0.5f;
            var one = Hill(0f, 0f, 0.9f, 120f);
            var two = Hill(0f, 0f, 0.9f, 120f);
            layer.Apply(one, Context(), new SeededRandom(7));
            var radius = layer.LastCraters[0].Radius;
            layer.Apply(two, Context(), new SeededRandom(7));
            Assert.That(layer.LastCraters[0].Radius, Is.EqualTo(radius));
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(two[y, x], Is.EqualTo(one[y, x]));
        }

        [Test]
        public void TheRadiusRange_WorksInEitherOrder()
        {
            var layer = Layer();
            layer.MinRadius = 14f;
            layer.MaxRadius = 8f;
            layer.Apply(Hill(0f, 0f, 0.9f, 120f), Context(), new SeededRandom(3));

            Assert.That(layer.LastCraters[0].Radius, Is.InRange(8f, 14f));
        }

        [Test]
        public void ARimRaisesTheGroundJustOutsideTheCrater()
        {
            var layer = Layer();
            layer.RimHeight = 0.05f;
            layer.RimWidth = 6f;
            var before = Hill(0f, 0f, 0.9f, 120f);
            var heights = Hill(0f, 0f, 0.9f, 120f);
            layer.Apply(heights, Context(), new SeededRandom(1));

            var crater = layer.LastCraters[0];
            var (mx, my) = CellAt(crater.Center.x, crater.Center.y);
            var cell = Size.x / (Resolution - 1);
            var outside = mx + Mathf.RoundToInt((crater.Radius + 1f) / cell);
            Assert.That(heights[my, outside], Is.GreaterThan(before[my, outside] + 0.02f));
        }

        [Test]
        public void ACraterWorksThroughTheGenerator_InBothModes()
        {
            var profile = ScriptableObject.CreateInstance<TerrainProfile>();
            try
            {
                var ground = profile.Add<NoiseLayer>();
                ground.Height = 0.9f;
                var mask = profile.Add<ArchipelagoMaskLayer>();
                mask.Count = 3; mask.MinRadius = 0.15f; mask.MaxRadius = 0.2f; mask.MinHeight = 0.8f; mask.MaxHeight = 0.9f;
                mask.Profile = IslandProfile.Cone;
                var craters = profile.Add<CraterLayer>();
                craters.MinHeight = 0.6f;

                var managed = TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(5), ExecutionMode.Managed);
                var managedCount = craters.LastCraters.Count;
                var burst = TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(5), ExecutionMode.Burst);

                Assert.That(managedCount, Is.GreaterThan(0), "the cone islands' peaks get craters");
                Assert.That(craters.LastCraters.Count, Is.EqualTo(managedCount));
                Assert.That(burst.GetLength(0), Is.EqualTo(managed.GetLength(0)));
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void TheCraterWarns_WhenNothingAboveMakesPeaks()
        {
            var profile = ScriptableObject.CreateInstance<TerrainProfile>();
            try
            {
                var craters = profile.Add<CraterLayer>();
                Assert.That(craters.GetWarning(profile.Layers, 0), Is.Not.Null);
                profile.Layers.Insert(0, new NoiseLayer());
                Assert.That(craters.GetWarning(profile.Layers, 1), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void ALimitedLayer_OnlyDigsPeaksInsideItsArea()
        {
            var tall = Hill(-150f, 0f, 0.95f, 100f);
            var low = Hill(150f, 0f, 0.8f, 100f);
            var heights = new float[Resolution, Resolution];
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                heights[y, x] = Mathf.Max(tall[y, x], low[y, x]);

            var layer = Layer();
            layer.Count = 2;
            layer.MinSeparation = 50f;
            layer.AreaOfEffect.Limit = true;
            layer.AreaOfEffect.Area = Areas.Area.Circle(new Vector2(150f, 0f), 80f, 0f);
            layer.Apply(heights, Context(), new SeededRandom(1));

            Assert.That(layer.LastCraters.Count, Is.EqualTo(1), "the taller peak is outside the area");
            Assert.That(layer.LastCraters[0].Center.x, Is.GreaterThan(100f));
        }
    }
}
