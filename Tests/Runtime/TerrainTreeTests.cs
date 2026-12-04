using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Areas;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class TerrainTreeTests
    {
        private const float Side = 100f;

        private LevelDesignerEngine engine;
        private Terrain terrain;
        private TerrainData data;
        private GameObject pine;
        private GameObject rock;
        private PrefabPalette palette;

        private PaletteEntry Pine => palette.Entries[0];
        private PaletteEntry Rock => palette.Entries[1];
        private PrefabGenerationSettings Settings => engine.PrefabGeneration;
        private Vector3 Center => new Vector3(Side / 2f, 0f, Side / 2f);

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            engine.Randomness.SetFixedSeed(7);

            data = new TerrainData { heightmapResolution = 33, size = new Vector3(Side, 20f, Side) };
            var heights = new float[33, 33];
            for (var y = 0; y < 33; y++)
            for (var x = 0; x < 33; x++)
                heights[y, x] = 0.25f; // flat ground 5 m up
            data.SetHeights(0, 0, heights);
            terrain = Terrain.CreateTerrainGameObject(data).GetComponent<Terrain>();
            engine.Terrain = terrain;

            // Kept far below so they never interfere with surface raycasts.
            pine = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pine.transform.position = new Vector3(0f, -1000f, 0f);
            rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.transform.position = new Vector3(0f, -1000f, 0f);

            palette = PrefabPalette.Create(pine, rock);
            Pine.PlaceAsTerrainTree = true;
            Rock.Enabled = false;
            engine.Palette = palette;

            Settings.Mode = PlacementMode.Area;
            Settings.AreaRadius = 20f;
            Settings.Density = 25;
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            var runtimeData = terrain.terrainData;
            Object.DestroyImmediate(terrain.gameObject);
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(pine);
            Object.DestroyImmediate(rock);
            Object.DestroyImmediate(palette);
            if (runtimeData != data)
                Object.DestroyImmediate(runtimeData);
            Object.DestroyImmediate(data);
        }

        private IReadOnlyList<GameObject> Scatter() => ObjectPlacement.PlaceInArea(engine, Center + Vector3.up * 5f, Vector3.up);

        private TreeInstance[] Trees => terrain.terrainData.treeInstances;

        private Vector3 World(TreeInstance tree) => terrain.transform.position + Vector3.Scale(tree.position, terrain.terrainData.size);

        [Test]
        public void ATreeEntry_BecomesTerrainTreesInsteadOfObjects()
        {
            var placed = Scatter();

            Assert.That(placed, Is.Empty);
            Assert.That(engine.transform.childCount, Is.Zero);
            Assert.That(Trees.Length, Is.EqualTo(25));
            Assert.That(TerrainTrees.Count(engine), Is.EqualTo(25));
            Assert.That(terrain.terrainData.treePrototypes.Single().prefab, Is.EqualTo(pine));
            foreach (var tree in Trees)
            {
                Assert.That(World(tree).y, Is.EqualTo(5f).Within(0.1f));
                Assert.That(Vector2.Distance(new Vector2(World(tree).x, World(tree).z), new Vector2(Center.x, Center.z)), Is.LessThanOrEqualTo(20.1f));
            }
        }

        [Test]
        public void TreesAndObjects_ShareTheDensity()
        {
            Rock.Enabled = true;

            var placed = Scatter();

            Assert.That(placed.Count, Is.GreaterThan(0));
            Assert.That(Trees.Length, Is.GreaterThan(0));
            Assert.That(placed.Count + Trees.Length, Is.EqualTo(25));
        }

        [Test]
        public void ASecondCall_AddsToTheSamePrototype()
        {
            Scatter();
            Scatter();

            Assert.That(Trees.Length, Is.EqualTo(50));
            Assert.That(terrain.terrainData.treePrototypes.Length, Is.EqualTo(1));
        }

        [Test]
        public void TheSameFixedSeed_GivesTheSameTrees()
        {
            Pine.OverrideRotation = true;
            Pine.OverrideScale = true;
            Scatter();
            var first = Trees.Select(tree => (World(tree), tree.rotation, tree.widthScale)).ToList();

            TerrainTrees.Clear(engine);
            Scatter();

            Assert.That(Trees.Select(tree => (World(tree), tree.rotation, tree.widthScale)), Is.EquivalentTo(first));
        }

        [Test]
        public void ScalePerAxis_SetsWidthFromXAndHeightFromY()
        {
            Pine.OverrideScale = true;
            Pine.ScalePerAxis = true;
            Pine.MinAxisScale = new Vector3(1f, 3f, 1f);
            Pine.MaxAxisScale = new Vector3(2f, 4f, 2f);

            Scatter();

            foreach (var tree in Trees)
            {
                Assert.That(tree.widthScale, Is.InRange(1f, 2f));
                Assert.That(tree.heightScale, Is.InRange(3f, 4f));
            }
        }

        [Test]
        public void ScalePerAxis_ScalesEachAxisOfAnObject()
        {
            Pine.Enabled = false;
            Rock.Enabled = true;
            Rock.OverrideScale = true;
            Rock.ScalePerAxis = true;
            Rock.MinAxisScale = new Vector3(1f, 3f, 5f);
            Rock.MaxAxisScale = new Vector3(2f, 4f, 6f);

            var placed = Scatter();

            Assert.That(placed, Is.Not.Empty);
            foreach (var instance in placed)
            {
                Assert.That(instance.transform.localScale.x, Is.InRange(1f, 2f));
                Assert.That(instance.transform.localScale.y, Is.InRange(3f, 4f));
                Assert.That(instance.transform.localScale.z, Is.InRange(5f, 6f));
            }
        }

        [Test]
        public void TheMaxCount_LimitsTrees()
        {
            Pine.LimitCount = true;
            Pine.MaxCount = 6;

            Scatter();

            Assert.That(Trees.Length, Is.EqualTo(6));
        }

        [Test]
        public void SurfaceFilters_ApplyToTrees()
        {
            Pine.OverrideHeight = true;
            Pine.MinHeight = 8f;
            Pine.MaxHeight = 20f;

            Scatter();

            Assert.That(Trees, Is.Empty);
        }

        [Test]
        public void TiltLimits_DontRejectTrees()
        {
            Settings.AlignToSurfaceNormal = true;
            Settings.MaxTilt = 0f;
            Settings.TiltFallback = TiltFallback.DontPlace;

            Scatter();

            Assert.That(Trees.Length, Is.EqualTo(25));
        }

        [Test]
        public void ATree_IsNotPlacedOnAnotherCollider()
        {
            var platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.transform.position = Center + Vector3.up * 10f;
            platform.transform.localScale = new Vector3(60f, 1f, 60f);
            Physics.SyncTransforms();

            ObjectPlacement.PlaceInArea(engine, Center + Vector3.up * 11f, Vector3.up);
            Object.DestroyImmediate(platform);

            Assert.That(Trees, Is.Empty);
        }

        [Test]
        public void ASinglePlacement_AddsOneTreeAndReturnsNull()
        {
            var instance = ObjectPlacement.Place(engine, Pine, Center + Vector3.up * 5f, Vector3.up);

            Assert.That(instance == null, Is.True);
            Assert.That(Trees.Length, Is.EqualTo(1));
        }

        [Test]
        public void ASinglePlacement_OutsideTheTerrain_PlacesNothing()
        {
            ObjectPlacement.Place(engine, Pine, new Vector3(-50f, 0f, -50f), Vector3.up);

            Assert.That(Trees, Is.Empty);
        }

        [Test]
        public void BlockedAreas_KeepTreesOut()
        {
            engine.BlockedAreas.Add(new BlockedArea("Camp", Area.Circle(Vector2.zero, 10f)));

            Scatter();

            Assert.That(Trees, Is.Not.Empty);
            foreach (var tree in Trees)
                Assert.That(engine.IsBlockedAt(World(tree)), Is.False);
        }

        [Test]
        public void ClearPlaced_RemovesOurTreesAndKeepsOthers()
        {
            var painted = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            terrain.terrainData.treePrototypes = new[] { new TreePrototype { prefab = painted } };
            terrain.terrainData.SetTreeInstances(new[] { new TreeInstance { position = Vector3.one * 0.5f, widthScale = 1f, heightScale = 1f } }, false);
            Scatter();

            var removed = ObjectPlacement.ClearPlaced(engine);

            Assert.That(removed, Is.EqualTo(25));
            Assert.That(Trees.Length, Is.EqualTo(1));
            Assert.That(terrain.terrainData.treePrototypes[Trees[0].prototypeIndex].prefab, Is.EqualTo(painted));
            Object.DestroyImmediate(painted);
        }

        [Test]
        public void SpacedRandom_KeepsInstancesApart_AndFillsTheDensity()
        {
            Settings.Distribution = AreaDistribution.SpacedRandom;
            Settings.MinDistance = 6f;
            Settings.Density = 8;

            Scatter();

            Assert.That(Trees.Length, Is.EqualTo(8));
            var positions = Trees.Select(World).ToList();
            for (var i = 0; i < positions.Count; i++)
            for (var j = i + 1; j < positions.Count; j++)
                Assert.That(Vector3.Distance(positions[i], positions[j]), Is.GreaterThanOrEqualTo(5.99f));
        }

        [Test]
        public void SpacedRandom_StopsWhenNothingMoreFits()
        {
            Settings.Distribution = AreaDistribution.SpacedRandom;
            Settings.MinDistance = 100f;

            Scatter();

            Assert.That(Trees.Length, Is.EqualTo(1));
        }

        [Test]
        public void SpacedRandom_RespectsCountLimits()
        {
            Settings.Distribution = AreaDistribution.SpacedRandom;
            Settings.MinDistance = 2f;
            Pine.LimitCount = true;
            Pine.MinCount = 3;
            Pine.MaxCount = 5;

            Scatter();

            Assert.That(Trees.Length, Is.EqualTo(5));
        }

        [Test]
        public void InPlayMode_TheTerrainDataAssetIsNotModified()
        {
            if (!Application.isPlaying)
                Assert.Ignore("Play mode only.");

            Scatter();

            Assert.That(data.treeInstanceCount, Is.Zero);
            Assert.That(terrain.terrainData, Is.Not.EqualTo(data));
        }
    }
}
