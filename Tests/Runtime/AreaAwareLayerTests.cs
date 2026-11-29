using System.Linq;
using FuahGames.LevelDesignerPro.Areas;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    /// <summary>The layers that choose where things go keep to their own area of effect.</summary>
    public class AreaAwareLayerTests
    {
        private const int Resolution = 129;
        private static readonly Vector3 Size = new Vector3(1000f, 120f, 1000f);

        // Level ground at 0.6 with no Burst version, so both execution modes start from exactly the same heights.
        [System.Serializable]
        internal sealed class PlateauLayer : RiverTests.ShapeLayer
        {
            protected override float Height(float u, float v) => 0.6f;
        }

        private TerrainProfile profile;

        [TearDown]
        public void TearDown()
        {
            if (profile != null)
                Object.DestroyImmediate(profile);
        }

        private float[,] Generate(int seed = 1, ExecutionMode mode = ExecutionMode.Managed) =>
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(seed), mode);

        private static Vector2 Offset(int x, int y) => new HeightContext(Resolution, Size, 0.1f).OffsetFromCenter(x, y);

        // ---------- Overlap and warnings ----------

        [Test]
        public void Overlaps_IsTrueForUnlimitedAndInvertedLayers_AndComparesTheBoxesOfTwoAreas()
        {
            var west = new AreaOfEffect { Limit = true, Area = Area.Circle(new Vector2(-300f, 0f), 100f, 20f) };
            var east = new AreaOfEffect { Limit = true, Area = Area.Circle(new Vector2(300f, 0f), 100f, 20f) };
            var nearWest = new AreaOfEffect { Limit = true, Area = Area.Circle(new Vector2(-180f, 0f), 60f, 20f) };

            Assert.That(west.Overlaps(new AreaOfEffect()), Is.True, "the other layer acts everywhere");
            Assert.That(new AreaOfEffect().Overlaps(east), Is.True);
            Assert.That(west.Overlaps(east), Is.False, "far apart");
            Assert.That(west.Overlaps(nearWest), Is.True);
            east.Invert = true;
            Assert.That(west.Overlaps(east), Is.True, "an inverted area covers the rest of the terrain");
        }

        [Test]
        public void ALimitedMask_WarnsWhenNothingAboveAddsLandInsideItsArea()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            var ridges = profile.Add<RidgedNoiseLayer>();
            ridges.AreaOfEffect.Limit = true;
            ridges.AreaOfEffect.Area = Area.Circle(new Vector2(-300f, 0f), 100f, 20f);
            var island = profile.Add<IslandMaskLayer>();
            island.AreaOfEffect.Limit = true;
            island.AreaOfEffect.Area = Area.Circle(new Vector2(300f, 0f), 100f, 20f);
            var archipelago = profile.Add<ArchipelagoMaskLayer>();
            archipelago.AreaOfEffect.Limit = true;
            archipelago.AreaOfEffect.Area = Area.Circle(new Vector2(300f, 0f), 100f, 20f);

            Assert.That(island.GetWarning(profile.Layers, 1), Does.Contain("no land to shape"));
            Assert.That(archipelago.GetWarning(profile.Layers, 2), Does.Contain("no land to shape"));

            // Land where the island is: now there is something to shape.
            var eastRidges = new RidgedNoiseLayer();
            profile.Layers.Insert(1, eastRidges);
            eastRidges.AreaOfEffect.Limit = true;
            eastRidges.AreaOfEffect.Area = Area.Circle(new Vector2(300f, 0f), 120f, 20f);
            Assert.That(island.GetWarning(profile.Layers, 2), Is.Null);
            Assert.That(archipelago.GetWarning(profile.Layers, 3), Is.Null);

            // A layer that acts everywhere is enough, too.
            profile.Layers.Remove(eastRidges);
            ridges.AreaOfEffect.Limit = false;
            Assert.That(island.GetWarning(profile.Layers, 1), Is.Null);
        }

        [Test]
        public void MasksWithoutALimit_DoNotWarn_AsBefore()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            var island = profile.Add<IslandMaskLayer>();
            var archipelago = profile.Add<ArchipelagoMaskLayer>();

            Assert.That(island.GetWarning(profile.Layers, 0), Is.Null);
            Assert.That(archipelago.GetWarning(profile.Layers, 1), Is.Null);
        }

        [Test]
        public void TheOtherLayersWarnInsideTheirArea_WhenThereIsNothingToWorkOn()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            var hills = profile.Add<NoiseLayer>();
            hills.AreaOfEffect.Limit = true;
            hills.AreaOfEffect.Area = Area.Circle(new Vector2(-300f, 0f), 100f, 20f);
            var erosion = profile.Add<HydraulicErosionLayer>();
            var rivers = profile.Add<RiverLayer>();
            var thermal = profile.Add<ThermalErosionLayer>();
            Assert.That(erosion.GetWarning(profile.Layers, 1), Is.Null, "unlimited: the hills are somewhere on the terrain");

            foreach (var layer in new HeightLayer[] { erosion, rivers, thermal })
            {
                layer.AreaOfEffect.Limit = true;
                layer.AreaOfEffect.Area = Area.Circle(new Vector2(300f, 0f), 100f, 20f);
            }

            Assert.That(erosion.GetWarning(profile.Layers, 1), Does.Contain("inside this layer's area"));
            Assert.That(rivers.GetWarning(profile.Layers, 2), Does.Contain("inside this layer's area"));
            Assert.That(thermal.GetWarning(profile.Layers, 3), Does.Contain("inside this layer's area"));
        }

        // ---------- Archipelago Mask ----------

        [Test]
        public void TheArchipelago_PlansItsIslandsInsideItsArea_AndKeepsThemWhole()
        {
            var layer = new ArchipelagoMaskLayer { Count = 5, MinRadius = 0.04f, MaxRadius = 0.08f, MinSpacing = 0.02f };
            layer.AreaOfEffect.Limit = true;
            layer.AreaOfEffect.Area = Area.Circle(new Vector2(-250f, 100f), 220f, 60f);
            var reachFactor = 1f + layer.CoastNoise * 0.5f;

            var total = 0;
            for (var seed = 1; seed <= 25; seed++)
            {
                var islands = layer.PlanIslands(new SeededRandom(seed), Size);
                total += islands.Count;
                foreach (var island in islands)
                {
                    var center = new Vector2(island.Center.x * Size.x * 0.5f, island.Center.y * Size.z * 0.5f);
                    var reach = island.Radius * reachFactor * Size.x * 0.5f;
                    Assert.That(layer.AreaOfEffect.Area.SignedDistance(center) + reach, Is.LessThanOrEqualTo(1e-3f), $"seed {seed}: the island lies inside the area");
                }
            }

            Assert.That(total, Is.GreaterThan(25 * 3), "most of the requested islands fit in the area");
        }

        [Test]
        public void WithoutALimit_OrWithoutTheTerrainSize_TheIslandsAreExactlyAsBefore()
        {
            var plain = new ArchipelagoMaskLayer { Count = 6 };
            var limited = new ArchipelagoMaskLayer { Count = 6 };
            limited.AreaOfEffect.Limit = true;
            limited.AreaOfEffect.Area = Area.Circle(new Vector2(-250f, 0f), 150f, 30f);

            for (var seed = 1; seed <= 6; seed++)
            {
                var a = plain.PlanIslands(new SeededRandom(seed), Size);
                var b = plain.PlanIslands(new SeededRandom(seed));
                Assert.That(a.Select(i => i.Center), Is.EqualTo(b.Select(i => i.Center)));

                // Limited but without the size there is no way to turn meters into island space: the area is ignored.
                var c = limited.PlanIslands(new SeededRandom(seed));
                Assert.That(c.Select(i => i.Center), Is.EqualTo(plain.PlanIslands(new SeededRandom(seed)).Select(i => i.Center)));
            }
        }

        [Test]
        public void AnInvertedArchipelago_KeepsItsIslandsOutsideTheArea()
        {
            var layer = new ArchipelagoMaskLayer { Count = 5, MinRadius = 0.04f, MaxRadius = 0.08f, MinSpacing = 0.02f };
            layer.AreaOfEffect.Limit = true;
            layer.AreaOfEffect.Invert = true;
            layer.AreaOfEffect.Area = Area.Circle(Vector2.zero, 180f, 40f);
            var reachFactor = 1f + layer.CoastNoise * 0.5f;

            for (var seed = 1; seed <= 15; seed++)
            {
                foreach (var island in layer.PlanIslands(new SeededRandom(seed), Size))
                {
                    var center = new Vector2(island.Center.x * Size.x * 0.5f, island.Center.y * Size.z * 0.5f);
                    var reach = island.Radius * reachFactor * Size.x * 0.5f;
                    Assert.That(layer.AreaOfEffect.Area.SignedDistance(center) - reach, Is.GreaterThanOrEqualTo(40f - 1e-3f), $"seed {seed}");
                }
            }
        }

        [Test]
        public void AnAreaSmallerThanTheIslands_GivesFewerIslands_InsteadOfFailing()
        {
            var layer = new ArchipelagoMaskLayer { Count = 5, MinRadius = 0.2f, MaxRadius = 0.3f };
            layer.AreaOfEffect.Limit = true;
            layer.AreaOfEffect.Area = Area.Circle(Vector2.zero, 40f, 10f);

            Assert.That(layer.PlanIslands(new SeededRandom(3), Size).Count, Is.EqualTo(0));
        }

        // ---------- Island Mask ----------

        [Test]
        public void ALimitedIslandMask_MakesTheIslandAroundItsArea_AndLeavesTheRestAlone()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<PlateauLayer>();
            var island = profile.Add<IslandMaskLayer>();
            island.Radius = 0.5f;
            island.Falloff = 0.2f;
            island.CoastNoise = 0f;
            island.AreaOfEffect.Limit = true;
            island.AreaOfEffect.Area = Area.Circle(new Vector2(250f, -150f), 100f, 0f);

            var heights = Generate();

            var center = new Vector2(250f, -150f);
            var sampled = 0;
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var distance = (Offset(x, y) - center).magnitude;
                if (distance <= 20f)
                {
                    sampled++;
                    Assert.That(heights[y, x], Is.EqualTo(0.6f).Within(1e-5f), "the middle of the island is land");
                }
                else if (distance >= 60f && distance <= 95f)
                    Assert.That(heights[y, x], Is.EqualTo(0f).Within(1e-5f), "beyond the island's radius, still inside the area: sunk");
                else if (distance >= 105f)
                    Assert.That(heights[y, x], Is.EqualTo(0.6f).Within(1e-6f), "outside the area: untouched");
            }

            Assert.That(sampled, Is.GreaterThan(0));
        }

        [Test]
        public void AnInvertedIslandMask_KeepsTheOldTerrainCenteredBehaviour_OutsideTheArea()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<PlateauLayer>();
            var island = profile.Add<IslandMaskLayer>();
            island.Radius = 0.6f;
            island.CoastNoise = 0f;
            var everywhere = Generate();

            island.AreaOfEffect.Limit = true;
            island.AreaOfEffect.Invert = true;
            island.AreaOfEffect.Area = Area.Circle(new Vector2(300f, 300f), 80f, 0f);
            var inverted = Generate();

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                if ((Offset(x, y) - new Vector2(300f, 300f)).magnitude > 85f)
                    Assert.That(inverted[y, x], Is.EqualTo(everywhere[y, x]).Within(1e-6f));
            }
        }

        [Test]
        public void ALimitedIslandMask_GivesTheSameResultInBothModes()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<PlateauLayer>();
            var island = profile.Add<IslandMaskLayer>();
            island.Shape = IslandShape.Square;
            island.Radius = 0.7f;
            island.CoastNoise = 0.15f;
            island.Strength = 0.8f;
            island.AreaOfEffect.Limit = true;
            island.AreaOfEffect.Area = Area.Rectangle(new Vector2(-150f, 200f), new Vector2(320f, 200f), 40f);

            var managed = Generate(5, ExecutionMode.Managed);
            var burst = Generate(5, ExecutionMode.Burst);

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(burst[y, x], Is.EqualTo(managed[y, x]).Within(2f / 65535f), $"at [{y}, {x}]");
        }

        [Test]
        public void AnUnlimitedIslandMask_IsExactlyAsBefore()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<PlateauLayer>();
            var island = profile.Add<IslandMaskLayer>();

            // Applying the layer by hand, the way the pipeline does, gives the same heights.
            var random = new SeededRandom(2);
            var context = new HeightContext(Resolution, Size, 0.1f);
            var direct = new float[Resolution, Resolution];
            foreach (var layer in profile.Layers)
                layer.Apply(direct, context, new SeededRandom((int)(random.NextUInt() & int.MaxValue)));

            var generated = Generate(2);
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(generated[y, x], Is.EqualTo(direct[y, x]));
        }

        // ---------- Rivers and erosion ----------

        [Test]
        public void ALimitedRiverLayer_PicksItsSourcesInsideItsArea()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<RiverTests.ConeLayer>();
            var rivers = profile.Add<RiverLayer>();
            rivers.RiverMouthHeight = 0.15f;
            rivers.Count = 4;
            rivers.SourceMinHeight = 0f;
            rivers.MinLength = 50f;
            rivers.AreaOfEffect.Limit = true;
            rivers.AreaOfEffect.Area = Area.Circle(new Vector2(0f, 150f), 120f, 20f);

            for (var seed = 1; seed <= 6; seed++)
            {
                Generate(seed);
                Assert.That(rivers.LastRivers.Count, Is.GreaterThan(0), $"seed {seed}");
                foreach (var river in rivers.LastRivers)
                {
                    var source = new Vector2(river.Points[0].x - Size.x * 0.5f, river.Points[0].z - Size.z * 0.5f);
                    Assert.That(rivers.AreaOfEffect.Area.SignedDistance(source), Is.LessThanOrEqualTo(60f), $"seed {seed}: starts in (or right by) the area");
                }
            }
        }

        [Test]
        public void ALimitedErosion_DropsItsDropletsInAndAroundTheArea_SoItErodesThereAsOnTheWholeTerrain()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<HydraulicErosionTests.SineHillsLayer>();
            var erosion = profile.Add<HydraulicErosionLayer>();
            erosion.Enabled = false;
            var before = Generate();
            erosion.Enabled = true;
            var everywhere = Generate();

            erosion.AreaOfEffect.Limit = true;
            erosion.AreaOfEffect.Area = Area.Circle(Vector2.zero, 110f, 40f);
            var limited = Generate();

            double MeanChange(float[,] after)
            {
                double sum = 0;
                var cells = 0;
                for (var y = 0; y < Resolution; y++)
                for (var x = 0; x < Resolution; x++)
                {
                    if (Offset(x, y).magnitude > 100f)
                        continue;
                    sum += Mathf.Abs(after[y, x] - before[y, x]);
                    cells++;
                }

                return sum / cells;
            }

            // The same density per cell, with a margin for the droplets that flow in: the erosion inside the area is as it would be
            // on the whole terrain, with far fewer droplets.
            var ratio = MeanChange(limited) / MeanChange(everywhere);
            Assert.That(ratio, Is.InRange(0.75, 1.3), "the erosion inside the area is about the same as without the limit");
            var context = new HeightContext(Resolution, Size, 0.1f);
            var unlimitedCount = erosion.DropletCount(context);
            erosion.AreaOfEffect.Limit = false;
            Assert.That(unlimitedCount, Is.LessThan(erosion.DropletCount(context)), "but it drops fewer droplets");
            erosion.AreaOfEffect.Limit = true;
            Assert.That(erosion.GetInfo(Resolution), Does.Contain("inside this layer's area"));

            // Far from the area nothing changed.
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                if (Offset(x, y).magnitude > 160f)
                    Assert.That(limited[y, x], Is.EqualTo(before[y, x]));
            }
        }

        [Test]
        public void AnUnlimitedErosion_DropsTheSameDropletsAsBefore()
        {
            var erosion = new HydraulicErosionLayer();
            var context = new HeightContext(513, new Vector3(1000f, 200f, 1000f), 0.1f);
            var original = new float[513, 513];
            var heights = new float[513, 513];
            for (var y = 0; y < 513; y++)
            for (var x = 0; x < 513; x++)
                original[y, x] = heights[y, x] = 0.4f + 0.2f * Mathf.Sin(x * 0.05f) * Mathf.Cos(y * 0.04f);

            erosion.Apply(heights, context, new SeededRandom(9));

            Assert.That(erosion.DropletCount(513), Is.EqualTo(52634));
            var changed = 0;
            for (var y = 0; y < 513; y++)
            for (var x = 0; x < 513; x++)
                changed += heights[y, x] != original[y, x] ? 1 : 0;
            Assert.That(changed, Is.GreaterThan(1000));
        }

        // ---------- The use case: an archipelago in one place and an island in another ----------

        [Test]
        public void AnArchipelagoInTheWest_AndAnIslandInTheEast_EachInItsOwnArea()
        {
            var west = Area.Circle(new Vector2(-280f, 0f), 200f, 60f);
            var east = Area.Circle(new Vector2(300f, -100f), 130f, 50f);

            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            var landWest = profile.Add<RidgedNoiseLayer>();
            landWest.Combine = NoiseCombine.Max;
            landWest.Height = 0.7f;
            landWest.AreaOfEffect.Limit = true;
            landWest.AreaOfEffect.Area = west;
            var landEast = profile.Add<RidgedNoiseLayer>();
            landEast.Combine = NoiseCombine.Max;
            landEast.Height = 0.7f;
            landEast.AreaOfEffect.Limit = true;
            landEast.AreaOfEffect.Area = east;
            var archipelago = profile.Add<ArchipelagoMaskLayer>();
            archipelago.Count = 6;
            archipelago.MinRadius = 0.05f;
            archipelago.MaxRadius = 0.09f;
            archipelago.MinHeight = 0.5f;
            archipelago.MaxHeight = 0.7f;
            archipelago.AreaOfEffect.Limit = true;
            archipelago.AreaOfEffect.Area = west;
            var island = profile.Add<IslandMaskLayer>();
            island.Radius = 0.7f;
            island.Falloff = 0.4f;
            island.AreaOfEffect.Limit = true;
            island.AreaOfEffect.Area = east;
            profile.SeaLevel = 0.2f;

            // Nothing warns: every mask has land under it.
            Assert.That(archipelago.GetWarning(profile.Layers, 2), Is.Null);
            Assert.That(island.GetWarning(profile.Layers, 3), Is.Null);

            var heights = Generate(4);

            float LandShare(Area area, float radiusScale)
            {
                var land = 0;
                var cells = 0;
                for (var y = 0; y < Resolution; y++)
                for (var x = 0; x < Resolution; x++)
                {
                    if ((Offset(x, y) - area.Center).magnitude > area.Radius * radiusScale)
                        continue;
                    cells++;
                    land += heights[y, x] > profile.SeaLevel ? 1 : 0;
                }

                return land / (float)cells;
            }

            Assert.That(LandShare(west, 1f), Is.GreaterThan(0.03f), "the archipelago has land in the west");
            Assert.That(LandShare(east, 1f), Is.GreaterThan(0.1f), "and the island has land in the east");
            Assert.That(archipelago.LastIslands.Count, Is.GreaterThan(2));
            foreach (var planned in archipelago.LastIslands)
            {
                var center = new Vector2(planned.Center.x * Size.x * 0.5f, planned.Center.y * Size.z * 0.5f);
                Assert.That(west.SignedDistance(center), Is.LessThan(0f), "every island of the archipelago is in the west area");
            }

            // Everything else stays sea.
            var elsewhere = 0;
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var offset = Offset(x, y);
                if (west.SignedDistance(offset) > west.Feather + 10f && east.SignedDistance(offset) > east.Feather + 10f && heights[y, x] > 0.001f)
                    elsewhere++;
            }

            Assert.That(elsewhere, Is.EqualTo(0));
        }
    }
}
