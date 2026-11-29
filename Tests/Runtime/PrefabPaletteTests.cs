using System;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class PrefabPaletteTests
    {
        private const float Tolerance = 1e-3f;

        private LevelDesignerEngine engine;
        private GameObject prefabA;
        private GameObject prefabB;
        private GameObject ground;
        private PrefabPalette palette;

        private PrefabGenerationSettings Settings => engine.PrefabGeneration;

        [SetUp]
        public void SetUp()
        {
            Random.InitState(1234);

            engine = LevelDesignerEngine.Create();

            // Kept far away so they never interfere with surface raycasts.
            prefabA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefabA.name = "A";
            prefabA.transform.position = new Vector3(0f, -1000f, 0f);
            prefabB = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            prefabB.name = "B";
            prefabB.transform.position = new Vector3(0f, -1000f, 0f);

            palette = PrefabPalette.Create(prefabA, prefabB);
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
            Object.DestroyImmediate(prefabA);
            Object.DestroyImmediate(prefabB);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(palette);
        }

        private static bool IsInstanceOf(GameObject instance, GameObject prefab) => instance.name.StartsWith(prefab.name);

        [Test]
        public void PickWeighted_SkipsDisabledZeroWeightAndMissingPrefabs()
        {
            palette.Entries[0].Enabled = false;
            palette.Entries[1].Weight = 0f;
            palette.Add(null);
            var valid = palette.Add(prefabB);

            for (var i = 0; i < 50; i++)
                Assert.That(palette.PickWeighted(), Is.SameAs(valid));
        }

        [Test]
        public void PickWeighted_FollowsWeights()
        {
            palette.Entries[0].Weight = 3f;
            palette.Entries[1].Weight = 1f;

            var picksOfA = Enumerable.Range(0, 4000).Count(_ => palette.PickWeighted() == palette.Entries[0]);

            Assert.That(picksOfA / 4000f, Is.EqualTo(0.75f).Within(0.05f));
        }

        [Test]
        public void PickWeighted_WithoutPickableEntries_Throws()
        {
            palette.Entries[0].Enabled = false;
            palette.Entries[1].Weight = 0f;

            Assert.That(palette.HasPickableEntries, Is.False);
            Assert.Throws<InvalidOperationException>(() => palette.PickWeighted());
        }

        [Test]
        public void SelectedEntry_OutOfRange_IsNull()
        {
            engine.SelectedEntryIndex = 5;

            Assert.That(engine.SelectedEntry, Is.Null);
        }

        [Test]
        public void Place_SingleSelectedEntry_PlacesSelectedEvenWithZeroWeight()
        {
            Settings.SingleModePick = SingleModePick.SelectedEntry;
            engine.SelectedEntryIndex = 1;
            palette.Entries[1].Weight = 0f;

            for (var i = 0; i < 10; i++)
                Assert.That(IsInstanceOf(ObjectPlacement.Place(engine, Vector3.zero), prefabB), Is.True);
        }

        [Test]
        public void Place_SingleWeightedRandom_PicksByWeight()
        {
            Settings.SingleModePick = SingleModePick.WeightedRandom;
            engine.SelectedEntryIndex = 0;
            palette.Entries[0].Weight = 0f;

            for (var i = 0; i < 10; i++)
                Assert.That(IsInstanceOf(ObjectPlacement.Place(engine, Vector3.zero), prefabB), Is.True);
        }

        [Test]
        public void Place_DisabledSelectedEntry_Throws()
        {
            palette.Entries[0].Enabled = false;

            Assert.That(ObjectPlacement.CanGenerate(engine, out var problem), Is.False);
            Assert.That(problem, Is.Not.Empty);
            Assert.Throws<InvalidOperationException>(() => ObjectPlacement.Place(engine, Vector3.zero));
        }

        [Test]
        public void Place_EntryOverrides_ReplaceEngineSettings()
        {
            Settings.AlignToSurfaceNormal = true;
            Settings.MinRotation = -90f;
            Settings.MaxRotation = -80f;
            Settings.MinScale = 0.5f;
            Settings.MaxScale = 0.6f;

            var entry = palette.Entries[0];
            entry.Alignment = EntryAlignment.KeepUpright;
            entry.OverrideRotation = true;
            entry.MinRotation = 40f;
            entry.MaxRotation = 50f;
            entry.SetFixedScale(1f);

            var instance = ObjectPlacement.Place(engine, entry, Vector3.zero, new Vector3(1f, 1f, 0f));

            Assert.That(Vector3.Angle(instance.transform.up, Vector3.up), Is.LessThan(0.1f));
            Assert.That(Vector3.SignedAngle(Vector3.forward, instance.transform.forward, Vector3.up), Is.InRange(40f - Tolerance, 50f + Tolerance));
            Assert.That(instance.transform.localScale, Is.EqualTo(prefabA.transform.localScale));
        }

        [Test]
        public void Place_OverrideToggle_AppliesEntryRangeWithoutOtherSettings()
        {
            // Turning an override on is enough: its default range applies straight away.
            var entry = palette.Entries[0];
            entry.OverrideScale = true;

            for (var i = 0; i < 20; i++)
            {
                var scale = ObjectPlacement.Place(engine, entry, Vector3.zero, Vector3.up).transform.localScale.x;
                Assert.That(scale, Is.InRange(entry.MinScale - Tolerance, entry.MaxScale + Tolerance));
            }
        }

        [Test]
        public void Place_EntryAlignToSurfaceNormal_OverridesEngine()
        {
            Settings.AlignToSurfaceNormal = false;
            var entry = palette.Entries[0];
            entry.Alignment = EntryAlignment.AlignToSurfaceNormal;
            var normal = new Vector3(1f, 1f, 0f).normalized;

            var instance = ObjectPlacement.Place(engine, entry, Vector3.zero, normal);

            Assert.That(Vector3.Angle(instance.transform.up, normal), Is.LessThan(0.1f));
        }

        [Test]
        public void SetFixedRotation_TurnsOverrideOnWithEqualRange()
        {
            var entry = palette.Entries[0];

            entry.SetFixedRotation(400f);

            Assert.That(entry.OverrideRotation, Is.True);
            Assert.That(entry.MinRotation, Is.EqualTo(180f));
            Assert.That(entry.MaxRotation, Is.EqualTo(180f));
        }

        [Test]
        public void Place_EntryWithoutOverrides_InheritsEngineSettings()
        {
            Settings.AlignToSurfaceNormal = true;
            var normal = new Vector3(1f, 1f, 0f).normalized;

            var instance = ObjectPlacement.Place(engine, palette.Entries[0], Vector3.zero, normal);

            Assert.That(Vector3.Angle(instance.transform.up, normal), Is.LessThan(0.1f));
        }

        [Test]
        public void PlaceInArea_MixesEntriesByWeight()
        {
            Settings.Density = 100;

            var placed = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);

            Assert.That(placed, Has.Count.EqualTo(100));
            Assert.That(placed.Any(instance => IsInstanceOf(instance, prefabA)), Is.True);
            Assert.That(placed.Any(instance => IsInstanceOf(instance, prefabB)), Is.True);
        }

        [Test]
        public void Place_PrefabWithoutPalette_AppliesEngineSettings()
        {
            engine.Palette = null;
            Settings.AlignToSurfaceNormal = true;
            var normal = new Vector3(1f, 1f, 0f).normalized;

            var instance = ObjectPlacement.Place(engine, prefabA, Vector3.zero, normal);

            Assert.That(IsInstanceOf(instance, prefabA), Is.True);
            Assert.That(Vector3.Angle(instance.transform.up, normal), Is.LessThan(0.1f));
        }

        [Test]
        public void PlaceInArea_PrefabWithoutPalette_PlacesOnlyThatPrefab()
        {
            engine.Palette = null;
            Settings.Density = 5;

            var placed = ObjectPlacement.PlaceInArea(engine, prefabB, Vector3.zero, Vector3.up);

            Assert.That(placed, Has.Count.EqualTo(5));
            Assert.That(placed.All(instance => IsInstanceOf(instance, prefabB)), Is.True);
        }

        [Test]
        public void Spawn_UsesExactRotationAndIgnoresSettings()
        {
            Settings.MinScale = 2f;
            Settings.MaxScale = 3f;
            var rotation = Quaternion.Euler(10f, 20f, 30f);

            var instance = ObjectPlacement.Spawn(engine, prefabA, Vector3.one, rotation);

            Assert.That(instance.transform.parent, Is.EqualTo(engine.transform));
            Assert.That(Quaternion.Angle(instance.transform.rotation, rotation), Is.LessThan(0.1f));
            Assert.That(instance.transform.localScale, Is.EqualTo(prefabA.transform.localScale));
        }

        [Test]
        public void CanGenerate_ReportsMissingPalette()
        {
            engine.Palette = null;

            Assert.That(ObjectPlacement.CanGenerate(engine, out var problem), Is.False);
            Assert.That(problem, Is.Not.Empty);
            Assert.Throws<InvalidOperationException>(() => ObjectPlacement.Generate(engine, Vector3.zero, Vector3.up));
        }

        [Test]
        public void CanGenerate_AreaModeIgnoresSelection()
        {
            Settings.Mode = PlacementMode.Area;
            engine.SelectedEntryIndex = 5;

            Assert.That(ObjectPlacement.CanGenerate(engine, out _), Is.True);
        }
    }
}
