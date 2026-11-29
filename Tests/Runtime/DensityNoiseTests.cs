using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class DensityNoiseTests
    {
        private LevelDesignerEngine engine;
        private GameObject prefab;
        private GameObject ground;
        private PrefabPalette palette;

        private PrefabGenerationSettings Settings => engine.PrefabGeneration;

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            engine.Randomness.SetFixedSeed(31);

            // Kept far away so it never interferes with surface raycasts.
            prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefab.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(prefab);
            engine.Palette = palette;

            Settings.Mode = PlacementMode.Area;
            Settings.AreaRadius = 20f;
            Settings.Density = 200;
            Settings.UseNoise = true;
            Settings.NoiseScale = 6f;

            // A 200x200 ground whose top face is at y = 0.
            ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(200f, 1f, 200f);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(prefab);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(palette);
        }

        private static IEnumerable<Vector3> Grid(float size, float step)
        {
            for (var x = -size; x <= size; x += step)
            for (var z = -size; z <= size; z += step)
                yield return new Vector3(x, 0f, z);
        }

        [Test]
        public void Rank_IsBetweenZeroAndOneAndRepeatsPerSeed()
        {
            var points = Grid(50f, 3.7f).ToList();
            var first = points.Select(p => DensityNoise.Rank(p, 10f, 5)).ToList();

            Assert.That(first.All(rank => rank >= 0f && rank <= 1f), Is.True);
            Assert.That(points.Select(p => DensityNoise.Rank(p, 10f, 5)).ToList(), Is.EqualTo(first));
            Assert.That(points.Select(p => DensityNoise.Rank(p, 10f, 6)).ToList(), Is.Not.EqualTo(first));
        }

        [Test]
        public void KeepChance_CoverageMatchesTheShareOfGround([Values(0.2f, 0.5f, 0.8f)] float coverage)
        {
            // Across a large area, the average keep chance is close to the requested coverage.
            var chances = Grid(300f, 2.3f).Select(p => DensityNoise.KeepChance(p, 8f, coverage, 11)).ToList();

            Assert.That(chances.Average(), Is.EqualTo(coverage).Within(0.1f));
        }

        [Test]
        public void KeepChance_ZeroAndOneAreAbsolute()
        {
            var point = new Vector3(12.3f, 0f, -4.5f);

            Assert.That(DensityNoise.KeepChance(point, 10f, 0f, 1), Is.EqualTo(0f));
            Assert.That(DensityNoise.KeepChance(point, 10f, 1f, 1), Is.EqualTo(1f));
        }

        [Test]
        public void Area_ZeroCoveragePlacesNothing([Values] AreaDistribution distribution)
        {
            Settings.Distribution = distribution;
            Settings.MinDistance = 1f;
            Settings.Coverage = 0f;

            Assert.That(ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up), Is.Empty);
        }

        [Test]
        public void Area_FullCoverageIsTheSameAsNoNoise()
        {
            Settings.Coverage = 1f;
            var withNoise = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);

            Assert.That(withNoise.Count, Is.EqualTo(200));
        }

        [Test]
        public void Area_PartialCoverageDropsPointsWithoutReplacingThem([Values] AreaDistribution distribution)
        {
            Settings.Distribution = distribution;
            Settings.MinDistance = 0.5f;
            Settings.Coverage = 0.5f;

            var placed = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);

            Assert.That(placed.Count, Is.InRange(40, 160));
        }

        [Test]
        public void Area_InstancesOnlyLandInPatches()
        {
            Settings.Coverage = 0.4f;

            using (var generation = engine.BeginGeneration())
            {
                // Two overlapping areas in one generation share the seed, so they agree on where the patches are.
                var placed = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up)
                    .Concat(ObjectPlacement.PlaceInArea(engine, new Vector3(10f, 0f, 0f), Vector3.up));

                foreach (var instance in placed)
                {
                    var chance = DensityNoise.KeepChance(instance.transform.position, Settings.NoiseScale, Settings.Coverage, generation.Seed);
                    Assert.That(chance, Is.GreaterThan(0f));
                }
            }
        }

        [Test]
        public void Area_FixedSeedRepeatsTheSamePatches()
        {
            Settings.Coverage = 0.5f;

            var first = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up).Select(i => i.transform.position).ToList();
            var second = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up).Select(i => i.transform.position).ToList();

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void Single_IgnoresNoise()
        {
            Settings.Mode = PlacementMode.Single;
            Settings.Coverage = 0f;

            Assert.That(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up).Count, Is.EqualTo(1));
        }

        [Test]
        public void Settings_ClampNoiseValues()
        {
            Settings.NoiseScale = -1f;
            Settings.Coverage = 3f;

            Assert.That(Settings.NoiseScale, Is.GreaterThan(0f));
            Assert.That(Settings.Coverage, Is.EqualTo(1f));
        }
    }
}
