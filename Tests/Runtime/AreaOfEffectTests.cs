using System.Linq;
using FuahGames.LevelDesignerPro.Areas;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class AreaOfEffectTests
    {
        private const int Resolution = 129;
        private static readonly Vector3 Size = new Vector3(600f, 120f, 600f);

        private TerrainProfile profile;
        private NoiseLayer hills;
        private RidgedNoiseLayer ridges;

        // Hills everywhere, with ridges on top: the ridges are the layer the tests limit to an area.
        [SetUp]
        public void SetUp()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            hills = profile.Add<NoiseLayer>();
            hills.Height = 0.3f;
            ridges = profile.Add<RidgedNoiseLayer>();
            ridges.Combine = NoiseCombine.Max;
            ridges.Height = 0.8f;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(profile);
        }

        private float[,] Generate(int seed = 1, ExecutionMode mode = ExecutionMode.Managed, System.Collections.Generic.IReadOnlyList<BlockedArea> blocked = null) =>
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(seed), mode, blocked);

        private float[,] WithRidges(bool on)
        {
            var previous = ridges.Enabled;
            ridges.Enabled = on;
            var heights = Generate();
            ridges.Enabled = previous;
            return heights;
        }

        private static float DistanceFromCenter(int x, int y) =>
            new HeightContext(Resolution, Size, 0.1f).OffsetFromCenter(x, y).magnitude;

        // ---------- The weight ----------

        [Test]
        public void ALayerIsNotLimitedByDefault_AndWeighsOneEverywhere()
        {
            Assert.That(ridges.AreaOfEffect.Limit, Is.False);
            Assert.That(ridges.AreaOfEffect.Weight(new Vector2(9999f, -9999f)), Is.EqualTo(1f));
            Assert.That(ridges.AreaOfEffect.Area, Is.Not.Null);
        }

        [Test]
        public void TheWeight_IsOneInside_FadesOverTheFeather_AndInvertSwapsIt()
        {
            var effect = ridges.AreaOfEffect;
            effect.Limit = true;
            effect.Area = Area.Circle(Vector2.zero, 100f, 100f);

            Assert.That(effect.Weight(new Vector2(50f, 0f)), Is.EqualTo(1f));
            Assert.That(effect.Weight(new Vector2(150f, 0f)), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(effect.Weight(new Vector2(300f, 0f)), Is.EqualTo(0f));

            effect.Invert = true;
            Assert.That(effect.Weight(new Vector2(50f, 0f)), Is.EqualTo(0f));
            Assert.That(effect.Weight(new Vector2(150f, 0f)), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(effect.Weight(new Vector2(300f, 0f)), Is.EqualTo(1f));
        }

        // ---------- The generation ----------

        [Test]
        public void WithoutALimit_ALayerActsExactlyAsItDoesWithoutTheFeature()
        {
            // The pipeline draws a layer's random numbers like this, so applying the layer by hand must give the same heights.
            var random = new SeededRandom(5);
            var context = new HeightContext(Resolution, Size, profile.SeaLevel);
            var direct = new float[Resolution, Resolution];
            foreach (var layer in profile.Layers)
                layer.Apply(direct, context, new SeededRandom((int)(random.NextUInt() & int.MaxValue)));

            var generated = Generate(5);

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(generated[y, x], Is.EqualTo(direct[y, x]));
        }

        [Test]
        public void ALimitedLayer_IsAbsentOutsideTheArea_AndFullInside()
        {
            var without = WithRidges(false);
            var full = WithRidges(true);
            ridges.AreaOfEffect.Limit = true;
            ridges.AreaOfEffect.Area = Area.Circle(new Vector2(-100f, 50f), 120f, 60f);

            var limited = Generate();

            var offsetCenter = new Vector2(-100f, 50f);
            var context = new HeightContext(Resolution, Size, 0.1f);
            var inside = 0;
            var outside = 0;
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var distance = (context.OffsetFromCenter(x, y) - offsetCenter).magnitude;
                if (distance <= 120f)
                {
                    inside++;
                    Assert.That(limited[y, x], Is.EqualTo(full[y, x]).Within(1e-6f), $"inside at [{y}, {x}]");
                }
                else if (distance >= 180f)
                {
                    outside++;
                    Assert.That(limited[y, x], Is.EqualTo(without[y, x]).Within(1e-6f), $"outside at [{y}, {x}]");
                }
            }

            Assert.That(inside, Is.GreaterThan(100));
            Assert.That(outside, Is.GreaterThan(1000));
        }

        [Test]
        public void TheFeather_BlendsTheLayerInGradually()
        {
            var without = WithRidges(false);
            var full = WithRidges(true);
            ridges.AreaOfEffect.Limit = true;
            ridges.AreaOfEffect.Area = Area.Circle(Vector2.zero, 100f, 100f);

            var limited = Generate();

            var context = new HeightContext(Resolution, Size, 0.1f);
            var checkedCells = 0;
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var weight = ridges.AreaOfEffect.Weight(context.OffsetFromCenter(x, y));
                if (weight <= 0f || weight >= 1f)
                    continue;

                checkedCells++;
                Assert.That(limited[y, x], Is.EqualTo(Mathf.Lerp(without[y, x], full[y, x], weight)).Within(1e-5f));
            }

            Assert.That(checkedCells, Is.GreaterThan(50), "there is a feather band");
        }

        [Test]
        public void Invert_AppliesTheLayerEverywhereExceptInside()
        {
            var without = WithRidges(false);
            var full = WithRidges(true);
            ridges.AreaOfEffect.Limit = true;
            ridges.AreaOfEffect.Invert = true;
            ridges.AreaOfEffect.Area = Area.Circle(Vector2.zero, 100f, 0f);

            var limited = Generate();

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var distance = DistanceFromCenter(x, y);
                if (distance <= 100f)
                    Assert.That(limited[y, x], Is.EqualTo(without[y, x]).Within(1e-6f));
                else
                    Assert.That(limited[y, x], Is.EqualTo(full[y, x]).Within(1e-6f));
            }
        }

        [Test]
        public void TheAreaMultipliesTheLayersOwnStrength()
        {
            ridges.Strength = 0.5f;
            var halfStrength = WithRidges(true);
            var without = WithRidges(false);
            ridges.AreaOfEffect.Limit = true;
            ridges.AreaOfEffect.Area = Area.Circle(Vector2.zero, 100f, 100f);

            var limited = Generate();

            var context = new HeightContext(Resolution, Size, 0.1f);
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var weight = ridges.AreaOfEffect.Weight(context.OffsetFromCenter(x, y));
                Assert.That(limited[y, x], Is.EqualTo(Mathf.Lerp(without[y, x], halfStrength[y, x], weight)).Within(1e-5f));
            }
        }

        [Test]
        public void TheLimitDoesNotChangeTheRandomNumbersAnyLayerDraws()
        {
            var plain = new SeededRandom(8);
            var limited = new SeededRandom(8);
            TerrainGeneration.GenerateHeights(profile, 65, Size, plain);
            ridges.AreaOfEffect.Limit = true;
            TerrainGeneration.GenerateHeights(profile, 65, Size, limited);

            Assert.That(limited.NextUInt(), Is.EqualTo(plain.NextUInt()));
        }

        [Test]
        public void ADisabledLayer_IgnoresItsArea()
        {
            var without = WithRidges(false);
            ridges.AreaOfEffect.Limit = true;
            ridges.AreaOfEffect.Area = Area.Circle(Vector2.zero, 100f, 0f);
            ridges.Enabled = false;

            var generated = Generate();

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(generated[y, x], Is.EqualTo(without[y, x]));
        }

        [Test]
        public void SeveralLayersCanHaveDifferentAreas_ForDifferentPartsOfTheTerrain()
        {
            // Ridges in the west, a second set in the east.
            var east = profile.Add<RidgedNoiseLayer>();
            east.Combine = NoiseCombine.Max;
            east.Height = 0.9f;
            ridges.AreaOfEffect.Limit = true;
            ridges.AreaOfEffect.Area = Area.Rectangle(new Vector2(-150f, 0f), new Vector2(300f, 600f), 0f);
            east.AreaOfEffect.Limit = true;
            east.AreaOfEffect.Area = Area.Rectangle(new Vector2(150f, 0f), new Vector2(300f, 600f), 0f);

            var both = Generate();
            ridges.Enabled = false;
            var onlyEast = Generate();
            ridges.Enabled = true;
            east.Enabled = false;
            var onlyWest = Generate();

            var context = new HeightContext(Resolution, Size, 0.1f);
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var side = context.OffsetFromCenter(x, y).x;
                if (side < -1f)
                    Assert.That(both[y, x], Is.EqualTo(onlyWest[y, x]).Within(1e-6f));
                else if (side > 1f)
                    Assert.That(both[y, x], Is.EqualTo(onlyEast[y, x]).Within(1e-6f));
            }
        }

        [Test]
        public void BlockedAreasStillFlattenAfterwards()
        {
            ridges.AreaOfEffect.Limit = true;
            ridges.AreaOfEffect.Area = Area.Circle(Vector2.zero, 200f, 0f);
            var boat = new BlockedArea("Boat", Area.Circle(Vector2.zero, 50f, 0f), 0.02f);

            var generated = Generate(1, ExecutionMode.Managed, new[] { boat });

            Assert.That(generated[Resolution / 2, Resolution / 2], Is.EqualTo(0.02f).Within(1e-5f));
        }

        [Test]
        public void Burst_BlendsTheSameWay_AsManaged()
        {
            ridges.Strength = 0.7f;
            ridges.AreaOfEffect.Limit = true;
            ridges.AreaOfEffect.Area = Area.Rectangle(new Vector2(60f, -40f), new Vector2(260f, 180f), 70f);
            var mask = profile.Add<IslandMaskLayer>();
            mask.AreaOfEffect.Limit = true;
            mask.AreaOfEffect.Invert = true;
            mask.AreaOfEffect.Area = Area.Circle(new Vector2(-120f, 120f), 90f, 40f);

            foreach (var seed in new[] { 1, 7, 99 })
            {
                var managed = Generate(seed, ExecutionMode.Managed);
                var burst = Generate(seed, ExecutionMode.Burst);

                for (var y = 0; y < Resolution; y++)
                for (var x = 0; x < Resolution; x++)
                    Assert.That(burst[y, x], Is.EqualTo(managed[y, x]).Within(2f / 65535f), $"seed {seed} at [{y}, {x}]");
            }
        }

        [Test]
        public void ARiverLayerLimitedToAnArea_StartsAndCutsOnlyThere()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<RiverTests.ConeLayer>();
            var rivers = profile.Add<RiverLayer>();
            rivers.RiverMouthHeight = 0.15f;
            rivers.Count = 3;
            rivers.SourceMinHeight = 0f;
            rivers.MinLength = 50f;
            rivers.Enabled = false;
            var before = Generate();
            rivers.Enabled = true;
            // Around the peak: the rivers start there (their sources are kept inside the area) and run down and out of it.
            rivers.AreaOfEffect.Limit = true;
            rivers.AreaOfEffect.Area = Area.Circle(Vector2.zero, 80f, 0f);

            var limited = Generate();

            var changed = 0;
            var context = new HeightContext(Resolution, Size, 0.1f);
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                if (limited[y, x] != before[y, x])
                {
                    changed++;
                    Assert.That(context.OffsetFromCenter(x, y).magnitude, Is.LessThanOrEqualTo(80f + 1f), "cut only inside the area");
                }
            }

            Assert.That(rivers.LastRivers.Count, Is.EqualTo(3), "the sources fit in the area, so all the rivers are made");
            Assert.That(changed, Is.GreaterThan(0));
            Assert.That(changed, Is.LessThan(Resolution * Resolution / 20));
        }

        // ---------- Copies ----------

        [Test]
        public void TheAreaSurvivesCloneAndTemplateCopies_WithoutSharingIt()
        {
            ridges.AreaOfEffect.Limit = true;
            ridges.AreaOfEffect.Invert = true;
            ridges.AreaOfEffect.Area = Area.Rectangle(new Vector2(12f, -34f), new Vector2(80f, 90f), 15f);

            var copy = (RidgedNoiseLayer)ridges.Clone();
            Assert.That(copy.AreaOfEffect.Limit, Is.True);
            Assert.That(copy.AreaOfEffect.Invert, Is.True);
            Assert.That(copy.AreaOfEffect.Area.Shape, Is.EqualTo(AreaShape.Rectangle));
            Assert.That(copy.AreaOfEffect.Area.Center, Is.EqualTo(new Vector2(12f, -34f)));
            Assert.That(copy.AreaOfEffect.Area.Size, Is.EqualTo(new Vector2(80f, 90f)));
            Assert.That(copy.AreaOfEffect.Area.Feather, Is.EqualTo(15f));
            copy.AreaOfEffect.Area.Center = Vector2.zero;
            Assert.That(ridges.AreaOfEffect.Area.Center, Is.EqualTo(new Vector2(12f, -34f)));

            var other = ScriptableObject.CreateInstance<TerrainProfile>();
            try
            {
                other.ApplyTemplate(profile);
                var copied = other.Layers.OfType<RidgedNoiseLayer>().Single();
                Assert.That(copied.AreaOfEffect.Limit, Is.True);
                Assert.That(copied.AreaOfEffect.Area.Size, Is.EqualTo(new Vector2(80f, 90f)));
                Assert.That(copied.AreaOfEffect, Is.Not.SameAs(ridges.AreaOfEffect));
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void TheTemplatesHaveNoLimits()
        {
            foreach (TerrainTemplate template in System.Enum.GetValues(typeof(TerrainTemplate)))
            {
                var created = TerrainProfile.Create(template);
                try
                {
                    Assert.That(created.Layers.Any(l => l.AreaOfEffect.Limit), Is.False, template.ToString());
                }
                finally
                {
                    Object.DestroyImmediate(created);
                }
            }
        }
    }
}
