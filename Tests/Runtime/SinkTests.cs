using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class SinkTests
    {
        private LevelDesignerEngine engine;
        private GameObject rock;
        private PrefabPalette palette;

        private static readonly Vector3 Point = new Vector3(3f, 7f, -2f);

        private PrefabGenerationSettings Settings => engine.PrefabGeneration;
        private PaletteEntry Entry => palette.Entries[0];

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            engine.Randomness.SetFixedSeed(5);
            rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(rock);
            engine.Palette = palette;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(rock);
            Object.DestroyImmediate(palette);
        }

        private Vector3 PlacedAt(Vector3 normal) => ObjectPlacement.Place(engine, Point, normal).transform.position;

        private static void AssertAt(Vector3 actual, Vector3 expected) =>
            Assert.That(Vector3.Distance(actual, expected), Is.LessThan(1e-4f), $"{actual} instead of {expected}");

        [Test]
        public void InstancesStayOnTheGroundByDefault() => AssertAt(PlacedAt(Vector3.up), Point);

        [Test]
        public void EngineSinkPushesInstancesDown()
        {
            Settings.Sink = 0.5f;
            AssertAt(PlacedAt(Vector3.up), Point + Vector3.down * 0.5f);
        }

        [Test]
        public void EntrySinkReplacesTheEngines()
        {
            Settings.Sink = 0.5f;
            Entry.Sink = 2f;
            AssertAt(PlacedAt(Vector3.up), Point + Vector3.down * 0.5f);

            Entry.OverrideSink = true;
            AssertAt(PlacedAt(Vector3.up), Point + Vector3.down * 2f);

            Entry.Sink = 0f;
            AssertAt(PlacedAt(Vector3.up), Point);
        }

        [Test]
        public void SinkGrowsWithTheRandomScale()
        {
            Settings.Sink = 0.5f;
            Entry.SetFixedScale(3f);
            AssertAt(PlacedAt(Vector3.up), Point + Vector3.down * 1.5f);

            Entry.ScalePerAxis = true;
            Entry.MinAxisScale = Entry.MaxAxisScale = new Vector3(1f, 2f, 5f);
            AssertAt(PlacedAt(Vector3.up), Point + Vector3.down);
        }

        [Test]
        public void TiltedInstancesAlsoSinkStraightDown()
        {
            Settings.AlignToSurfaceNormal = true;
            Settings.Sink = 0.5f;
            AssertAt(PlacedAt(Quaternion.Euler(0f, 0f, 30f) * Vector3.up), Point + Vector3.down * 0.5f);
        }

        [Test]
        public void HeightFilterUsesTheGroundNotTheSunkPosition()
        {
            Settings.Sink = 5f;
            Settings.MinHeight = Point.y - 1f;
            AssertAt(PlacedAt(Vector3.up), Point + Vector3.down * 5f);
        }

        [Test]
        public void SinkIsNeverNegative()
        {
            Settings.Sink = -1f;
            Entry.Sink = -1f;
            Assert.That(Settings.Sink, Is.Zero);
            Assert.That(Entry.Sink, Is.Zero);
        }

        [Test]
        public void TerrainTreesSink()
        {
            var data = new TerrainData { size = new Vector3(100f, 50f, 100f) };
            var ground = Terrain.CreateTerrainGameObject(data);
            try
            {
                engine.Terrain = ground.GetComponent<Terrain>();
                Entry.PlaceAsTerrainTree = true;
                Entry.SetFixedScale(2f);
                Settings.Sink = 0.5f;
                ObjectPlacement.Place(engine, new Vector3(50f, 10f, 50f), Vector3.up);

                var trees = engine.Terrain.terrainData.treeInstances;
                Assert.That(trees.Length, Is.EqualTo(1));
                Assert.That(trees[0].position.y * 50f, Is.EqualTo(9f).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(ground);
                Object.DestroyImmediate(data);
            }
        }
    }
}
