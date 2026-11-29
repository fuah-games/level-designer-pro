using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class EntryNoiseTests
    {
        private LevelDesignerEngine engine;
        private GameObject cube;
        private GameObject sphere;
        private GameObject ground;
        private PrefabPalette palette;

        private PrefabGenerationSettings Settings => engine.PrefabGeneration;
        private PaletteEntry CubeEntry => palette.Entries[0];
        private PaletteEntry SphereEntry => palette.Entries[1];

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            engine.Randomness.SetFixedSeed(53);

            // Kept far away so they never interfere with surface raycasts.
            cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = new Vector3(0f, -1000f, 0f);
            sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(cube, sphere);
            engine.Palette = palette;

            Settings.Mode = PlacementMode.Area;
            Settings.AreaRadius = 20f;
            Settings.Density = 200;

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
            Object.DestroyImmediate(cube);
            Object.DestroyImmediate(sphere);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(palette);
        }

        private static bool IsSphere(GameObject instance) => instance.GetComponent<MeshFilter>().sharedMesh.name == "Sphere";

        private IReadOnlyList<GameObject> Scatter() => ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);

        [Test]
        public void EntryNoise_AppliesEvenWithEngineNoiseOff()
        {
            // Cubes in patches, spheres everywhere: every point keeps at least the sphere, so nothing is dropped.
            Settings.UseNoise = false;
            CubeEntry.OverrideNoise = true;
            CubeEntry.NoiseScale = 6f;
            CubeEntry.Coverage = 0.4f;

            var placed = Scatter();
            var cubes = placed.Where(instance => !IsSphere(instance)).ToList();

            Assert.That(placed.Count, Is.EqualTo(200));
            Assert.That(cubes, Is.Not.Empty);
            Assert.That(placed.Any(IsSphere), Is.True);
            foreach (var instance in cubes)
                Assert.That(CubeEntry.NoiseKeepChance(Settings, instance.transform.position, engine.Randomness.Seed), Is.GreaterThan(0f));
        }

        [Test]
        public void EntryNoise_ZeroCoverageKeepsTheEntryOut()
        {
            CubeEntry.OverrideNoise = true;
            CubeEntry.Coverage = 0f;

            var placed = Scatter();

            Assert.That(placed.Count, Is.EqualTo(200));
            Assert.That(placed.All(IsSphere), Is.True);
        }

        [Test]
        public void EntryNoise_ReplacesTheEngineNoise()
        {
            // The engine's noise keeps nothing, but the cube's own noise covers everything.
            Settings.UseNoise = true;
            Settings.Coverage = 0f;
            CubeEntry.OverrideNoise = true;
            CubeEntry.Coverage = 1f;

            var placed = Scatter();

            Assert.That(placed.Count, Is.EqualTo(200));
            Assert.That(placed.Any(IsSphere), Is.False);
        }

        [Test]
        public void PointsInEveryEntrysClearing_AreDroppedNotReplaced([Values] AreaDistribution distribution)
        {
            Settings.Distribution = distribution;
            Settings.MinDistance = 0.5f;
            CubeEntry.OverrideNoise = true;
            CubeEntry.Coverage = 0f;
            SphereEntry.OverrideNoise = true;
            SphereEntry.Coverage = 0f;

            Assert.That(Scatter(), Is.Empty);
        }

        [Test]
        public void NoiseKeepChance_IsOneWithoutAnyNoise()
        {
            Assert.That(CubeEntry.UsesNoise(Settings), Is.False);
            Assert.That(CubeEntry.NoiseKeepChance(Settings, new Vector3(3f, 0f, 4f), 1), Is.EqualTo(1f));
        }

        [Test]
        public void Single_IgnoresEntryNoise()
        {
            Settings.Mode = PlacementMode.Single;
            CubeEntry.OverrideNoise = true;
            CubeEntry.Coverage = 0f;
            engine.SelectedEntryIndex = 0;

            Assert.That(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up).Count, Is.EqualTo(1));
        }

        [Test]
        public void EntryNoise_ValuesAreClamped()
        {
            CubeEntry.NoiseScale = 0f;
            CubeEntry.Coverage = -2f;

            Assert.That(CubeEntry.NoiseScale, Is.GreaterThan(0f));
            Assert.That(CubeEntry.Coverage, Is.EqualTo(0f));
        }
    }
}
