using System;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class TerrainTexturingTests
    {
        private const int Resolution = 33;
        // 100 m wide and 100 m tall: a heightmap that rises from 0 to 1 across the terrain is a 45 degree slope.
        private static readonly Vector3 Size = new Vector3(100f, 100f, 100f);

        private TextureProfile profile;
        private TerrainLayer baseLayer;
        private TerrainLayer layerA;
        private TerrainLayer layerB;

        [SetUp]
        public void SetUp()
        {
            profile = ScriptableObject.CreateInstance<TextureProfile>();
            baseLayer = new TerrainLayer { name = "Base" };
            layerA = new TerrainLayer { name = "A" };
            layerB = new TerrainLayer { name = "B" };
            profile.BaseLayer = baseLayer;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(profile);
            Object.DestroyImmediate(baseLayer);
            Object.DestroyImmediate(layerA);
            Object.DestroyImmediate(layerB);
        }

        // Rises from 0 at column 0 to `top` at the last column: a constant slope along X.
        private static float[,] Ramp(float top)
        {
            var heights = new float[Resolution, Resolution];
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                heights[y, x] = x / (float)(Resolution - 1) * top;
            return heights;
        }

        private float[,,] Weights(float[,] heights, int seed = 1, float seaLevel = 0.5f, int resolution = Resolution) =>
            TerrainTexturing.ComputeWeights(profile, heights, Size, seaLevel, resolution, new SeededRandom(seed));

        [Test]
        public void SettingsSummary_SaysWhereTheRulePaints()
        {
            Assert.That(new TextureRule().SettingsSummary, Is.EqualTo("everywhere"));
            Assert.That(new TextureRule { MinHeight = 1f, MaxHeight = 4f, MaxSlope = 48f }.SettingsSummary, Is.EqualTo("1-4 m, 0-48\u00B0"));
            Assert.That(new TextureRule { MinHeight = 6f }.SettingsSummary, Is.EqualTo("above 6 m"));
            Assert.That(new TextureRule { MaxHeight = 2f, HeightReference = HeightReference.SeaLevel }.SettingsSummary, Is.EqualTo("sea: below 2 m"));
            Assert.That(new TextureRule { MinHeight = -2f, MaxHeight = 1f }.SettingsSummary, Is.EqualTo("-2 to 1 m"));
            Assert.That(new TextureRule { Strength = 0.66f }.SettingsSummary, Is.EqualTo("everywhere, 66%"));
        }

        [Test]
        public void OnlyTheBaseLayer_CoversEverything()
        {
            var weights = Weights(Ramp(1f));

            Assert.That(weights.GetLength(2), Is.EqualTo(1));
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(weights[y, x, 0], Is.EqualTo(1f));
        }

        [Test]
        public void WeightsAddUpToOne_WithSeveralBlendedRules_AndNoise()
        {
            var a = profile.Add(layerA);
            a.MinSlope = 10f;
            a.MaxSlope = 40f;
            a.NoiseAmount = 0.8f;
            var b = profile.Add(layerB);
            b.Strength = 0.6f;
            b.HeightReference = HeightReference.SeaLevel;
            b.MinHeight = 0f;
            b.MaxHeight = 30f;

            var weights = Weights(Ramp(0.9f), seed: 7, resolution: 48);

            Assert.That(weights.GetLength(2), Is.EqualTo(3));
            for (var y = 0; y < 48; y++)
            for (var x = 0; x < 48; x++)
            {
                var sum = weights[y, x, 0] + weights[y, x, 1] + weights[y, x, 2];
                Assert.That(sum, Is.EqualTo(1f).Within(1e-4f));
            }
        }

        // Flat ground at 0.5 with a 10 m pit (or bump) one cell wide in the middle: 100 m of terrain over 32 cells is 3.1 m a cell.
        private static float[,] FlatWith(float middle)
        {
            var heights = new float[Resolution, Resolution];
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                heights[y, x] = 0.5f;

            var center = Resolution / 2;
            heights[center, center] = middle;
            return heights;
        }

        [Test]
        public void ACurvatureRange_PaintsHollowsOnly_WhenItIsBelowZero()
        {
            var rule = profile.Add(layerA);
            rule.MaxCurvature = -1f;
            rule.CurvatureBlend = 0f;
            rule.CurvatureRadius = 6f;

            var weights = Weights(FlatWith(0.4f));
            var center = Resolution / 2;

            Assert.That(weights[center, center, 1], Is.EqualTo(1f), "the pit is 10 m below its surroundings");
            Assert.That(weights[3, 3, 1], Is.EqualTo(0f), "flat ground is neither");
            Assert.That(Weights(FlatWith(0.6f))[center, center, 1], Is.EqualTo(0f), "a bump is not a hollow");
        }

        [Test]
        public void ACurvatureRange_PaintsRidgesOnly_WhenItIsAboveZero()
        {
            var rule = profile.Add(layerA);
            rule.MinCurvature = 1f;
            rule.CurvatureBlend = 0f;
            rule.CurvatureRadius = 6f;

            var center = Resolution / 2;
            Assert.That(Weights(FlatWith(0.6f))[center, center, 1], Is.EqualTo(1f));
            Assert.That(Weights(FlatWith(0.4f))[center, center, 1], Is.EqualTo(0f));
            Assert.That(Weights(FlatWith(0.6f))[3, 3, 1], Is.EqualTo(0f));
        }

        [Test]
        public void TheCurvatureBlend_FadesThePaintOutsideTheRange()
        {
            var rule = profile.Add(layerA);
            rule.MaxCurvature = -20f; // the 10 m pit is 10 m too shallow for it
            rule.CurvatureRadius = 6f;
            var center = Resolution / 2;

            rule.CurvatureBlend = 0f;
            Assert.That(Weights(FlatWith(0.4f))[center, center, 1], Is.EqualTo(0f));
            rule.CurvatureBlend = 40f;
            var faded = Weights(FlatWith(0.4f))[center, center, 1];
            Assert.That(faded, Is.GreaterThan(0.5f).And.LessThan(1f));
        }

        [Test]
        public void TheDefaultCurvatureRange_IsOpen_SoOldRulesPaintAsBefore()
        {
            var rule = profile.Add(layerA);
            Assert.That(rule.CurvatureCoverage(-500f), Is.EqualTo(1f));
            Assert.That(rule.CurvatureCoverage(500f), Is.EqualTo(1f));
            Assert.That(rule.SettingsSummary, Is.EqualTo("everywhere"));
            Assert.That(Weights(FlatWith(0.4f))[3, 3, 1], Is.EqualTo(1f));

            // A rule saved before curvature existed has none of its fields, and loads open.
            var old = JsonUtility.FromJson<TextureRule>("{\"minHeight\":5}");
            Assert.That(old.CurvatureCoverage(-300f), Is.EqualTo(1f));
        }

        [Test]
        public void TheSettingsSummary_MentionsTheCurvatureRange()
        {
            Assert.That(new TextureRule { MaxCurvature = -0.5f }.SettingsSummary, Is.EqualTo("curvature below -0.5 m"));
            Assert.That(new TextureRule { MinCurvature = 1f }.SettingsSummary, Is.EqualTo("curvature above 1 m"));
            Assert.That(new TextureRule { MinCurvature = -1f, MaxCurvature = 2f }.SettingsSummary, Is.EqualTo("curvature -1 to 2 m"));
        }

        [Test]
        public void SlopeRange_PaintsOnlyWhereTheGroundIsInside()
        {
            // 0.5 over 100 m across 100 m high: atan(0.5) = 26.6 degrees everywhere.
            var rule = profile.Add(layerA);
            rule.SlopeBlend = 0f;
            rule.MinSlope = 30f;
            Assert.That(Weights(Ramp(0.5f))[10, 10, 1], Is.EqualTo(0f), "26.6 degrees is flatter than the 30 minimum");

            rule.MinSlope = 0f;
            rule.MaxSlope = 30f;
            Assert.That(Weights(Ramp(0.5f))[10, 10, 1], Is.EqualTo(1f));
        }

        [Test]
        public void HeightRange_FromTheTerrain_UsesMetersAboveItsBottom()
        {
            var rule = profile.Add(layerA);
            rule.HeightBlend = 0f;
            rule.MinHeight = 50f;
            rule.MaxHeight = 100f;

            var weights = Weights(Ramp(1f));

            Assert.That(weights[5, 2, 1], Is.EqualTo(0f), "about 6 m high");
            Assert.That(weights[5, Resolution - 2, 1], Is.EqualTo(1f), "about 97 m high");
        }

        [Test]
        public void HeightRange_FromTheSeaLevel_FollowsTheWater()
        {
            var rule = profile.Add(layerA);
            rule.HeightReference = HeightReference.SeaLevel;
            rule.HeightBlend = 0f;
            rule.MinHeight = 0f;
            rule.MaxHeight = 1000f;
            var heights = Ramp(1f);

            // Sea at 50 m: the left half of the ramp is under water.
            var weights = Weights(heights, seaLevel: 0.5f);
            Assert.That(weights[5, 5, 1], Is.EqualTo(0f));
            Assert.That(weights[5, Resolution - 4, 1], Is.EqualTo(1f));

            // Sea at 10 m: the same ground is now mostly above the water.
            weights = Weights(heights, seaLevel: 0.1f);
            Assert.That(weights[5, 5, 1], Is.EqualTo(1f));
            Assert.That(weights[5, Resolution / 2, 1], Is.EqualTo(1f));
        }

        [Test]
        public void TheSeaLevel_IsOnlyUsedByRulesThatAskForIt()
        {
            var rule = profile.Add(layerA);
            rule.MinHeight = 20f;
            rule.MaxHeight = 80f;
            var heights = Ramp(1f);

            var low = Weights(heights, seaLevel: 0.1f);
            var high = Weights(heights, seaLevel: 0.9f);

            for (var x = 0; x < Resolution; x++)
                Assert.That(low[3, x, 1], Is.EqualTo(high[3, x, 1]));
        }

        [Test]
        public void Blend_FadesTheEdgeOfTheRange()
        {
            var rule = profile.Add(layerA);
            rule.MinHeight = 50f;
            rule.MaxHeight = 1000f;
            rule.HeightBlend = 20f;

            // 40 m is half way down a 20 m fade below the 50 m edge: strictly between 0 and 1.
            var heights = new float[Resolution, Resolution];
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                heights[y, x] = 0.4f;

            var weight = Weights(heights)[5, 5, 1];
            Assert.That(weight, Is.GreaterThan(0.01f).And.LessThan(0.99f));
            Assert.That(weight, Is.EqualTo(0.5f).Within(0.01f));
        }

        [Test]
        public void MinAndMax_WorkInEitherOrder()
        {
            var rule = profile.Add(layerA);
            rule.HeightBlend = 0f;
            rule.MinHeight = 100f;
            rule.MaxHeight = 50f;

            Assert.That(Weights(Ramp(1f))[5, Resolution - 2, 1], Is.EqualTo(1f));
        }

        [Test]
        public void LaterRules_PaintOverEarlierOnes()
        {
            profile.Add(layerA);
            profile.Add(layerB);

            var weights = Weights(Ramp(1f));

            Assert.That(weights[8, 8, 0], Is.EqualTo(0f));
            Assert.That(weights[8, 8, 1], Is.EqualTo(0f));
            Assert.That(weights[8, 8, 2], Is.EqualTo(1f));
        }

        [Test]
        public void Strength_BlendsTheRuleWithWhatIsBelow()
        {
            profile.Add(layerA).Strength = 0.25f;

            var weights = Weights(Ramp(1f));

            Assert.That(weights[8, 8, 1], Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(weights[8, 8, 0], Is.EqualTo(0.75f).Within(1e-5f));
        }

        [Test]
        public void DisabledRules_AndRulesWithoutALayer_AreSkipped()
        {
            profile.Add(layerA).Enabled = false;
            profile.Add(null);
            profile.Add(layerB);

            var weights = Weights(Ramp(1f));

            Assert.That(weights.GetLength(2), Is.EqualTo(2));
            Assert.That(profile.TerrainLayers(), Is.EqualTo(new[] { baseLayer, layerB }));
        }

        [Test]
        public void Noise_SameSeedSamePatches_DifferentSeedDifferent()
        {
            var rule = profile.Add(layerA);
            rule.NoiseAmount = 1f;
            rule.NoiseScale = 15f;
            var heights = Ramp(0.5f);

            var first = Weights(heights, seed: 3, resolution: 64);
            var again = Weights(heights, seed: 3, resolution: 64);
            var other = Weights(heights, seed: 4, resolution: 64);

            var differs = false;
            for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
            {
                Assert.That(again[y, x, 1], Is.EqualTo(first[y, x, 1]));
                differs |= !Mathf.Approximately(other[y, x, 1], first[y, x, 1]);
            }

            Assert.That(differs, Is.True);
        }

        [Test]
        public void Noise_BreaksTheRuleIntoPatches()
        {
            var rule = profile.Add(layerA);
            rule.NoiseAmount = 1f;
            rule.NoiseScale = 10f;

            var weights = Weights(Ramp(0.5f), seed: 5, resolution: 64);

            float min = 1f, max = 0f;
            for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
            {
                min = Mathf.Min(min, weights[y, x, 1]);
                max = Mathf.Max(max, weights[y, x, 1]);
            }

            Assert.That(min, Is.LessThan(0.2f), "there are gaps");
            Assert.That(max, Is.GreaterThan(0.8f), "and painted patches");
        }

        [Test]
        public void TogglingARule_DoesNotChangeTheNoiseOfTheOthers()
        {
            var first = profile.Add(layerA);
            first.NoiseAmount = 1f;
            var second = profile.Add(layerB);
            second.NoiseAmount = 1f;
            var heights = Ramp(0.5f);

            var withBoth = Weights(heights, seed: 9, resolution: 48);
            first.Enabled = false;
            var withoutFirst = Weights(heights, seed: 9, resolution: 48);

            // B's channel is 2 with both rules, 1 without A; its patches are the same because its noise was drawn the same.
            // (The coverage under it differs, but the rule's own weight at full strength is only its noise.)
            for (var y = 0; y < 48; y++)
            for (var x = 0; x < 48; x++)
                Assert.That(withoutFirst[y, x, 1], Is.EqualTo(withBoth[y, x, 2]).Within(1e-5f));
        }

        [Test]
        public void ComputeWeights_RejectsMissingArguments()
        {
            Assert.Throws<ArgumentNullException>(() => TerrainTexturing.ComputeWeights(null, Ramp(1f), Size, 0.5f, 8, new SeededRandom(1)));
            Assert.Throws<ArgumentNullException>(() => TerrainTexturing.ComputeWeights(profile, null, Size, 0.5f, 8, new SeededRandom(1)));
            Assert.Throws<ArgumentNullException>(() => TerrainTexturing.ComputeWeights(profile, Ramp(1f), Size, 0.5f, 8, null));
        }

        [Test]
        public void Coverage_IsOneInsideAndZeroFarOutside()
        {
            var rule = new TextureRule { MinHeight = 10f, MaxHeight = 20f, HeightBlend = 5f, MinSlope = 0f, MaxSlope = 90f };

            Assert.That(rule.Coverage(15f, 30f), Is.EqualTo(1f));
            Assert.That(rule.Coverage(30f, 30f), Is.EqualTo(0f));
            Assert.That(rule.Coverage(22.5f, 30f), Is.EqualTo(0.5f).Within(1e-4f));
        }

        // A straight river along z = 50 from x = 0 to x = 100, in terrain-local meters.
        private static River StraightRiver() =>
            new River(new[] { new Vector3(0f, 10f, 50f), new Vector3(50f, 9f, 50f), new Vector3(100f, 8f, 50f) }, 8f, RiverEnd.Edge, 100f);

        [Test]
        public void RiverCoverage_IsOneNearTheRiver_AndOnlyForRulesThatAskForIt()
        {
            var rule = new TextureRule { NearRivers = true, RiverDistance = 10f, RiverBlend = 10f };

            Assert.That(rule.RiverCoverage(0f), Is.EqualTo(1f));
            Assert.That(rule.RiverCoverage(10f), Is.EqualTo(1f));
            Assert.That(rule.RiverCoverage(15f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(rule.RiverCoverage(25f), Is.EqualTo(0f));

            rule.NearRivers = false;
            Assert.That(rule.RiverCoverage(1000f), Is.EqualTo(1f), "a rule that doesn't ask for rivers ignores them");
        }

        [Test]
        public void ARuleAlongRivers_PaintsOnlyNearTheRiver()
        {
            var rule = profile.Add(layerA);
            rule.NearRivers = true;
            rule.RiverDistance = 10f;
            rule.RiverBlend = 0f;

            var weights = TerrainTexturing.ComputeWeights(profile, Ramp(0.5f), Size, 0.5f, Resolution, new SeededRandom(1), ExecutionMode.Managed, new[] { StraightRiver() });

            // Size is 100 x 100 m and the river runs along z = 50 (the middle row).
            Assert.That(weights[Resolution / 2, 10, 1], Is.EqualTo(1f), "on the river");
            Assert.That(weights[Resolution / 2 + 2, 10, 1], Is.EqualTo(1f), "about 6 m away");
            Assert.That(weights[2, 10, 1], Is.EqualTo(0f), "far from the river");
            Assert.That(weights[Resolution - 3, 20, 1], Is.EqualTo(0f));
        }

        [Test]
        public void ARuleAlongRivers_PaintsNothing_WhenThereAreNoRivers()
        {
            profile.Add(layerA).NearRivers = true;

            var none = TerrainTexturing.ComputeWeights(profile, Ramp(0.5f), Size, 0.5f, Resolution, new SeededRandom(1));
            var empty = TerrainTexturing.ComputeWeights(profile, Ramp(0.5f), Size, 0.5f, Resolution, new SeededRandom(1), ExecutionMode.Burst, new River[0]);

            Assert.That(none[Resolution / 2, 10, 1], Is.EqualTo(0f));
            Assert.That(empty[Resolution / 2, 10, 1], Is.EqualTo(0f));
        }

        [Test]
        public void RiverBands_GiveTheSameWeights_InBothModes()
        {
            var rule = profile.Add(layerA);
            rule.NearRivers = true;
            rule.RiverDistance = 8f;
            rule.RiverBlend = 12f;
            rule.NoiseAmount = 0.4f;
            profile.Add(layerB).MinSlope = 10f;
            var rivers = new[] { StraightRiver() };

            var managed = TerrainTexturing.ComputeWeights(profile, Ramp(0.5f), Size, 0.5f, 64, new SeededRandom(2), ExecutionMode.Managed, rivers);
            var burst = TerrainTexturing.ComputeWeights(profile, Ramp(0.5f), Size, 0.5f, 64, new SeededRandom(2), ExecutionMode.Burst, rivers);

            for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
            for (var k = 0; k < 3; k++)
                Assert.That(burst[y, x, k], Is.EqualTo(managed[y, x, k]).Within(1e-3f), $"at [{y}, {x}, {k}]");
        }

        [Test]
        public void ClampsInvalidSettings()
        {
            var rule = new TextureRule { Strength = 3f, MinSlope = -5f, MaxSlope = 200f, HeightBlend = -1f, NoiseScale = 0f, NoiseAmount = 2f, RiverDistance = -4f, RiverBlend = -1f };
            Assert.That(rule.RiverDistance, Is.EqualTo(0f));
            Assert.That(rule.RiverBlend, Is.EqualTo(0f));

            Assert.That(rule.Strength, Is.EqualTo(1f));
            Assert.That(rule.MinSlope, Is.EqualTo(0f));
            Assert.That(rule.MaxSlope, Is.EqualTo(90f));
            Assert.That(rule.HeightBlend, Is.EqualTo(0f));
            Assert.That(rule.NoiseScale, Is.EqualTo(0.1f));
            Assert.That(rule.NoiseAmount, Is.EqualTo(1f));
        }
    }

    public class TerrainTexturingEngineTests
    {
        private const int Resolution = 65;
        private static readonly Vector3 Size = new Vector3(500f, 100f, 500f);

        private LevelDesignerEngine engine;
        private TerrainData data;
        private GameObject terrainObject;
        private TerrainProfile terrainProfile;
        private TextureProfile textureProfile;
        private TerrainLayer baseLayer;
        private TerrainLayer rockLayer;

        [SetUp]
        public void SetUp()
        {
            data = new TerrainData { heightmapResolution = Resolution, size = Size, alphamapResolution = 32 };
            terrainObject = Terrain.CreateTerrainGameObject(data);
            terrainProfile = TerrainProfile.Create(TerrainTemplate.Island);

            baseLayer = new TerrainLayer { name = "Grass" };
            rockLayer = new TerrainLayer { name = "Rock" };
            textureProfile = ScriptableObject.CreateInstance<TextureProfile>();
            textureProfile.BaseLayer = baseLayer;
            textureProfile.Add(rockLayer).MinSlope = 20f;

            engine = LevelDesignerEngine.Create();
            engine.Terrain = terrainObject.GetComponent<Terrain>();
            engine.TerrainProfile = terrainProfile;
            engine.TextureProfile = textureProfile;
        }

        [TearDown]
        public void TearDown()
        {
            var current = engine.Terrain != null ? engine.Terrain.terrainData : null;
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(terrainObject);
            if (current != null && current != data)
                Object.DestroyImmediate(current);
            Object.DestroyImmediate(data);
            Object.DestroyImmediate(terrainProfile);
            Object.DestroyImmediate(textureProfile);
            Object.DestroyImmediate(baseLayer);
            Object.DestroyImmediate(rockLayer);
        }

        private TerrainData CurrentData => engine.Terrain.terrainData;

        [Test]
        public void CanPaint_ExplainsWhatIsMissing()
        {
            engine.TextureProfile = null;
            Assert.That(TerrainTexturing.CanPaint(engine, out var problem), Is.False);
            Assert.That(problem, Does.Contain("Texture Profile"));

            engine.TextureProfile = textureProfile;
            textureProfile.BaseLayer = null;
            Assert.That(TerrainTexturing.CanPaint(engine, out problem), Is.False);
            Assert.That(problem, Does.Contain("Base Layer"));

            textureProfile.BaseLayer = baseLayer;
            engine.Terrain = null;
            Assert.That(TerrainTexturing.CanPaint(engine, out problem), Is.False);
            Assert.That(problem, Does.Contain("Terrain"));

            Assert.Throws<ArgumentNullException>(() => TerrainTexturing.CanPaint(null, out _));
        }

        [Test]
        public void Paint_ThrowsWhenItCannot()
        {
            engine.TextureProfile = null;
            Assert.Throws<InvalidOperationException>(() => TerrainTexturing.Paint(engine));
        }

        [Test]
        public void Paint_SetsTheLayersAndAFullSplatmap()
        {
            TerrainGeneration.Generate(engine);
            TerrainTexturing.Paint(engine);

            var terrainData = CurrentData;
            Assert.That(terrainData.terrainLayers.Length, Is.EqualTo(2));
            Assert.That(terrainData.terrainLayers[0], Is.SameAs(baseLayer));
            Assert.That(terrainData.terrainLayers[1], Is.SameAs(rockLayer));

            var maps = terrainData.GetAlphamaps(0, 0, terrainData.alphamapWidth, terrainData.alphamapHeight);
            var rock = 0f;
            for (var y = 0; y < maps.GetLength(0); y++)
            for (var x = 0; x < maps.GetLength(1); x++)
            {
                Assert.That(maps[y, x, 0] + maps[y, x, 1], Is.EqualTo(1f).Within(0.02f));
                rock += maps[y, x, 1];
            }

            Assert.That(rock, Is.GreaterThan(0f), "an island has slopes steeper than 20 degrees");
            Assert.That(rock, Is.LessThan(maps.GetLength(0) * maps.GetLength(1)), "and flatter ground too");
        }

        [Test]
        public void Paint_WithAFixedSeed_GivesTheSameSplatmap()
        {
            engine.Randomness.SetFixedSeed(11);
            textureProfile.Rules[0].NoiseAmount = 1f;
            TerrainGeneration.Generate(engine);

            TerrainTexturing.Paint(engine);
            var first = CurrentData.GetAlphamaps(0, 0, 32, 32);
            TerrainTexturing.Paint(engine);
            var second = CurrentData.GetAlphamaps(0, 0, 32, 32);

            for (var y = 0; y < 32; y++)
            for (var x = 0; x < 32; x++)
                Assert.That(second[y, x, 1], Is.EqualTo(first[y, x, 1]).Within(0.01f));
        }

        [Test]
        public void Paint_DoesNotChangeTheHeightsOrTheSeedWhenFixed()
        {
            engine.Randomness.SetFixedSeed(5);
            TerrainGeneration.Generate(engine);
            var before = CurrentData.GetHeights(0, 0, Resolution, Resolution);

            TerrainTexturing.Paint(engine);

            var after = CurrentData.GetHeights(0, 0, Resolution, Resolution);
            Assert.That(engine.Randomness.Seed, Is.EqualTo(5));
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(after[y, x], Is.EqualTo(before[y, x]));
        }

        [Test]
        public void GenerateTerrain_PaintsAfterwards_WhenAsked()
        {
            engine.Randomness.SetFixedSeed(5);
            engine.PaintAfterGenerating = false;
            TerrainGeneration.Generate(engine);
            var plain = CurrentData.GetHeights(0, 0, Resolution, Resolution);
            Assert.That(CurrentData.terrainLayers.Length, Is.EqualTo(0));

            engine.PaintAfterGenerating = true;
            TerrainGeneration.Generate(engine);

            Assert.That(CurrentData.terrainLayers.Length, Is.EqualTo(2));
            var painted = CurrentData.GetHeights(0, 0, Resolution, Resolution);
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(painted[y, x], Is.EqualTo(plain[y, x]), "painting never changes the heights");
        }

        [Test]
        public void GenerateTerrain_SkipsPainting_WhenThereIsNothingToPaintFrom()
        {
            engine.PaintAfterGenerating = true;
            engine.TextureProfile = null;

            Assert.DoesNotThrow(() => TerrainGeneration.Generate(engine));
            Assert.That(CurrentData.terrainLayers.Length, Is.EqualTo(0));
        }

        [Test]
        public void Paint_AlongRivers_UsesTheRiversOfTheLastGeneration()
        {
            terrainProfile.Layers.Clear();
            terrainProfile.Add<RiverTests.ConeLayer>();
            var river = terrainProfile.Add<RiverLayer>();
            river.RiverMouthHeight = 0.15f;
            river.MinLength = 50f;
            river.Count = 2;
            textureProfile.Rules.Clear();
            var wet = textureProfile.Add(rockLayer);
            wet.NearRivers = true;
            wet.RiverDistance = 10f;
            wet.RiverBlend = 0f;
            engine.Randomness.SetFixedSeed(3);

            TerrainGeneration.Generate(engine);
            Assert.That(river.LastRivers.Count, Is.GreaterThan(0), "the terrain made rivers");
            TerrainTexturing.Paint(engine);

            var terrainData = CurrentData;
            var maps = terrainData.GetAlphamaps(0, 0, terrainData.alphamapWidth, terrainData.alphamapHeight);
            var painted = 0;
            var width = maps.GetLength(1);
            for (var y = 0; y < maps.GetLength(0); y++)
            for (var x = 0; x < width; x++)
                if (maps[y, x, 1] > 0.5f)
                    painted++;
            Assert.That(painted, Is.GreaterThan(0), "paint along the rivers");
            Assert.That(painted, Is.LessThan(maps.GetLength(0) * width / 4), "and only along them");

            // A point on the first river is painted.
            var point = river.LastRivers[0].Points[river.LastRivers[0].Points.Count / 2];
            var px = Mathf.Clamp(Mathf.RoundToInt(point.x / Size.x * (width - 1)), 0, width - 1);
            var py = Mathf.Clamp(Mathf.RoundToInt(point.z / Size.z * (maps.GetLength(0) - 1)), 0, maps.GetLength(0) - 1);
            Assert.That(maps[py, px, 1], Is.GreaterThan(0.5f));
        }

        [Test]
        public void Paint_InsideAGenerationScope_SharesTheSeed()
        {
            using (var scope = engine.BeginGeneration())
            {
                var seed = scope.Seed;
                TerrainGeneration.Generate(engine);
                TerrainTexturing.Paint(engine);
                Assert.That(engine.Randomness.Seed, Is.EqualTo(seed));
            }
        }
    }
}
