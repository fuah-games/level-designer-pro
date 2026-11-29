using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class PoissonDiscTests
    {
        private const float Tolerance = 1e-3f;

        private LevelDesignerEngine engine;
        private GameObject prefab;
        private GameObject ground;
        private PrefabPalette palette;

        private PrefabGenerationSettings Settings => engine.PrefabGeneration;

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            engine.Randomness.SetFixedSeed(2024);

            // Kept far away so it never interferes with surface raycasts.
            prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefab.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(prefab);
            engine.Palette = palette;

            Settings.Mode = PlacementMode.Area;
            Settings.Distribution = AreaDistribution.EvenSpacing;

            // A 100x100 ground whose top face is at y = 0.
            ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(100f, 1f, 100f);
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

        private static float SmallestGap(IReadOnlyList<Vector3> points)
        {
            var smallest = float.MaxValue;
            for (var i = 0; i < points.Count; i++)
            for (var j = i + 1; j < points.Count; j++)
                smallest = Mathf.Min(smallest, Vector3.Distance(points[i], points[j]));
            return smallest;
        }

        [Test]
        public void SampleDisc_PointsStayInsideAndApart()
        {
            var points = PoissonDisc.SampleDisc(10f, 1f, new SeededRandom(1));

            Assert.That(points.All(point => point.magnitude <= 10f + Tolerance), Is.True);
            Assert.That(SmallestGap(points.Select(point => (Vector3)point).ToList()), Is.GreaterThanOrEqualTo(1f - Tolerance));
            // A disc of radius 10 fits well over a hundred points 1 unit apart; Bridson fills most of it.
            Assert.That(points.Count, Is.GreaterThan(150));
        }

        [Test]
        public void SampleDisc_SameSeedGivesSamePoints()
        {
            var first = PoissonDisc.SampleDisc(5f, 0.5f, new SeededRandom(7));
            var second = PoissonDisc.SampleDisc(5f, 0.5f, new SeededRandom(7));
            var other = PoissonDisc.SampleDisc(5f, 0.5f, new SeededRandom(8));

            Assert.That(second, Is.EqualTo(first));
            Assert.That(other, Is.Not.EqualTo(first));
        }

        [Test]
        public void SampleDisc_RejectsInvalidSizes()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => PoissonDisc.SampleDisc(0f, 1f, new SeededRandom(1)));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => PoissonDisc.SampleDisc(1f, 0f, new SeededRandom(1)));
        }

        [Test]
        public void Shuffle_KeepsEveryPoint()
        {
            var points = PoissonDisc.SampleDisc(5f, 1f, new SeededRandom(3));
            var shuffled = new List<Vector2>(points);

            PoissonDisc.Shuffle(shuffled, new SeededRandom(4));

            Assert.That(shuffled, Is.EquivalentTo(points));
            Assert.That(shuffled, Is.Not.EqualTo(points));
        }

        [Test]
        public void EvenSpacing_PlacesDensityInstancesAtLeastMinDistanceApart()
        {
            Settings.AreaRadius = 6f;
            Settings.Density = 25;
            Settings.MinDistance = 1.5f;

            var placed = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            var positions = placed.Select(instance => instance.transform.position).ToList();

            Assert.That(placed.Count, Is.EqualTo(25));
            Assert.That(SmallestGap(positions), Is.GreaterThanOrEqualTo(1.5f - Tolerance));
            Assert.That(positions.All(position => position.magnitude <= 6f + Tolerance), Is.True);
        }

        [Test]
        public void EvenSpacing_DensityIsAMaximumWhenTheAreaIsFull()
        {
            // Only a handful of points 2 units apart fit in a disc of radius 2.
            Settings.AreaRadius = 2f;
            Settings.Density = 50;
            Settings.MinDistance = 2f;

            var placed = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);

            Assert.That(placed.Count, Is.GreaterThan(0));
            Assert.That(placed.Count, Is.LessThan(50));
            Assert.That(SmallestGap(placed.Select(instance => instance.transform.position).ToList()), Is.GreaterThanOrEqualTo(2f - Tolerance));
        }

        [Test]
        public void EvenSpacing_ReplacesPointsThatMissTheSurface()
        {
            // Centred on the ground's edge, so half of the disc has nothing to land on.
            Settings.AreaRadius = 5f;
            Settings.Density = 10;
            Settings.MinDistance = 1f;

            var placed = ObjectPlacement.PlaceInArea(engine, new Vector3(50f, 0f, 0f), Vector3.up);

            Assert.That(placed.Count, Is.EqualTo(10));
            Assert.That(placed.All(instance => instance.transform.position.x <= 50f + Tolerance), Is.True);
        }

        [Test]
        public void EvenSpacing_FixedSeedRepeatsTheResult()
        {
            Settings.Density = 15;

            var first = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up).Select(instance => instance.transform.position).ToList();
            var second = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up).Select(instance => instance.transform.position).ToList();

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void Settings_MinDistanceIsClamped()
        {
            Settings.MinDistance = -3f;

            Assert.That(Settings.MinDistance, Is.GreaterThan(0f));
        }
    }
}
