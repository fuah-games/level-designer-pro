using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class SurfaceLayersTests
    {
        // Two layers for the test; any unnamed layer index works.
        private const int GroundLayer = 8;
        private const int WaterLayer = 9;

        private LevelDesignerEngine engine;
        private GameObject ground;
        private GameObject water;
        private GameObject prefab;
        private PrefabPalette palette;

        private PrefabGenerationSettings Settings => engine.PrefabGeneration;

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            engine.Randomness.SetFixedSeed(3);

            // The ground, with its top at y = 0.
            ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(100f, 1f, 100f);
            ground.layer = GroundLayer;

            // A "water plane" with a normal collider, above the ground, with its top at y = 2.1.
            water = GameObject.CreatePrimitive(PrimitiveType.Cube);
            water.transform.position = new Vector3(0f, 2f, 0f);
            water.transform.localScale = new Vector3(100f, 0.2f, 100f);
            water.layer = WaterLayer;
            Physics.SyncTransforms();

            prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefab.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(prefab);
            engine.Palette = palette;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(water);
            Object.DestroyImmediate(prefab);
            Object.DestroyImmediate(palette);
        }

        private static Ray FromAbove() => new Ray(new Vector3(0f, 10f, 0f), Vector3.down);

        private static LayerMask Layers(params int[] layers) => layers.Aggregate(0, (mask, layer) => mask | (1 << layer));

        [Test]
        public void ByDefault_EveryLayerCountsAsGround_SoAPlaneAboveTheGroundIsHit()
        {
            Assert.That(Settings.SurfaceLayers.value, Is.EqualTo(~0), "Everything");

            Assert.That(ObjectPlacement.TryGetSurfacePoint(engine, FromAbove(), out var hit), Is.True);
            Assert.That(hit.point.y, Is.EqualTo(2.1f).Within(0.01f), "the plane is hit first: this is the problem the setting solves");
        }

        [Test]
        public void SurfaceLayers_LetsTheRayPassThroughALayerYouLeaveOut()
        {
            foreach (var ignorePlaced in new[] { true, false })
            {
                Settings.IgnorePlacedObjects = ignorePlaced;
                Settings.SurfaceLayers = Layers(GroundLayer);

                Assert.That(ObjectPlacement.TryGetSurfacePoint(engine, FromAbove(), out var hit), Is.True, $"ignorePlaced {ignorePlaced}");
                Assert.That(hit.point.y, Is.EqualTo(0f).Within(0.01f), $"the ground below the plane is found (ignorePlaced {ignorePlaced})");
                Assert.That(hit.collider.gameObject, Is.SameAs(ground));
            }
        }

        [Test]
        public void SurfaceLayers_WithNoLayerCheckedFindsNothing()
        {
            foreach (var ignorePlaced in new[] { true, false })
            {
                Settings.IgnorePlacedObjects = ignorePlaced;
                Settings.SurfaceLayers = 0;

                Assert.That(ObjectPlacement.TryGetSurfacePoint(engine, FromAbove(), out _), Is.False, $"ignorePlaced {ignorePlaced}");
            }
        }

        [Test]
        public void ACallersOwnLayerMask_IsCombinedWithTheEnginesSurfaceLayers()
        {
            Settings.SurfaceLayers = Layers(WaterLayer);

            // The caller allows only the ground layer, the engine only the water layer: nothing is allowed by both.
            Assert.That(ObjectPlacement.TryGetSurfacePoint(engine, FromAbove(), out _, ObjectPlacement.DefaultMaxDistance, 1 << GroundLayer), Is.False);
            // Both allow the water layer.
            Assert.That(ObjectPlacement.TryGetSurfacePoint(engine, FromAbove(), out var hit, ObjectPlacement.DefaultMaxDistance, 1 << WaterLayer), Is.True);
            Assert.That(hit.point.y, Is.EqualTo(2.1f).Within(0.01f));
        }

        [Test]
        public void Area_PlacesOnTheGround_WhenThePlaneIsLeftOut()
        {
            Settings.Mode = PlacementMode.Area;
            Settings.AreaRadius = 3f;
            Settings.Density = 15;

            var onPlane = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            Assert.That(onPlane.Count, Is.GreaterThan(0));
            Assert.That(onPlane.All(p => p.transform.position.y > 1.5f), Is.True, "by default everything lands on the plane");

            ObjectPlacement.ClearPlaced(engine);
            Settings.SurfaceLayers = Layers(GroundLayer);
            var onGround = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);

            Assert.That(onGround.Count, Is.GreaterThan(0));
            Assert.That(onGround.All(p => Mathf.Abs(p.transform.position.y) < 0.01f), Is.True, "with the plane's layer unchecked, everything lands on the ground");
        }

        [Test]
        public void Generate_AlsoRespectsTheSurfaceLayers()
        {
            Settings.Mode = PlacementMode.Area;
            Settings.AreaRadius = 3f;
            Settings.Density = 10;
            Settings.SurfaceLayers = Layers(GroundLayer);

            var placed = ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up);

            Assert.That(placed.Count, Is.GreaterThan(0));
            Assert.That(placed.All(p => Mathf.Abs(p.transform.position.y) < 0.01f), Is.True);
        }

        [Test]
        public void ThePlainRaycastWithoutAnEngine_IsUnchanged()
        {
            Settings.SurfaceLayers = Layers(GroundLayer);

            Assert.That(ObjectPlacement.TryGetSurfacePoint(FromAbove(), out var hit), Is.True);
            Assert.That(hit.point.y, Is.EqualTo(2.1f).Within(0.01f), "only the engine-aware overload uses the engine's setting");
        }
    }
}
