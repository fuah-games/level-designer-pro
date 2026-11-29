using System.Collections.Generic;
using System.Linq;
using FuahGames.LevelDesignerPro.Areas;
using FuahGames.LevelDesignerPro.Placement;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class AreaTests
    {
        [Test]
        public void ADisabledArea_FlattensAndBlocksNothing()
        {
            var area = new BlockedArea("off", Area.Circle(Vector2.zero, 60f), 0.9f) { Enabled = false };
            var areas = new[] { area };
            var size = new Vector3(200f, 50f, 200f);
            var context = new HeightContext(33, size, 0f, areas);

            Assert.That(area.Clone().Enabled, Is.False);
            Assert.That(context.IsBlocked(16, 16), Is.False);
            Assert.That(System.Array.IndexOf(context.BlockedMask(), true), Is.EqualTo(-1));

            var profile = TerrainProfile.Create(TerrainTemplate.Archipelago);
            var islands = new ArchipelagoMaskLayer();
            Assert.That(islands.PlanIslands(new SeededRandom(3), size, areas), Is.EqualTo(islands.PlanIslands(new SeededRandom(3), size)));
            var without = TerrainGeneration.GenerateHeights(profile, 33, size, new SeededRandom(3));
            var with = TerrainGeneration.GenerateHeights(profile, 33, size, new SeededRandom(3), ExecutionMode.Managed, areas);
            Assert.That(with, Is.EqualTo(without));
            Object.DestroyImmediate(profile);

            var engine = LevelDesignerEngine.Create();
            var terrain = new GameObject("t").AddComponent<Terrain>();
            var data = new TerrainData { heightmapResolution = 33, size = size };
            terrain.terrainData = data;
            engine.Terrain = terrain;
            engine.BlockedAreas.Add(area);
            var middle = new Vector3(100f, 0f, 100f);
            Assert.That(engine.IsBlockedAt(middle), Is.False);
            area.Enabled = true;
            Assert.That(engine.IsBlockedAt(middle), Is.True);
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(terrain.gameObject);
            Object.DestroyImmediate(data);
        }

        [Test]
        public void Circle_SignedDistance_IsNegativeInside_ZeroOnTheEdge_PositiveOutside()
        {
            var area = Area.Circle(new Vector2(10f, -5f), 20f);

            Assert.That(area.SignedDistance(new Vector2(10f, -5f)), Is.EqualTo(-20f).Within(1e-4f));
            Assert.That(area.SignedDistance(new Vector2(30f, -5f)), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(area.SignedDistance(new Vector2(40f, -5f)), Is.EqualTo(10f).Within(1e-4f));
            Assert.That(area.Contains(new Vector2(15f, 0f)), Is.True);
            Assert.That(area.Contains(new Vector2(40f, -5f)), Is.False);
        }

        [Test]
        public void Rectangle_SignedDistance_ForInsideSidesAndCorners()
        {
            var area = Area.Rectangle(Vector2.zero, new Vector2(40f, 20f)); // half 20 x 10

            Assert.That(area.SignedDistance(Vector2.zero), Is.EqualTo(-10f).Within(1e-4f), "the nearest side is 10 m away");
            Assert.That(area.SignedDistance(new Vector2(20f, 0f)), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(area.SignedDistance(new Vector2(30f, 0f)), Is.EqualTo(10f).Within(1e-4f), "beside a side");
            Assert.That(area.SignedDistance(new Vector2(30f, 20f)), Is.EqualTo(Mathf.Sqrt(200f)).Within(1e-3f), "off a corner");
            Assert.That(area.Contains(new Vector2(19f, -9f)), Is.True);
            Assert.That(area.Contains(new Vector2(21f, 0f)), Is.False);
        }

        [Test]
        public void Influence_IsOneInside_FadesOutsideOverTheFeather_AndZeroBeyond()
        {
            var area = Area.Circle(Vector2.zero, 50f, feather: 40f);

            Assert.That(area.Influence(new Vector2(10f, 0f)), Is.EqualTo(1f));
            Assert.That(area.Influence(new Vector2(50f, 0f)), Is.EqualTo(1f), "the edge itself is fully covered");
            Assert.That(area.Influence(new Vector2(70f, 0f)), Is.EqualTo(0.5f).Within(1e-4f), "half way across the feather");
            Assert.That(area.Influence(new Vector2(90f, 0f)), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(area.Influence(new Vector2(500f, 0f)), Is.EqualTo(0f));

            area.Feather = 0f;
            Assert.That(area.Influence(new Vector2(50.5f, 0f)), Is.EqualTo(0f), "no feather: a hard edge");
        }

        [Test]
        public void SettingsAreClamped()
        {
            var area = new Area { Radius = -4f, Feather = -1f, Size = new Vector2(-3f, 8f) };
            Assert.That(area.Radius, Is.EqualTo(0f));
            Assert.That(area.Feather, Is.EqualTo(0f));
            Assert.That(area.Size, Is.EqualTo(new Vector2(0f, 8f)));

            var blocked = new BlockedArea { Height = 4f, Name = null };
            Assert.That(blocked.Height, Is.EqualTo(1f));
            Assert.That(blocked.Name, Is.EqualTo(string.Empty));
            Assert.That(new BlockedArea { Area = null }.Area, Is.Not.Null);
        }

        [Test]
        public void Clone_SharesNothing()
        {
            var blocked = new BlockedArea("Boat", Area.Circle(new Vector2(1f, 2f), 30f, 10f), 0.2f);
            var copy = blocked.Clone();
            copy.Area.Radius = 99f;
            copy.Name = "Other";

            Assert.That(blocked.Area.Radius, Is.EqualTo(30f));
            Assert.That(blocked.Name, Is.EqualTo("Boat"));
            Assert.That(copy.Height, Is.EqualTo(0.2f));
        }

        [Test]
        public void HeightContext_OffsetsAreMetersFromTheCenter()
        {
            var context = new HeightContext(11, new Vector3(100f, 10f, 200f), 0.1f);

            Assert.That(context.OffsetFromCenter(5, 5), Is.EqualTo(Vector2.zero));
            Assert.That(context.OffsetFromCenter(0, 0), Is.EqualTo(new Vector2(-50f, -100f)));
            Assert.That(context.OffsetFromCenter(10, 10), Is.EqualTo(new Vector2(50f, 100f)));
            Assert.That(context.BlockedAreas, Is.Empty);
            Assert.That(context.IsBlocked(5, 5), Is.False);

            var blocked = new HeightContext(11, new Vector3(100f, 10f, 200f), 0.1f, new[] { new BlockedArea("a", Area.Circle(Vector2.zero, 15f)) });
            Assert.That(blocked.IsBlocked(5, 5), Is.True);
            Assert.That(blocked.IsBlocked(0, 0), Is.False);
        }
    }

    public class BlockedAreaTests
    {
        private const int Resolution = 129;
        private static readonly Vector3 Size = new Vector3(600f, 120f, 600f);

        private TerrainProfile profile;
        private LevelDesignerEngine engine;
        private GameObject terrainObject;
        private TerrainData data;
        private GameObject cube;
        private PrefabPalette palette;
        private readonly List<GameObject> grounds = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            if (profile != null)
                Object.DestroyImmediate(profile);
            if (engine != null)
                Object.DestroyImmediate(engine.gameObject);
            if (terrainObject != null)
                Object.DestroyImmediate(terrainObject);
            if (data != null)
                Object.DestroyImmediate(data);
            if (cube != null)
                Object.DestroyImmediate(cube);
            if (palette != null)
                Object.DestroyImmediate(palette);
            foreach (var ground in grounds)
                Object.DestroyImmediate(ground);
            grounds.Clear();
        }

        private void UseProfile<T>() where T : HeightLayer, new()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<T>();
        }

        private float[,] Generate(IReadOnlyList<BlockedArea> areas, int seed = 1, ExecutionMode mode = ExecutionMode.Managed) =>
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(seed), mode, areas);

        private static BlockedArea Boat(float radius = 60f, float feather = 30f, float height = 0.05f) =>
            new BlockedArea("Boat", Area.Circle(Vector2.zero, radius, feather), height);

        // ---------- Terrain heights ----------

        [Test]
        public void TheGroundInsideAnArea_IsFlattenedToItsHeight_AndFarAwayIsUntouched()
        {
            UseProfile<RiverTests.ConeLayer>(); // a peak right in the middle
            var before = Generate(null);

            var after = Generate(new[] { Boat() });

            var context = new HeightContext(Resolution, Size, 0.1f);
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                var distance = context.OffsetFromCenter(x, y).magnitude;
                if (distance <= 60f)
                    Assert.That(after[y, x], Is.EqualTo(0.05f).Within(1e-5f), $"inside at {distance} m");
                else if (distance >= 90f)
                    Assert.That(after[y, x], Is.EqualTo(before[y, x]), $"far away at {distance} m");
            }

            Assert.That(before[Resolution / 2, Resolution / 2], Is.GreaterThan(0.5f), "there was a peak in the middle");
        }

        [Test]
        public void TheFeather_BlendsTheEdgeBetweenTheGroundAndTheHeight()
        {
            UseProfile<RiverTests.ConeLayer>();
            var before = Generate(null);
            var after = Generate(new[] { Boat(radius: 60f, feather: 60f) });

            // 90 m from the center is half way across the feather.
            var x = Resolution / 2 + Mathf.RoundToInt(90f / (Size.x / (Resolution - 1f)));
            var y = Resolution / 2;
            var expected = Mathf.Lerp(before[y, x], 0.05f, 0.5f);
            Assert.That(after[y, x], Is.EqualTo(expected).Within(0.02f));
            Assert.That(after[y, x], Is.LessThan(before[y, x]).And.GreaterThan(0.05f));
        }

        [Test]
        public void ARectangle_FlattensItsCorners_AndLaterAreasWinWhereTheyOverlap()
        {
            UseProfile<RiverTests.ConeLayer>();
            var rectangle = new BlockedArea("Dock", Area.Rectangle(Vector2.zero, new Vector2(200f, 40f), 0f), 0.2f);
            var inner = new BlockedArea("Boat", Area.Circle(Vector2.zero, 20f, 0f), 0.4f);

            var after = Generate(new[] { rectangle, inner });

            var cell = Size.x / (Resolution - 1f);
            var middle = Resolution / 2;
            Assert.That(after[middle, middle + Mathf.RoundToInt(90f / cell)], Is.EqualTo(0.2f).Within(1e-5f), "the end of the rectangle");
            Assert.That(after[middle, middle], Is.EqualTo(0.4f).Within(1e-5f), "the later area wins in the middle");
        }

        [Test]
        public void WithNoAreas_NothingChanges_Exactly()
        {
            UseProfile<RiverTests.ConeLayer>();
            var plain = Generate(null);
            var empty = Generate(new List<BlockedArea>());

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(empty[y, x], Is.EqualTo(plain[y, x]));
        }

        [Test]
        public void BothModes_FlattenTheSameWay()
        {
            profile = TerrainProfile.Create(TerrainTemplate.Hills);
            foreach (var layer in profile.Layers)
            {
                if (layer is HydraulicErosionLayer)
                    layer.Enabled = false;
            }

            var areas = new[] { Boat(80f, 40f, 0.03f) };
            var managed = Generate(areas, 3, ExecutionMode.Managed);
            var burst = Generate(areas, 3, ExecutionMode.Burst);

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(burst[y, x], Is.EqualTo(managed[y, x]).Within(2f / 65535f));
        }

        [Test]
        public void TheAreasDoNotChangeTheRandomNumbersTheLayersDraw()
        {
            profile = TerrainProfile.Create(TerrainTemplate.Hills);
            var without = new SeededRandom(5);
            var with = new SeededRandom(5);
            TerrainGeneration.GenerateHeights(profile, 65, Size, without);
            TerrainGeneration.GenerateHeights(profile, 65, Size, with, ExecutionMode.Managed, new[] { Boat() });

            Assert.That(with.NextUInt(), Is.EqualTo(without.NextUInt()));
        }

        [Test]
        public void GenerateOnTheEngine_UsesItsBlockedAreas()
        {
            UseProfile<RiverTests.ConeLayer>();
            CreateEngineWithTerrain(Vector3.zero);
            engine.TerrainProfile = profile;
            engine.BlockedAreas.Add(Boat());
            engine.Randomness.SetFixedSeed(2);

            TerrainGeneration.Generate(engine);

            var heights = engine.Terrain.terrainData.GetHeights(0, 0, 65, 65);
            Assert.That(heights[32, 32], Is.EqualTo(0.05f).Within(2e-4f));
        }

        // ---------- Engine ----------

        private void CreateEngineWithTerrain(Vector3 position)
        {
            data = new TerrainData { heightmapResolution = 65, size = new Vector3(200f, 10f, 200f) };
            terrainObject = new GameObject("Terrain");
            terrainObject.transform.position = position;
            var terrain = terrainObject.AddComponent<Terrain>(); // no collider, so it never takes the placement rays
            terrain.terrainData = data;
            engine = LevelDesignerEngine.Create();
            engine.Terrain = terrain;
        }

        [Test]
        public void IsBlockedAt_MeasuresFromTheCenterOfTheTerrain_WhereverItIs()
        {
            CreateEngineWithTerrain(new Vector3(1000f, 50f, -300f)); // 200 x 200: its center is (1100, ., -200)
            engine.BlockedAreas.Add(new BlockedArea("a", Area.Circle(new Vector2(10f, 0f), 40f, 20f)));

            Assert.That(engine.IsBlockedAt(new Vector3(1110f, 0f, -200f)), Is.True);
            Assert.That(engine.IsBlockedAt(new Vector3(1148f, 999f, -200f)), Is.True, "the height doesn't matter");
            Assert.That(engine.IsBlockedAt(new Vector3(1155f, 0f, -200f)), Is.False, "the feather isn't blocked, only the shape");
            Assert.That(engine.IsBlockedAt(new Vector3(0f, 0f, 0f)), Is.False);

            engine.Terrain = null;
            Assert.That(engine.IsBlockedAt(new Vector3(1110f, 0f, -200f)), Is.False, "without a terrain there is no center to measure from");
        }

        // ---------- Islands ----------

        [Test]
        public void Islands_NeverOverlapAnArea_AndKeepTheirSeedsWhenNoAreaIsInTheWay()
        {
            var layer = new ArchipelagoMaskLayer { Count = 4, MinRadius = 0.1f, MaxRadius = 0.16f, MinSpacing = 0.03f };
            var size = new Vector3(1000f, 100f, 1000f);
            var area = new BlockedArea("Boat", Area.Circle(Vector2.zero, 150f, 40f), 0f);
            var reachFactor = 1f + layer.CoastNoise * 0.5f;

            var seedsWithIslands = 0;
            for (var seed = 1; seed <= 30; seed++)
            {
                var islands = layer.PlanIslands(new SeededRandom(seed), size, new[] { area });
                seedsWithIslands += islands.Count > 0 ? 1 : 0;
                foreach (var island in islands)
                {
                    var center = new Vector2(island.Center.x * size.x * 0.5f, island.Center.y * size.z * 0.5f);
                    var reach = island.Radius * reachFactor * size.x * 0.5f;
                    Assert.That(area.Area.SignedDistance(center), Is.GreaterThanOrEqualTo(reach + 40f - 1e-3f), $"seed {seed}");
                }
            }

            Assert.That(seedsWithIslands, Is.EqualTo(30), "there is still room for islands");

            // An area in a corner that no island reaches changes nothing: the same seed gives the same islands.
            var corner = new BlockedArea("corner", Area.Circle(new Vector2(480f, 480f), 5f, 0f), 0f);
            var plain = layer.PlanIslands(new SeededRandom(11));
            var withCorner = layer.PlanIslands(new SeededRandom(11), size, new[] { corner });
            if (withCorner.Count == plain.Count)
            {
                for (var i = 0; i < plain.Count; i++)
                    Assert.That(withCorner[i].Center, Is.EqualTo(plain[i].Center));
            }

            var none = layer.PlanIslands(new SeededRandom(11), size, new List<BlockedArea>());
            Assert.That(none.Select(i => i.Center), Is.EqualTo(plain.Select(i => i.Center)));
        }

        [Test]
        public void TheArchipelagoTemplate_LeavesTheBoatAreaAsOpenWater()
        {
            profile = TerrainProfile.Create(TerrainTemplate.Archipelago);
            var size = new Vector3(1000f, 200f, 1000f);
            var area = Boat(100f, 40f, 0.05f);

            for (var seed = 1; seed <= 8; seed++)
            {
                var heights = TerrainGeneration.GenerateHeights(profile, 129, size, new SeededRandom(seed), ExecutionMode.Burst, new[] { area });
                var context = new HeightContext(129, size, 0.15f);
                for (var y = 0; y < 129; y++)
                for (var x = 0; x < 129; x++)
                {
                    if (context.OffsetFromCenter(x, y).magnitude <= 100f)
                        Assert.That(heights[y, x], Is.EqualTo(0.05f).Within(1e-5f), $"seed {seed}");
                }

                var layer = (ArchipelagoMaskLayer)profile.Layers.Find(l => l is ArchipelagoMaskLayer);
                foreach (var island in layer.LastIslands)
                {
                    var center = new Vector2(island.Center.x * size.x * 0.5f, island.Center.y * size.z * 0.5f);
                    Assert.That(area.Area.SignedDistance(center), Is.GreaterThan(island.Radius * size.x * 0.5f), $"seed {seed}: no island is cut in half");
                }
            }
        }

        // ---------- Rivers ----------

        [Test]
        public void Rivers_DoNotRunThroughAnArea_AndStopWhereTheOnlyWayDownIsBlocked()
        {
            UseProfile<RiverTests.ValleyLayer>();
            var rivers = profile.Add<RiverLayer>();
            rivers.RiverMouthHeight = 0.15f;
            rivers.Count = 6;
            rivers.SourceMinHeight = 0.4f;
            rivers.Meander = 0f;
            rivers.MinLength = 50f;
            // A band across the gutter, half way down the valley.
            var dam = new BlockedArea("Dam", Area.Rectangle(new Vector2(0f, 60f), new Vector2(400f, 60f)), 0.5f);

            Generate(null, 2);
            Assert.That(rivers.LastRivers.Any(r => r.End == RiverEnd.Blocked), Is.False, "nothing blocks them without the area");

            Generate(new[] { dam }, 2);
            Assert.That(rivers.LastRivers.Count, Is.GreaterThan(0));
            Assert.That(rivers.LastRivers.Any(r => r.End == RiverEnd.Blocked), Is.True, "the rivers stop at the area");
            foreach (var river in rivers.LastRivers)
            {
                foreach (var point in river.Points)
                {
                    var offset = new Vector2(point.x - Size.x * 0.5f, point.z - Size.z * 0.5f);
                    Assert.That(dam.Area.Contains(offset), Is.False, "no river point is inside the area");
                }
            }
        }

        [Test]
        public void RiverSources_AreNeverInsideAnArea()
        {
            UseProfile<RiverTests.ConeLayer>();
            var rivers = profile.Add<RiverLayer>();
            rivers.RiverMouthHeight = 0.15f;
            rivers.Count = 4;
            rivers.SourceMinHeight = 0.2f;
            rivers.MinLength = 50f;
            var top = new BlockedArea("Peak", Area.Circle(Vector2.zero, 80f, 0f), 0.9f);

            for (var seed = 1; seed <= 6; seed++)
            {
                Generate(new[] { top }, seed);
                foreach (var river in rivers.LastRivers)
                {
                    var source = river.Points[0];
                    var offset = new Vector2(source.x - Size.x * 0.5f, source.z - Size.z * 0.5f);
                    Assert.That(top.Area.Contains(offset), Is.False, $"seed {seed}");
                }
            }
        }

        // ---------- Placement ----------

        private void CreatePlacementScene()
        {
            CreateEngineWithTerrain(new Vector3(-100f, 0f, -100f)); // 200 x 200 around the origin
            cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = new Vector3(0f, -1000f, 0f);
            palette = PrefabPalette.Create(cube);
            engine.Palette = palette;
            engine.Randomness.SetFixedSeed(77);
            engine.PrefabGeneration.AreaRadius = 12f;
            engine.PrefabGeneration.Density = 40;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(100f, 1f, 100f);
            grounds.Add(ground);
            Physics.SyncTransforms();
            engine.BlockedAreas.Add(new BlockedArea("Boat", Area.Circle(Vector2.zero, 5f, 3f)));
        }

        private static float DistanceFromCenter(GameObject instance) =>
            new Vector2(instance.transform.position.x, instance.transform.position.z).magnitude;

        [Test]
        public void Area_Random_PlacesNothingInsideTheArea_ButStillFillsTheRest()
        {
            CreatePlacementScene();

            var placed = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);

            Assert.That(placed.Count, Is.GreaterThan(5));
            Assert.That(placed.All(i => DistanceFromCenter(i) > 5f), Is.True);
            Assert.That(placed.Any(i => DistanceFromCenter(i) < 12f), Is.True, "and there are instances right up to the area");
        }

        [Test]
        public void Area_EvenSpacing_AndCountLimits_AlsoKeepOutOfTheArea()
        {
            CreatePlacementScene();
            engine.PrefabGeneration.Distribution = AreaDistribution.EvenSpacing;
            engine.PrefabGeneration.MinDistance = 1.5f;
            Assert.That(ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up).All(i => DistanceFromCenter(i) > 5f), Is.True);

            ObjectPlacement.ClearPlaced(engine);
            engine.PrefabGeneration.Distribution = AreaDistribution.Random;
            palette.Entries[0].LimitCount = true;
            palette.Entries[0].MinCount = 6;
            palette.Entries[0].MaxCount = 25;
            var limited = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            Assert.That(limited.Count, Is.GreaterThanOrEqualTo(6));
            Assert.That(limited.All(i => DistanceFromCenter(i) > 5f), Is.True);
        }

        [Test]
        public void Single_ABlockedSpotPlacesNothing_KeepsTheSeed_AndRecordsNoUndoStep()
        {
            CreatePlacementScene();
            engine.PrefabGeneration.Mode = PlacementMode.Single;
            engine.Randomness.UseFixedSeed = false;
            engine.Randomness.Seed = -1;

            Assert.That(ObjectPlacement.IsAllowedAt(engine, new Vector3(1f, 0f, 1f), Vector3.up), Is.False);
            Assert.That(ObjectPlacement.Place(engine, new Vector3(1f, 0f, 1f), Vector3.up), Is.Null);
            Assert.That(ObjectPlacement.Place(engine, palette.Entries[0], new Vector3(1f, 0f, 1f), Vector3.up), Is.Null);
            Assert.That(ObjectPlacement.Generate(engine, new Vector3(1f, 0f, 1f), Vector3.up), Is.Empty);
            Assert.That(engine.transform.childCount, Is.EqualTo(0));
            Assert.That(engine.Randomness.Seed, Is.EqualTo(-1), "the seed is kept");

            Assert.That(ObjectPlacement.IsAllowedAt(engine, new Vector3(20f, 0f, 20f), Vector3.up), Is.True);
            Assert.That(ObjectPlacement.Place(engine, new Vector3(20f, 0f, 20f), Vector3.up), Is.Not.Null);
        }

        [Test]
        public void WithNoAreas_PlacementIsUnchanged()
        {
            CreatePlacementScene();
            engine.BlockedAreas.Clear();

            var placed = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);

            Assert.That(placed.Count, Is.EqualTo(40));
            Assert.That(placed.Any(i => DistanceFromCenter(i) < 5f), Is.True);
        }

        // ---------- Switches: each effect can be turned off per area ----------

        [Test]
        public void EveryEffectIsOnByDefault_AndClonesKeepTheSwitches()
        {
            var blocked = new BlockedArea();
            Assert.That(blocked.FlattensTerrain && blocked.BlocksIslands && blocked.BlocksRivers && blocked.BlocksPlacement, Is.True);

            blocked.FlattensTerrain = false;
            blocked.BlocksRivers = false;
            var copy = blocked.Clone();
            Assert.That(copy.FlattensTerrain, Is.False);
            Assert.That(copy.BlocksIslands, Is.True);
            Assert.That(copy.BlocksRivers, Is.False);
            Assert.That(copy.BlocksPlacement, Is.True);
        }

        [Test]
        public void WithFlattenOff_TheTerrainInsideIsLeftAlone()
        {
            UseProfile<RiverTests.ConeLayer>();
            var plain = Generate(null);
            var area = Boat();
            area.FlattensTerrain = false;

            var after = Generate(new[] { area });

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(after[y, x], Is.EqualTo(plain[y, x]));
        }

        [Test]
        public void WithIslandsOff_TheIslandsAreExactlyThoseOfNoArea()
        {
            var layer = new ArchipelagoMaskLayer { Count = 4, MinRadius = 0.1f, MaxRadius = 0.16f, MinSpacing = 0.03f };
            var size = new Vector3(1000f, 100f, 1000f);
            var area = new BlockedArea("Boat", Area.Circle(Vector2.zero, 250f, 40f), 0f) { BlocksIslands = false };

            var inTheWay = 0;
            for (var seed = 1; seed <= 12; seed++)
            {
                var plain = layer.PlanIslands(new SeededRandom(seed));
                var off = layer.PlanIslands(new SeededRandom(seed), size, new[] { area });
                Assert.That(off.Select(i => i.Center), Is.EqualTo(plain.Select(i => i.Center)), $"seed {seed}");

                area.BlocksIslands = true;
                var on = layer.PlanIslands(new SeededRandom(seed), size, new[] { area });
                area.BlocksIslands = false;
                if (!on.Select(i => i.Center).SequenceEqual(plain.Select(i => i.Center)))
                    inTheWay++;
            }

            Assert.That(inTheWay, Is.GreaterThan(0), "the area does change some seeds when it blocks islands");
        }

        [Test]
        public void WithRiversOff_TheRiversRunThroughTheArea()
        {
            UseProfile<RiverTests.ValleyLayer>();
            var rivers = profile.Add<RiverLayer>();
            rivers.RiverMouthHeight = 0.15f;
            rivers.Count = 6;
            rivers.SourceMinHeight = 0.4f;
            rivers.Meander = 0f;
            rivers.MinLength = 50f;
            var dam = new BlockedArea("Dam", Area.Rectangle(new Vector2(0f, 60f), new Vector2(400f, 60f)), 0.5f) { BlocksRivers = false, FlattensTerrain = false };

            Generate(null, 2);
            var plain = rivers.LastRivers.Select(r => r.Points[0]).ToArray();
            Generate(new[] { dam }, 2);

            Assert.That(rivers.LastRivers.Select(r => r.Points[0]).ToArray(), Is.EqualTo(plain));
            Assert.That(rivers.LastRivers.Any(r => r.End == RiverEnd.Blocked), Is.False);
            Assert.That(rivers.LastRivers.Any(r => r.Points.Any(p => dam.Area.Contains(new Vector2(p.x - Size.x * 0.5f, p.z - Size.z * 0.5f)))), Is.True, "some river runs through it");
        }

        [Test]
        public void WithPlacementOff_PrefabsAreAllowedInside()
        {
            CreatePlacementScene();
            engine.BlockedAreas[0].BlocksPlacement = false;
            engine.PrefabGeneration.Mode = PlacementMode.Single;

            Assert.That(engine.IsBlockedAt(new Vector3(1f, 0f, 1f)), Is.False);
            Assert.That(ObjectPlacement.IsAllowedAt(engine, new Vector3(1f, 0f, 1f), Vector3.up), Is.True);
            Assert.That(ObjectPlacement.Place(engine, new Vector3(1f, 0f, 1f), Vector3.up), Is.Not.Null);

            engine.PrefabGeneration.Mode = PlacementMode.Area;
            var placed = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            Assert.That(placed.Any(i => DistanceFromCenter(i) < 5f), Is.True);
        }

        [Test]
        public void TheEffectsAreIndependent_FlattenOnlyAndPlacementOnly()
        {
            UseProfile<RiverTests.ConeLayer>();
            var flattenOnly = Boat();
            flattenOnly.BlocksIslands = flattenOnly.BlocksRivers = flattenOnly.BlocksPlacement = false;
            var heights = Generate(new[] { flattenOnly });
            Assert.That(heights[Resolution / 2, Resolution / 2], Is.EqualTo(0.05f).Within(1e-5f), "it still flattens");

            CreatePlacementScene();
            var area = engine.BlockedAreas[0];
            area.FlattensTerrain = area.BlocksIslands = area.BlocksRivers = false; // placement only
            Assert.That(engine.IsBlockedAt(new Vector3(1f, 0f, 1f)), Is.True);
            Assert.That(ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up).All(i => DistanceFromCenter(i) > 5f), Is.True);
        }
    }
}
