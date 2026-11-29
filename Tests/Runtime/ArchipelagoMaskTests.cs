using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class ArchipelagoMaskTests
    {
        private const int Resolution = 129;
        private static readonly Vector3 Size = new Vector3(1000f, 100f, 1000f);
        private const float SeaLevel = 0.15f;

        private static float[,] Flat(float height)
        {
            var heights = new float[Resolution, Resolution];
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                heights[y, x] = height;
            return heights;
        }

        // Row/column of a point given in terrain coordinates (-1 to 1).
        private static float At(float[,] heights, Vector2 point)
        {
            var x = Mathf.RoundToInt((point.x * 0.5f + 0.5f) * (Resolution - 1));
            var y = Mathf.RoundToInt((point.y * 0.5f + 0.5f) * (Resolution - 1));
            return heights[y, x];
        }

        private static void AssertSeparate(IReadOnlyList<Island> islands, float spacing)
        {
            for (var i = 0; i < islands.Count; i++)
            for (var j = i + 1; j < islands.Count; j++)
            {
                var gap = Vector2.Distance(islands[i].Center, islands[j].Center) - islands[i].Radius - islands[j].Radius;
                Assert.That(gap, Is.GreaterThanOrEqualTo(spacing - 1e-5f), $"islands {i} and {j}");
            }
        }

        [Test]
        public void PlanIslands_PlacesTheCount_Separate_AndOnTheTerrain()
        {
            var layer = new ArchipelagoMaskLayer { Count = 5, MinRadius = 0.1f, MaxRadius = 0.2f, MinSpacing = 0.1f };
            var islands = layer.PlanIslands(new SeededRandom(3));

            Assert.That(islands.Count, Is.EqualTo(5));
            AssertSeparate(islands, layer.MinSpacing);
            foreach (var island in islands)
            {
                Assert.That(island.Radius, Is.InRange(0.1f, 0.2f));
                Assert.That(Mathf.Abs(island.Center.x) + island.Radius, Is.LessThan(1f));
                Assert.That(Mathf.Abs(island.Center.y) + island.Radius, Is.LessThan(1f));
            }
        }

        [Test]
        public void PlanIslands_SameSeedRepeats_DifferentSeedDiffers()
        {
            var layer = new ArchipelagoMaskLayer();
            var a = layer.PlanIslands(new SeededRandom(7));
            var b = layer.PlanIslands(new SeededRandom(7));
            var c = layer.PlanIslands(new SeededRandom(8));

            Assert.That(a.Select(i => (i.Center, i.Radius)), Is.EqualTo(b.Select(i => (i.Center, i.Radius))));
            Assert.That(a.Select(i => i.Center), Is.Not.EqualTo(c.Select(i => i.Center)));
        }

        // Number of separate landmasses: connected groups of points above the sea level.
        private static int CountLandmasses(float[,] heights, float seaLevel)
        {
            var seen = new bool[Resolution, Resolution];
            var count = 0;
            var stack = new Stack<(int y, int x)>();
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                if (seen[y, x] || heights[y, x] <= seaLevel)
                    continue;

                count++;
                seen[y, x] = true;
                stack.Push((y, x));
                while (stack.Count > 0)
                {
                    var (cy, cx) = stack.Pop();
                    foreach (var (dy, dx) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int ny = cy + dy, nx = cx + dx;
                        if (ny < 0 || ny >= Resolution || nx < 0 || nx >= Resolution || seen[ny, nx] || heights[ny, nx] <= seaLevel)
                            continue;
                        seen[ny, nx] = true;
                        stack.Push((ny, nx));
                    }
                }
            }

            return count;
        }

        [Test]
        public void Islands_NeverMergeOrVanish_EvenWithMaximumCoastNoise()
        {
            // The coast noise bends each coast outward by up to half of it; spacing must still leave sea between islands.
            for (var seed = 1; seed <= 12; seed++)
            {
                var layer = new ArchipelagoMaskLayer
                {
                    Count = 30, MinRadius = 0.06f, MaxRadius = 0.15f, MinSpacing = 0.06f,
                    MinHeight = 0.5f, MaxHeight = 0.6f, Falloff = 0.57f, CoastNoise = 1f, CoastScale = 600f,
                };
                var heights = Flat(0.6f);
                layer.Apply(heights, new HeightContext(Resolution, Size, SeaLevel), new SeededRandom(seed));

                Assert.That(layer.LastIslands.Count, Is.GreaterThan(1), $"seed {seed}");
                Assert.That(CountLandmasses(heights, SeaLevel), Is.EqualTo(layer.LastIslands.Count), $"seed {seed}: every island is its own landmass");
                foreach (var island in layer.LastIslands)
                    Assert.That(At(heights, island.Center), Is.GreaterThan(SeaLevel), $"seed {seed}: no island is bent out of existence");
            }
        }

        [Test]
        public void PlanIslands_ReservesRoomForTheCoastNoise_SoLessNoiseFitsMoreIslands()
        {
            var calm = new ArchipelagoMaskLayer { Count = 50, MinRadius = 0.08f, MaxRadius = 0.12f, MinSpacing = 0.05f, CoastNoise = 0f };
            var rough = new ArchipelagoMaskLayer { Count = 50, MinRadius = 0.08f, MaxRadius = 0.12f, MinSpacing = 0.05f, CoastNoise = 1f };

            Assert.That(calm.PlanIslands(new SeededRandom(1)).Count, Is.GreaterThan(rough.PlanIslands(new SeededRandom(1)).Count));
        }

        [Test]
        public void PlanIslands_PlacesFewerWhenTheyDontFit_InsteadOfFailing()
        {
            var layer = new ArchipelagoMaskLayer { Count = 20, MinRadius = 0.4f, MaxRadius = 0.4f, MinSpacing = 0.2f };
            var islands = layer.PlanIslands(new SeededRandom(1));

            Assert.That(islands.Count, Is.GreaterThan(0));
            Assert.That(islands.Count, Is.LessThan(20));
            AssertSeparate(islands, layer.MinSpacing);
        }

        [Test]
        public void PlanIslands_RadiusRange_WorksInEitherOrder()
        {
            var layer = new ArchipelagoMaskLayer { Count = 3, MinRadius = 0.25f, MaxRadius = 0.1f };
            foreach (var island in layer.PlanIslands(new SeededRandom(2)))
                Assert.That(island.Radius, Is.InRange(0.1f, 0.25f));
        }

        [Test]
        public void Apply_KeepsIslandsAndSinksTheRest()
        {
            var layer = new ArchipelagoMaskLayer { Count = 3, MinRadius = 0.15f, MaxRadius = 0.2f };
            var heights = Flat(0.6f);
            layer.Apply(heights, new HeightContext(Resolution, Size, SeaLevel), new SeededRandom(5));

            Assert.That(layer.LastIslands.Count, Is.EqualTo(3));
            foreach (var island in layer.LastIslands)
                Assert.That(At(heights, island.Center), Is.EqualTo(island.Peak).Within(1e-4f), "island center stays land, at its peak");

            // The terrain's edges and corners are sea.
            for (var i = 0; i < Resolution; i++)
            {
                Assert.That(heights[0, i], Is.LessThanOrEqualTo(SeaLevel));
                Assert.That(heights[Resolution - 1, i], Is.LessThanOrEqualTo(SeaLevel));
                Assert.That(heights[i, 0], Is.LessThanOrEqualTo(SeaLevel));
                Assert.That(heights[i, Resolution - 1], Is.LessThanOrEqualTo(SeaLevel));
            }

            // Halfway between two islands is sea.
            var a = layer.LastIslands[0];
            var b = layer.LastIslands[1];
            Assert.That(At(heights, (a.Center + b.Center) * 0.5f), Is.LessThanOrEqualTo(SeaLevel));
        }

        [Test]
        public void Apply_IslandsAreSeparateLandmasses_NotOneMerged()
        {
            var layer = new ArchipelagoMaskLayer { Count = 4, MinRadius = 0.12f, MaxRadius = 0.18f, MinSpacing = 0.15f, CoastNoise = 0f };
            var heights = Flat(0.6f);
            layer.Apply(heights, new HeightContext(Resolution, Size, SeaLevel), new SeededRandom(9));

            // Sea between every pair of islands: along the line joining two centers, the height drops below sea level.
            var islands = layer.LastIslands;
            for (var i = 0; i < islands.Count; i++)
            for (var j = i + 1; j < islands.Count; j++)
            {
                var lowest = float.MaxValue;
                for (var step = 0; step <= 50; step++)
                    lowest = Mathf.Min(lowest, At(heights, Vector2.Lerp(islands[i].Center, islands[j].Center, step / 50f)));
                Assert.That(lowest, Is.LessThanOrEqualTo(SeaLevel), $"islands {i} and {j}");
            }
        }

        [Test]
        public void Apply_RecordsLastIslands_FromTheSameSeedAsPlanIslands()
        {
            var layer = new ArchipelagoMaskLayer();
            var planned = layer.PlanIslands(new SeededRandom(11));

            layer.Apply(Flat(0.5f), new HeightContext(Resolution, Size, SeaLevel), new SeededRandom(11));

            Assert.That(layer.LastIslands.Select(i => (i.Center, i.Radius)), Is.EqualTo(planned.Select(i => (i.Center, i.Radius))));
        }

        [Test]
        public void PlanIslands_PeaksAreInTheHeightRange_InEitherOrder_AndVaryBetweenIslands()
        {
            var layer = new ArchipelagoMaskLayer { Count = 5, MinHeight = 0.6f, MaxHeight = 0.3f };
            var islands = layer.PlanIslands(new SeededRandom(4));

            foreach (var island in islands)
                Assert.That(island.Peak, Is.InRange(0.3f, 0.6f));
            Assert.That(islands.Select(i => i.Peak).Distinct().Count(), Is.GreaterThan(1));

            layer.MinHeight = 0.5f;
            layer.MaxHeight = 0.5f;
            Assert.That(layer.PlanIslands(new SeededRandom(4)).All(i => Mathf.Approximately(i.Peak, 0.5f)), Is.True);
        }

        [Test]
        public void HeightRange_DoesNotMoveTheIslands()
        {
            var layer = new ArchipelagoMaskLayer { MinHeight = 0.2f, MaxHeight = 0.3f };
            var low = layer.PlanIslands(new SeededRandom(6));
            layer.MinHeight = 0.7f;
            layer.MaxHeight = 0.9f;
            var high = layer.PlanIslands(new SeededRandom(6));

            Assert.That(low.Select(i => (i.Center, i.Radius)), Is.EqualTo(high.Select(i => (i.Center, i.Radius))));
        }

        [Test]
        public void Apply_EachIslandsHighestPointLandsOnItsPeak()
        {
            var layer = new ArchipelagoMaskLayer { Count = 3, MinRadius = 0.15f, MaxRadius = 0.2f, MinHeight = 0.3f, MaxHeight = 0.8f, CoastNoise = 0f };
            // Uneven ground, so the island's own highest point is what gets scaled, not a flat top.
            var heights = Flat(0.4f);
            for (var y = 0; y < Resolution; y += 2)
            for (var x = 0; x < Resolution; x += 2)
                heights[y, x] = 0.55f;

            layer.Apply(heights, new HeightContext(Resolution, Size, SeaLevel), new SeededRandom(5));

            Assert.That(layer.LastIslands.Count, Is.EqualTo(3));
            foreach (var island in layer.LastIslands)
            {
                var highest = 0f;
                for (var y = 0; y < Resolution; y++)
                for (var x = 0; x < Resolution; x++)
                {
                    var point = new Vector2(x / (float)(Resolution - 1) * 2f - 1f, y / (float)(Resolution - 1) * 2f - 1f);
                    if (Vector2.Distance(point, island.Center) <= island.Radius)
                        highest = Mathf.Max(highest, heights[y, x]);
                }

                Assert.That(highest, Is.EqualTo(island.Peak).Within(1e-3f));
            }
        }

        [Test]
        public void Apply_PeakIsReachedEvenWhenTheGroundIsHighestOnTheIslandsSlope()
        {
            // Ground rising to the east: each island's highest underlying point is on its eastern slope, which fades down.
            var layer = new ArchipelagoMaskLayer { Count = 3, MinRadius = 0.15f, MaxRadius = 0.2f, MinHeight = 0.4f, MaxHeight = 0.8f, CoastNoise = 0f };
            var heights = Flat(0f);
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                heights[y, x] = 0.2f + 0.6f * x / (Resolution - 1);

            layer.Apply(heights, new HeightContext(Resolution, Size, SeaLevel), new SeededRandom(5));

            foreach (var island in layer.LastIslands)
            {
                var highest = 0f;
                for (var y = 0; y < Resolution; y++)
                for (var x = 0; x < Resolution; x++)
                {
                    var point = new Vector2(x / (float)(Resolution - 1) * 2f - 1f, y / (float)(Resolution - 1) * 2f - 1f);
                    if (Vector2.Distance(point, island.Center) <= island.Radius)
                        highest = Mathf.Max(highest, heights[y, x]);
                }

                Assert.That(highest, Is.EqualTo(island.Peak).Within(2e-3f), "reaches its peak");
                Assert.That(highest, Is.LessThanOrEqualTo(island.Peak + 1e-4f), "never above it");
            }
        }

        [Test]
        public void Apply_EqualMinAndMax_GivesEveryIslandTheSamePeak()
        {
            var layer = new ArchipelagoMaskLayer { Count = 4, MinHeight = 0.45f, MaxHeight = 0.45f };
            var heights = Flat(0.7f);
            layer.Apply(heights, new HeightContext(Resolution, Size, SeaLevel), new SeededRandom(8));

            foreach (var island in layer.LastIslands)
                Assert.That(At(heights, island.Center), Is.EqualTo(0.45f).Within(1e-4f));
        }

        [Test]
        public void Apply_IslandsOfDifferentHeights_WhenTheRangeIsWide()
        {
            var layer = new ArchipelagoMaskLayer { Count = 4, MinHeight = 0.25f, MaxHeight = 0.9f };
            var heights = Flat(0.7f);
            layer.Apply(heights, new HeightContext(Resolution, Size, SeaLevel), new SeededRandom(8));

            var centers = layer.LastIslands.Select(i => At(heights, i.Center)).ToList();
            Assert.That(centers.Max() - centers.Min(), Is.GreaterThan(0.05f));
        }

        [Test]
        public void Apply_AFlatIslandStaysFlat_InsteadOfDividingByZero()
        {
            var layer = new ArchipelagoMaskLayer();
            var heights = Flat(0f);
            layer.Apply(heights, new HeightContext(Resolution, Size, SeaLevel), new SeededRandom(2));

            foreach (var h in heights)
                Assert.That(h, Is.EqualTo(0f).Within(1e-6f));
        }

        [Test]
        public void BaseHeight_IsTheHeightOutsideTheIslands_WhateverTheSeaLevel()
        {
            var layer = new ArchipelagoMaskLayer { Count = 2, MinRadius = 0.15f, MaxRadius = 0.2f, BaseHeight = 0.3f, MinHeight = 0.5f, MaxHeight = 0.6f };
            foreach (var seaLevel in new[] { 0.05f, 0.5f })
            {
                var heights = Flat(0.6f);
                layer.Apply(heights, new HeightContext(Resolution, Size, seaLevel), new SeededRandom(3));

                Assert.That(heights[0, 0], Is.EqualTo(0.3f).Within(1e-5f), $"sea level {seaLevel}");
                Assert.That(heights[Resolution - 1, Resolution - 1], Is.EqualTo(0.3f).Within(1e-5f));
            }
        }

        [Test]
        public void ChangingTheSeaLevel_DoesNotMoveTheTerrain()
        {
            var layer = new ArchipelagoMaskLayer();
            var a = Flat(0.6f);
            var b = Flat(0.6f);
            layer.Apply(a, new HeightContext(Resolution, Size, 0.05f), new SeededRandom(7));
            layer.Apply(b, new HeightContext(Resolution, Size, 0.7f), new SeededRandom(7));

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(a[y, x], Is.EqualTo(b[y, x]));
        }

        [Test]
        public void BaseHeight_DefaultsToTheTerrainBase()
        {
            Assert.That(new ArchipelagoMaskLayer().BaseHeight, Is.EqualTo(0f));
            Assert.That(new IslandMaskLayer().BaseHeight, Is.EqualTo(0f));
        }

        [Test]
        public void Warning_AppearsWhenIslandsCanBeLowerThanTheSeabed()
        {
            var layer = new ArchipelagoMaskLayer { MinHeight = 0.3f, MaxHeight = 0.6f, BaseHeight = 0f };
            Assert.That(layer.Warning, Is.Null);

            layer.BaseHeight = 0.3f;
            Assert.That(layer.Warning, Is.Null, "a floor equal to the lowest peak is fine");

            layer.BaseHeight = 0.4f;
            Assert.That(layer.Warning, Does.Contain("Min Height"));

            layer.BaseHeight = 0.8f;
            Assert.That(layer.Warning, Does.Contain("Every island"));

            // The range works in either order.
            layer.MinHeight = 0.6f;
            layer.MaxHeight = 0.3f;
            layer.BaseHeight = 0.4f;
            Assert.That(layer.Warning, Does.Contain("0.3"));
        }

        [Test]
        public void OtherLayers_HaveNoWarning()
        {
            Assert.That(new NoiseLayer().Warning, Is.Null);
            Assert.That(new IslandMaskLayer().Warning, Is.Null);
        }

        [Test]
        public void Strength_Zero_HasNoEffect()
        {
            var layer = new ArchipelagoMaskLayer { Strength = 0f };
            var heights = Flat(0.6f);
            layer.Apply(heights, new HeightContext(Resolution, Size, SeaLevel), new SeededRandom(1));

            foreach (var h in heights)
                Assert.That(h, Is.EqualTo(0.6f));
        }

        [Test]
        public void ArchipelagoTemplate_GeneratesIslandsInOpenSea()
        {
            var profile = TerrainProfile.Create(TerrainTemplate.Archipelago);
            try
            {
                var heights = TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(42));
                var mask = profile.Layers.OfType<ArchipelagoMaskLayer>().Single();

                Assert.That(mask.LastIslands.Count, Is.GreaterThan(1));
                for (var i = 0; i < Resolution; i++)
                    Assert.That(heights[0, i], Is.LessThanOrEqualTo(profile.SeaLevel + 1e-4f));
                var land = heights.Cast<float>().Count(h => h > profile.SeaLevel);
                Assert.That(land, Is.GreaterThan(0));
                Assert.That(land, Is.LessThan(Resolution * Resolution * 0.6f), "mostly sea");
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void WorldCenterAndRadius_MapToTheTerrain()
        {
            var data = new TerrainData { heightmapResolution = 33, size = new Vector3(400f, 50f, 200f) };
            var terrainObject = Terrain.CreateTerrainGameObject(data);
            try
            {
                terrainObject.transform.position = new Vector3(100f, 5f, -50f);
                var terrain = terrainObject.GetComponent<Terrain>();

                var island = new Island(new Vector2(0f, 0f), 0.5f, 0.5f);
                Assert.That(island.WorldCenter(terrain), Is.EqualTo(new Vector3(300f, 5f, 50f)));
                Assert.That(island.WorldRadius(terrain), Is.EqualTo(100f).Within(1e-4f));
                Assert.That(new Island(new Vector2(-1f, 1f), 0.1f, 0.5f).WorldCenter(terrain), Is.EqualTo(new Vector3(100f, 5f, 150f)));
            }
            finally
            {
                Object.DestroyImmediate(terrainObject);
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void Settings_ClampInvalidValues()
        {
            var layer = new ArchipelagoMaskLayer { Count = 0, MinRadius = 0f, MaxRadius = 5f, MinSpacing = -1f, MinHeight = -1f, MaxHeight = 5f, BaseHeight = -2f, Falloff = 0f, CoastNoise = 3f, CoastScale = 0f };
            Assert.That(layer.Count, Is.EqualTo(1));
            Assert.That(layer.MinRadius, Is.EqualTo(0.02f));
            Assert.That(layer.MaxRadius, Is.EqualTo(1f));
            Assert.That(layer.MinSpacing, Is.EqualTo(0f));
            Assert.That(layer.MinHeight, Is.EqualTo(0f));
            Assert.That(layer.MaxHeight, Is.EqualTo(1f));
            Assert.That(layer.BaseHeight, Is.EqualTo(0f));
            Assert.That(layer.Falloff, Is.EqualTo(0.01f));
            Assert.That(layer.CoastNoise, Is.EqualTo(1f));
            Assert.That(layer.CoastScale, Is.EqualTo(1f));
        }
    }
}
