using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class SurfaceFilterTests
    {
        private const float Tolerance = 0.1f;

        private LevelDesignerEngine engine;
        private GameObject cube;
        private GameObject sphere;
        private PrefabPalette palette;
        private readonly List<GameObject> grounds = new List<GameObject>();

        private PrefabGenerationSettings Settings => engine.PrefabGeneration;
        private PaletteEntry CubeEntry => palette.Entries[0];
        private PaletteEntry SphereEntry => palette.Entries[1];

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            engine.Randomness.SetFixedSeed(77);

            // Kept far away so they never interfere with surface raycasts.
            cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = new Vector3(0f, -1000f, 0f);
            sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(cube, sphere);
            engine.Palette = palette;

            Settings.AreaRadius = 3f;
            Settings.Density = 20;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(cube);
            Object.DestroyImmediate(sphere);
            Object.DestroyImmediate(palette);
            foreach (var ground in grounds)
                Object.DestroyImmediate(ground);
            grounds.Clear();
        }

        // A large box whose top face passes near the origin, tilted by `slope` degrees around the Z axis.
        private void CreateGround(float slope, Vector3 offset = default, float width = 100f)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.rotation = Quaternion.Euler(0f, 0f, slope);
            ground.transform.position = offset + ground.transform.rotation * new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(width, 1f, 100f);
            grounds.Add(ground);
            Physics.SyncTransforms();
        }

        private static Vector3 Tilted(float degrees) => Quaternion.Euler(0f, 0f, degrees) * Vector3.up;

        private IReadOnlyList<GameObject> Scatter() => ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);

        private static bool IsSphere(GameObject instance) => instance.GetComponent<MeshFilter>().sharedMesh.name == "Sphere";

        [Test]
        public void Area_MaxSlopeSkipsSteepSurfaces()
        {
            CreateGround(40f);

            Settings.MaxSlope = 30f;
            Assert.That(Scatter(), Is.Empty);

            Settings.MaxSlope = 50f;
            Assert.That(Scatter().Count, Is.EqualTo(20));
        }

        [Test]
        public void Area_MinSlopeSkipsFlatSurfaces()
        {
            CreateGround(0f);
            Settings.MinSlope = 20f;

            Assert.That(Scatter(), Is.Empty);
        }

        [Test]
        public void Area_HeightRangeSkipsSurfacesOutsideIt()
        {
            CreateGround(0f);

            Settings.MinHeight = 1f;
            Assert.That(Scatter(), Is.Empty);

            Settings.MinHeight = -1f;
            Settings.MaxHeight = 1f;
            Assert.That(Scatter().Count, Is.EqualTo(20));
        }

        [Test]
        public void EvenSpacing_ReplacesFilteredPoints()
        {
            // Ground at y = 0 for x < 0 and a raised block at y = 2 for x > 0; only the low half is allowed.
            CreateGround(0f, new Vector3(-50f, 0f, 0f));
            CreateGround(0f, new Vector3(50f, 2f, 0f));
            Settings.Distribution = AreaDistribution.EvenSpacing;
            Settings.MinDistance = 0.5f;
            Settings.Density = 10;
            Settings.MaxHeight = 1f;

            var placed = Scatter();

            Assert.That(placed.Count, Is.EqualTo(10));
            Assert.That(placed.All(instance => instance.transform.position.y < 1f), Is.True);
        }

        [Test]
        public void Area_EachPointPicksAmongEntriesThatAcceptIt()
        {
            CreateGround(40f);
            CubeEntry.OverrideSlope = true;
            CubeEntry.MinSlope = 0f;
            CubeEntry.MaxSlope = 10f;

            var placed = Scatter();

            Assert.That(placed.Count, Is.EqualTo(20));
            Assert.That(placed.All(IsSphere), Is.True);
        }

        [Test]
        public void Area_EntryHeightOverrideReplacesEngineRange()
        {
            CreateGround(0f);
            Settings.Density = 40;
            SphereEntry.OverrideHeight = true;
            SphereEntry.MinHeight = 5f;
            SphereEntry.MaxHeight = 10f;

            var placed = Scatter();

            Assert.That(placed.Count, Is.EqualTo(40));
            Assert.That(placed.Any(IsSphere), Is.False);
        }

        [Test]
        public void Single_FilteredPointPlacesNothingAndKeepsTheSeed()
        {
            engine.Randomness.UseFixedSeed = false;
            engine.Randomness.Seed = -1;
            Settings.MaxSlope = 30f;

            Assert.That(ObjectPlacement.IsAllowedAt(engine, Vector3.zero, Tilted(45f)), Is.False);
            Assert.That(ObjectPlacement.Place(engine, Vector3.zero, Tilted(45f)), Is.Null);
            Assert.That(ObjectPlacement.Generate(engine, Vector3.zero, Tilted(45f)), Is.Empty);
            Assert.That(engine.transform.childCount, Is.EqualTo(0));
            Assert.That(engine.Randomness.Seed, Is.EqualTo(-1));

            Assert.That(ObjectPlacement.IsAllowedAt(engine, Vector3.zero, Vector3.up), Is.True);
            Assert.That(ObjectPlacement.Place(engine, Vector3.zero, Vector3.up), Is.Not.Null);
        }

        [Test]
        public void Single_SelectedEntryIsCheckedWithItsOwnFilters()
        {
            CubeEntry.OverrideSlope = true;
            CubeEntry.MaxSlope = 10f;
            engine.SelectedEntryIndex = 0;

            Assert.That(ObjectPlacement.Place(engine, Vector3.zero, Tilted(30f)), Is.Null);

            engine.SelectedEntryIndex = 1;
            Assert.That(ObjectPlacement.Place(engine, Vector3.zero, Tilted(30f)), Is.Not.Null);
        }

        [Test]
        public void Single_WeightedPickOnlyConsidersAcceptingEntries()
        {
            Settings.SingleModePick = SingleModePick.WeightedRandom;
            CubeEntry.OverrideSlope = true;
            CubeEntry.MaxSlope = 10f;

            for (var i = 0; i < 10; i++)
            {
                engine.Randomness.Seed = i;
                Assert.That(IsSphere(ObjectPlacement.Place(engine, Vector3.zero, Tilted(30f))), Is.True);
            }
        }

        [Test]
        public void Single_PrefabWithoutPaletteUsesEngineFilters()
        {
            engine.Palette = null;
            Settings.MinHeight = 1f;

            Assert.That(ObjectPlacement.Place(engine, cube, Vector3.zero, Vector3.up), Is.Null);
            Assert.That(ObjectPlacement.Place(engine, cube, new Vector3(0f, 2f, 0f), Vector3.up), Is.Not.Null);
        }

        [Test]
        public void MaxTilt_LimitsHowFarInstancesLean()
        {
            Settings.AlignToSurfaceNormal = true;
            Settings.MaxTilt = 20f;
            var normal = Tilted(45f);

            var up = ObjectPlacement.Place(engine, Vector3.zero, normal).transform.up;

            Assert.That(Vector3.Angle(up, Vector3.up), Is.EqualTo(20f).Within(Tolerance));
            Assert.That(Vector3.Angle(up, normal), Is.EqualTo(25f).Within(Tolerance));
        }

        [Test]
        public void MaxTilt_NinetyFollowsTheNormal()
        {
            Settings.AlignToSurfaceNormal = true;
            var normal = Tilted(45f);

            var up = ObjectPlacement.Place(engine, Vector3.zero, normal).transform.up;

            Assert.That(Vector3.Angle(up, normal), Is.LessThan(Tolerance));
        }

        [Test]
        public void MaxTilt_AppliesToEntriesThatAlignThemselves()
        {
            Settings.AlignToSurfaceNormal = false;
            Settings.MaxTilt = 10f;
            CubeEntry.Alignment = EntryAlignment.AlignToSurfaceNormal;

            var up = ObjectPlacement.Place(engine, CubeEntry, Vector3.zero, Tilted(45f)).transform.up;

            Assert.That(Vector3.Angle(up, Vector3.up), Is.EqualTo(10f).Within(Tolerance));
        }

        [Test]
        public void AcceptsSurface_RangesWorkInEitherOrder()
        {
            Settings.MinSlope = 50f;
            Settings.MaxSlope = 20f;

            Assert.That(CubeEntry.AcceptsSurface(Settings, Vector3.zero, Tilted(30f)), Is.True);
            Assert.That(CubeEntry.AcceptsSurface(Settings, Vector3.zero, Tilted(60f)), Is.False);
        }

        [Test]
        public void Settings_ClampFilterValues()
        {
            Settings.MaxTilt = 200f;
            Settings.MinSlope = -5f;
            CubeEntry.MaxSlope = 120f;

            Assert.That(Settings.MaxTilt, Is.EqualTo(90f));
            Assert.That(Settings.MinSlope, Is.EqualTo(0f));
            Assert.That(CubeEntry.MaxSlope, Is.EqualTo(90f));
        }
    }
}
