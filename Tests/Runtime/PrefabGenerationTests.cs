using System.Collections;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class PrefabGenerationTests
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
            Random.InitState(1234);

            engine = LevelDesignerEngine.Create();

            // Kept far away so it never interferes with surface raycasts.
            prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefab.name = "Placeable";
            prefab.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(prefab);
            engine.Palette = palette;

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

        [Test]
        public void Place_AlignToSurfaceNormal_RotatesUpToNormal()
        {
            Settings.AlignToSurfaceNormal = true;
            var normal = new Vector3(1f, 1f, 0f).normalized;

            var instance = ObjectPlacement.Place(engine, Vector3.zero, normal);

            Assert.That(Vector3.Angle(instance.transform.up, normal), Is.LessThan(0.1f));
        }

        [Test]
        public void Place_WithoutAlignment_KeepsPrefabRotation()
        {
            prefab.transform.rotation = Quaternion.Euler(0f, 30f, 0f);

            var instance = ObjectPlacement.Place(engine, Vector3.zero, new Vector3(1f, 1f, 0f));

            Assert.That(Quaternion.Angle(instance.transform.rotation, prefab.transform.rotation), Is.LessThan(0.1f));
        }

        [Test]
        public void Place_DefaultSettings_KeepPrefabRotationAndScale()
        {
            prefab.transform.localScale = Vector3.one * 2f;

            var instance = ObjectPlacement.Place(engine, Vector3.zero);

            Assert.That(Quaternion.Angle(instance.transform.rotation, prefab.transform.rotation), Is.LessThan(0.1f));
            Assert.That(instance.transform.localScale, Is.EqualTo(prefab.transform.localScale));
        }

        [Test]
        public void Place_FixedRotationAndScale_AppliesExactValues()
        {
            Settings.SetFixedRotation(30f);
            Settings.SetFixedScale(2f);

            var instance = ObjectPlacement.Place(engine, Vector3.zero);

            Assert.That(Vector3.SignedAngle(Vector3.forward, instance.transform.forward, Vector3.up), Is.EqualTo(30f).Within(Tolerance));
            Assert.That(instance.transform.localScale, Is.EqualTo(prefab.transform.localScale * 2f));
        }

        [Test]
        public void Place_RandomRotation_SpinsAroundUpAxisWithinRange()
        {
            Settings.MinRotation = 10f;
            Settings.MaxRotation = 20f;

            for (var i = 0; i < 20; i++)
            {
                var instance = ObjectPlacement.Place(engine, Vector3.zero);

                var angle = Vector3.SignedAngle(Vector3.forward, instance.transform.forward, Vector3.up);
                Assert.That(Vector3.Angle(instance.transform.up, Vector3.up), Is.LessThan(0.1f));
                Assert.That(angle, Is.InRange(10f - Tolerance, 20f + Tolerance));
            }
        }

        [Test]
        public void Place_RandomScale_IsUniformAndWithinRange()
        {
            prefab.transform.localScale = Vector3.one * 2f;
            Settings.MinScale = 0.5f;
            Settings.MaxScale = 1.5f;

            for (var i = 0; i < 20; i++)
            {
                var scale = ObjectPlacement.Place(engine, Vector3.zero).transform.localScale;

                Assert.That(scale.x, Is.InRange(1f - Tolerance, 3f + Tolerance));
                Assert.That(scale.y, Is.EqualTo(scale.x).Within(Tolerance));
                Assert.That(scale.z, Is.EqualTo(scale.x).Within(Tolerance));
            }
        }

        [Test]
        public void PlaceInArea_PlacesDensityInstancesOnSurfaceWithinRadius()
        {
            Settings.AreaRadius = 3f;
            Settings.Density = 25;
            var center = new Vector3(5f, 0f, 5f);

            var placed = ObjectPlacement.PlaceInArea(engine, center, Vector3.up);

            Assert.That(placed, Has.Count.EqualTo(25));
            foreach (var instance in placed)
            {
                var position = instance.transform.position;
                Assert.That(instance.transform.parent, Is.EqualTo(engine.transform));
                Assert.That(position.y, Is.EqualTo(0f).Within(Tolerance));
                Assert.That(Vector3.Distance(position, center), Is.LessThanOrEqualTo(3f + Tolerance));
            }
        }

        [Test]
        public void PlaceInArea_WithoutSurface_SkipsPoints()
        {
            var placed = ObjectPlacement.PlaceInArea(engine, new Vector3(500f, 0f, 500f), Vector3.up);

            Assert.That(placed, Is.Empty);
        }

        [Test]
        public void Generate_FollowsMode()
        {
            Settings.Density = 7;

            Settings.Mode = PlacementMode.Single;
            Assert.That(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up).Count, Is.EqualTo(1));

            Settings.Mode = PlacementMode.Area;
            Assert.That(ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up).Count, Is.EqualTo(7));
        }

        [Test]
        public void TryGetSurfacePoint_IgnorePlacedObjects_SkipsEngineChildren()
        {
            // A unit cube resting on the ground: its top face is at y = 1.
            ObjectPlacement.Place(engine, new Vector3(0f, 0.5f, 0f));
            Physics.SyncTransforms();
            var ray = new Ray(new Vector3(0f, 10f, 0f), Vector3.down);

            Settings.IgnorePlacedObjects = true;
            Assert.That(ObjectPlacement.TryGetSurfacePoint(engine, ray, out var groundHit), Is.True);
            Assert.That(groundHit.collider.gameObject, Is.EqualTo(ground));

            Settings.IgnorePlacedObjects = false;
            Assert.That(ObjectPlacement.TryGetSurfacePoint(engine, ray, out var placedHit), Is.True);
            Assert.That(placedHit.point.y, Is.EqualTo(1f).Within(Tolerance));
        }

        [UnityTest]
        public IEnumerator ClearPlaced_DestroysAllPlacedObjects()
        {
            Settings.Density = 4;
            ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            ObjectPlacement.Place(engine, Vector3.zero);

            Assert.That(ObjectPlacement.ClearPlaced(engine), Is.EqualTo(5));

            // Play mode destroys objects at the end of the frame.
            yield return null;
            Assert.That(engine.transform.childCount, Is.EqualTo(0));
            Assert.That(engine != null, Is.True);
        }

        [Test]
        public void Settings_ClampInvalidValues()
        {
            Settings.Density = 0;
            Settings.AreaRadius = -1f;
            Settings.MinRotation = -500f;

            Assert.That(Settings.Density, Is.EqualTo(1));
            Assert.That(Settings.AreaRadius, Is.GreaterThan(0f));
            Assert.That(Settings.MinRotation, Is.EqualTo(-180f));
        }
    }
}
