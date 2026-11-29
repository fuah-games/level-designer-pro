using System;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class ObjectPlacementTests
    {
        private LevelDesignerEngine engine;
        private GameObject prefab;
        private PrefabPalette palette;

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefab.name = "Placeable";
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(engine.gameObject);
            UnityEngine.Object.DestroyImmediate(prefab);
            if (palette != null)
                UnityEngine.Object.DestroyImmediate(palette);
        }

        [Test]
        public void Create_AddsEngineWithDefaultName()
        {
            Assert.That(engine.name, Is.EqualTo(LevelDesignerEngine.DefaultName));
        }

        [Test]
        public void Place_ParentsInstanceUnderEngineAtPosition()
        {
            palette = PrefabPalette.Create(prefab);
            engine.Palette = palette;
            var position = new Vector3(1f, 2f, 3f);

            var instance = ObjectPlacement.Place(engine, position);

            Assert.That(instance.transform.parent, Is.EqualTo(engine.transform));
            Assert.That(instance.transform.position, Is.EqualTo(position));
        }

        [Test]
        public void Place_WithoutPalette_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => ObjectPlacement.Place(engine, Vector3.zero));
        }

        [Test]
        public void TryGetSurfacePoint_HitsCollider()
        {
            prefab.transform.position = new Vector3(0f, 0f, 5f);
            Physics.SyncTransforms();

            var hit = ObjectPlacement.TryGetSurfacePoint(new Ray(Vector3.zero, Vector3.forward), out var hitInfo);

            Assert.That(hit, Is.True);
            Assert.That(hitInfo.collider.gameObject, Is.EqualTo(prefab));
        }
    }
}
