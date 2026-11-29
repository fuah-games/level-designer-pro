using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class CountLimitTests
    {
        private LevelDesignerEngine engine;
        private GameObject chest;
        private GameObject rock;
        private GameObject ground;
        private PrefabPalette palette;

        private PrefabGenerationSettings Settings => engine.PrefabGeneration;
        private PaletteEntry ChestEntry => palette.Entries[0];
        private PaletteEntry RockEntry => palette.Entries[1];

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            engine.Randomness.SetFixedSeed(91);

            // Kept far away so they never interfere with surface raycasts. The chest is a cube, the rock a sphere.
            chest = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chest.transform.position = new Vector3(0f, -1000f, 0f);
            rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rock.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(chest, rock);
            engine.Palette = palette;

            Settings.Mode = PlacementMode.Area;
            Settings.AreaRadius = 10f;
            Settings.Density = 30;
            Settings.MinDistance = 0.5f;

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
            Object.DestroyImmediate(chest);
            Object.DestroyImmediate(rock);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(palette);
        }

        private static int Chests(IEnumerable<GameObject> placed) =>
            placed.Count(instance => instance.GetComponent<MeshFilter>().sharedMesh.name == "Cube");

        private IReadOnlyList<GameObject> Scatter(Vector3 center = default) => ObjectPlacement.PlaceInArea(engine, center, Vector3.up);

        private void Limit(PaletteEntry entry, int min, int max)
        {
            entry.LimitCount = true;
            entry.MinCount = min;
            entry.MaxCount = max;
        }

        [Test]
        public void MaxCount_CapsAnEntryEvenWithAHighWeight([Values] AreaDistribution distribution)
        {
            Settings.Distribution = distribution;
            ChestEntry.Weight = 20f;
            Limit(ChestEntry, 0, 1);

            var placed = Scatter();

            Assert.That(Chests(placed), Is.EqualTo(1));
            Assert.That(placed.Count, Is.EqualTo(30));
        }

        [Test]
        public void MinCount_IsMetEvenWithATinyWeight([Values] AreaDistribution distribution)
        {
            Settings.Distribution = distribution;
            ChestEntry.Weight = 0.001f;
            Limit(ChestEntry, 3, 5);

            var placed = Scatter();

            Assert.That(Chests(placed), Is.InRange(3, 5));
            Assert.That(placed.Count, Is.EqualTo(30));
        }

        [Test]
        public void MinCount_CountsTowardDensity()
        {
            Settings.Density = 2;
            Limit(ChestEntry, 5, 5);

            var placed = Scatter();

            Assert.That(placed.Count, Is.EqualTo(2));
            Assert.That(Chests(placed), Is.EqualTo(2));
        }

        [Test]
        public void MaxCount_ZeroKeepsTheEntryOut()
        {
            Limit(ChestEntry, 0, 0);

            Assert.That(Chests(Scatter()), Is.EqualTo(0));
        }

        [Test]
        public void MaxCount_IsNeverBelowMinCount()
        {
            Limit(ChestEntry, 2, 0);

            Assert.That(Chests(Scatter()), Is.EqualTo(2));
        }

        [Test]
        public void Limits_ApplyPerCallOutsideAScope()
        {
            Limit(ChestEntry, 0, 1);
            ChestEntry.Weight = 20f;

            var first = Scatter();
            var second = Scatter(new Vector3(30f, 0f, 0f));

            Assert.That(Chests(first), Is.EqualTo(1));
            Assert.That(Chests(second), Is.EqualTo(1));
        }

        [Test]
        public void Limits_AddUpAcrossAGenerationScope()
        {
            Limit(ChestEntry, 1, 1);
            ChestEntry.Weight = 20f;

            var placed = new List<GameObject>();
            using (engine.BeginGeneration())
            {
                placed.AddRange(Scatter());
                placed.AddRange(Scatter(new Vector3(30f, 0f, 0f)));
                placed.AddRange(Scatter(new Vector3(-30f, 0f, 0f)));
            }

            // One chest for the whole "level", placed by the first call that could.
            Assert.That(Chests(placed), Is.EqualTo(1));
        }

        [Test]
        public void MinCount_IsBestEffortWhenNoPointSuits()
        {
            // Chests only on high ground, which this flat ground doesn't have.
            Limit(ChestEntry, 3, 3);
            ChestEntry.OverrideHeight = true;
            ChestEntry.MinHeight = 10f;
            ChestEntry.MaxHeight = 20f;

            var placed = Scatter();

            Assert.That(Chests(placed), Is.EqualTo(0));
            Assert.That(placed.Count, Is.EqualTo(30));
        }

        [Test]
        public void Limits_RepeatWithAFixedSeed()
        {
            Limit(ChestEntry, 2, 4);

            var first = Scatter().Select(instance => instance.transform.position).ToList();
            var second = Scatter().Select(instance => instance.transform.position).ToList();

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void Single_IgnoresLimits()
        {
            Settings.Mode = PlacementMode.Single;
            Limit(ChestEntry, 0, 0);
            engine.SelectedEntryIndex = 0;

            Assert.That(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up).Count, Is.EqualTo(1));
        }

        [Test]
        public void Counts_AreClamped()
        {
            ChestEntry.MinCount = -3;
            ChestEntry.MaxCount = -1;

            Assert.That(ChestEntry.MinCount, Is.EqualTo(0));
            Assert.That(ChestEntry.MaxCount, Is.EqualTo(0));
        }
    }
}
