using System;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    /// <summary>The Burst path must give what the managed path (the reference) gives.</summary>
    public class BurstParityTests
    {
        private const int Resolution = 129;
        private static readonly Vector3 Size = new Vector3(600f, 120f, 600f);
        // Heights are stored as 16-bit: two storage steps are invisible.
        private const float HeightTolerance = 2f / 65535f;
        private const float WeightTolerance = 1e-3f;

        private static float[,] Heights(TerrainProfile profile, int seed, ExecutionMode mode) =>
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(seed), mode);

        // `outliers` cells may differ by more: the masks make hard decisions (which island owns a cell), and the tiny
        // difference between the two noise implementations can flip one at the boundary.
        private static void AssertSame(float[,] reference, float[,] actual, float tolerance = HeightTolerance, int outliers = 0)
        {
            Assert.That(actual.GetLength(0), Is.EqualTo(reference.GetLength(0)));
            var over = 0;
            for (var y = 0; y < reference.GetLength(0); y++)
            for (var x = 0; x < reference.GetLength(1); x++)
            {
                if (Mathf.Abs(actual[y, x] - reference[y, x]) > tolerance && ++over > outliers)
                    Assert.That(actual[y, x], Is.EqualTo(reference[y, x]).Within(tolerance), $"at [{y}, {x}]");
            }
        }

        // Erosion is chaotic and the rivers pick sources and paths by comparing heights, so across the two noise
        // implementations (which differ by about a millionth) they match statistically, not cell by cell (see
        // HydraulicErosionTests and RiverTests). The tests below that compare cell by cell run without them.
        private static void WithoutSequentialLayers(TerrainProfile profile)
        {
            foreach (var layer in profile.Layers)
            {
                if (layer is HydraulicErosionLayer || layer is RiverLayer)
                    layer.Enabled = false;
            }
        }

        private static void AssertParity(TerrainProfile profile, int seed, int outliers = 0)
        {
            AssertSame(Heights(profile, seed, ExecutionMode.Managed), Heights(profile, seed, ExecutionMode.Burst), HeightTolerance, outliers);
        }

        [TestCase(TerrainTemplate.Island)]
        [TestCase(TerrainTemplate.Archipelago)]
        [TestCase(TerrainTemplate.Mountains)]
        [TestCase(TerrainTemplate.Hills)]
        public void Templates_GiveTheSameHeights_InBothModes(TerrainTemplate template)
        {
            var profile = TerrainProfile.Create(template);
            try
            {
                WithoutSequentialLayers(profile);
                foreach (var seed in new[] { 1, 7, 12345 })
                    AssertParity(profile, seed);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [TestCase(TerrainTemplate.Island)]
        [TestCase(TerrainTemplate.Archipelago)]
        [TestCase(TerrainTemplate.Mountains)]
        [TestCase(TerrainTemplate.Hills)]
        public void TemplatesWithErosion_GiveTheSameKindOfGround_InBothModes(TerrainTemplate template)
        {
            var profile = TerrainProfile.Create(template);
            try
            {
                var managed = Heights(profile, 7, ExecutionMode.Managed);
                var burst = Heights(profile, 7, ExecutionMode.Burst);
                float managedMean = 0f, burstMean = 0f;
                foreach (var h in managed) managedMean += h;
                foreach (var h in burst) burstMean += h;
                managedMean /= managed.Length;
                burstMean /= burst.Length;

                Assert.That(burstMean, Is.EqualTo(managedMean).Within(0.003f));
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void EveryNoiseCombine_AndStrength_MatchesManaged()
        {
            var profile = ScriptableObject.CreateInstance<TerrainProfile>();
            try
            {
                profile.Add<NoiseLayer>().Height = 0.5f;
                profile.Add<NoiseLayer>().Combine = NoiseCombine.Max;
                var subtract = profile.Add<NoiseLayer>();
                subtract.Combine = NoiseCombine.Subtract;
                subtract.Strength = 0.6f;
                subtract.Scale = 80f;
                subtract.Offset = new Vector2(33f, -12f);
                var ridged = profile.Add<RidgedNoiseLayer>();
                ridged.Combine = NoiseCombine.Add;
                ridged.Sharpness = 3f;
                ridged.Strength = 0.7f;

                AssertParity(profile, 5);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [TestCase(0f, 1f)]
        [TestCase(0.8f, 1f)]
        [TestCase(0.8f, 0.5f)]
        public void Terrace_MatchesManaged(float sharpness, float strength)
        {
            var profile = ScriptableObject.CreateInstance<TerrainProfile>();
            try
            {
                profile.Add<NoiseLayer>().Height = 0.8f;
                var terrace = profile.Add<TerraceLayer>();
                terrace.StepHeight = 0.15f;
                terrace.BaseHeight = 0.2f;
                terrace.Sharpness = sharpness;
                terrace.Strength = strength;

                AssertParity(profile, 11, 4);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void IslandMask_BothShapes_MatchManaged()
        {
            var profile = ScriptableObject.CreateInstance<TerrainProfile>();
            try
            {
                profile.Add<NoiseLayer>();
                var mask = profile.Add<IslandMaskLayer>();
                mask.Shape = IslandShape.Square;
                mask.CoastNoise = 0.3f;
                mask.BaseHeight = 0.05f;
                mask.Strength = 0.8f;
                AssertParity(profile, 9);

                mask.Shape = IslandShape.Circle;
                mask.CoastNoise = 0f;
                AssertParity(profile, 9);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [TestCase(IslandShape.Circle, 1f)]
        [TestCase(IslandShape.Square, 2.2f)]
        public void ConeIslandMask_MatchesManaged(IslandShape shape, float curve)
        {
            var profile = ScriptableObject.CreateInstance<TerrainProfile>();
            try
            {
                profile.Add<NoiseLayer>();
                var mask = profile.Add<IslandMaskLayer>();
                mask.Shape = shape;
                mask.Profile = IslandProfile.Cone;
                mask.ConeCurve = curve;
                mask.CoastNoise = 0.3f;
                mask.BaseHeight = 0.05f;
                mask.Strength = 0.8f;
                AssertParity(profile, 6);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void ConeArchipelago_MatchesManaged()
        {
            var profile = TerrainProfile.Create(TerrainTemplate.Archipelago);
            try
            {
                WithoutSequentialLayers(profile);
                var layer = (ArchipelagoMaskLayer)profile.Layers.Find(l => l is ArchipelagoMaskLayer);
                layer.Profile = IslandProfile.Cone;
                layer.ConeCurve = 1.7f;
                AssertParity(profile, 5, outliers: 3);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void ArchipelagoMask_PlansTheSameIslands_AndScalesThemTheSame()
        {
            var profile = TerrainProfile.Create(TerrainTemplate.Archipelago);
            try
            {
                WithoutSequentialLayers(profile);
                var layer = (ArchipelagoMaskLayer)profile.Layers.Find(l => l is ArchipelagoMaskLayer);
                Heights(profile, 4, ExecutionMode.Managed);
                var managedIslands = new System.Collections.Generic.List<Island>(layer.LastIslands);
                Heights(profile, 4, ExecutionMode.Burst);

                Assert.That(layer.LastIslands.Count, Is.EqualTo(managedIslands.Count));
                for (var i = 0; i < managedIslands.Count; i++)
                {
                    Assert.That(layer.LastIslands[i].Center, Is.EqualTo(managedIslands[i].Center));
                    Assert.That(layer.LastIslands[i].Radius, Is.EqualTo(managedIslands[i].Radius));
                    Assert.That(layer.LastIslands[i].Peak, Is.EqualTo(managedIslands[i].Peak));
                }

                layer.Strength = 0.5f;
                AssertParity(profile, 4, outliers: 3);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void FlatIslands_StayFlat_InBothModes()
        {
            var profile = ScriptableObject.CreateInstance<TerrainProfile>();
            try
            {
                profile.Add<ArchipelagoMaskLayer>();
                AssertParity(profile, 2);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void BothModes_DrawTheSameRandomNumbers()
        {
            var profile = TerrainProfile.Create(TerrainTemplate.Archipelago);
            try
            {
                var managed = new SeededRandom(8);
                var burst = new SeededRandom(8);
                TerrainGeneration.GenerateHeights(profile, 65, Size, managed, ExecutionMode.Managed);
                TerrainGeneration.GenerateHeights(profile, 65, Size, burst, ExecutionMode.Burst);

                Assert.That(burst.NextUInt(), Is.EqualTo(managed.NextUInt()));
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        // A layer with no Burst version, to check that Burst generation falls back to its managed Apply.
        [Serializable]
        private sealed class RaiseEverythingLayer : HeightLayer
        {
            public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
            {
                for (var y = 0; y < heights.GetLength(0); y++)
                for (var x = 0; x < heights.GetLength(1); x++)
                    heights[y, x] = Mathf.Clamp01(heights[y, x] + 0.1f + random.NextFloat() * 0.0001f);
            }
        }

        [Test]
        public void ALayerWithoutABurstVersion_RunsManagedInsideABurstGeneration()
        {
            var profile = ScriptableObject.CreateInstance<TerrainProfile>();
            try
            {
                profile.Add<NoiseLayer>();
                profile.Add<RaiseEverythingLayer>();
                profile.Add<NoiseLayer>().Combine = NoiseCombine.Max;

                AssertParity(profile, 6);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void DisabledLayers_AreSkipped_InBothModes()
        {
            var profile = TerrainProfile.Create(TerrainTemplate.Island);
            try
            {
                WithoutSequentialLayers(profile);
                profile.Layers[1].Enabled = false;
                AssertParity(profile, 3);
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void TextureWeights_MatchManaged()
        {
            var terrainProfile = TerrainProfile.Create(TerrainTemplate.Island);
            var profile = ScriptableObject.CreateInstance<TextureProfile>();
            var layers = new[] { new TerrainLayer(), new TerrainLayer(), new TerrainLayer(), new TerrainLayer() };
            try
            {
                profile.BaseLayer = layers[0];
                var sand = profile.Add(layers[1]);
                sand.HeightReference = HeightReference.SeaLevel;
                sand.MinHeight = -3f;
                sand.MaxHeight = 6f;
                sand.MaxSlope = 25f;
                var rock = profile.Add(layers[2]);
                rock.MinSlope = 22f;
                rock.NoiseAmount = 0.6f;
                var snow = profile.Add(layers[3]);
                snow.MinHeight = 70f;
                snow.HeightBlend = 12f;
                snow.Strength = 0.8f;
                snow.NoiseAmount = 0.5f;
                snow.NoiseScale = 40f;

                var heights = Heights(terrainProfile, 3, ExecutionMode.Managed);
                var managed = TerrainTexturing.ComputeWeights(profile, heights, Size, terrainProfile.SeaLevel, 96, new SeededRandom(3), ExecutionMode.Managed);
                var burst = TerrainTexturing.ComputeWeights(profile, heights, Size, terrainProfile.SeaLevel, 96, new SeededRandom(3), ExecutionMode.Burst);

                Assert.That(burst.GetLength(2), Is.EqualTo(managed.GetLength(2)));
                for (var y = 0; y < 96; y++)
                for (var x = 0; x < 96; x++)
                for (var k = 0; k < managed.GetLength(2); k++)
                    Assert.That(burst[y, x, k], Is.EqualTo(managed[y, x, k]).Within(WeightTolerance), $"at [{y}, {x}, {k}]");
            }
            finally
            {
                Object.DestroyImmediate(terrainProfile);
                Object.DestroyImmediate(profile);
                foreach (var layer in layers)
                    Object.DestroyImmediate(layer);
            }
        }

        [Test]
        public void TextureWeights_WithCurvatureRules_MatchManaged()
        {
            var terrainProfile = TerrainProfile.Create(TerrainTemplate.Island);
            var profile = ScriptableObject.CreateInstance<TextureProfile>();
            var layers = new[] { new TerrainLayer(), new TerrainLayer(), new TerrainLayer() };
            try
            {
                profile.BaseLayer = layers[0];
                var hollows = profile.Add(layers[1]);
                hollows.MaxCurvature = -0.2f;
                hollows.CurvatureRadius = 5f;
                hollows.CurvatureBlend = 0.4f;
                var ridges = profile.Add(layers[2]);
                ridges.MinCurvature = 0.3f;
                ridges.MaxCurvature = 5f;
                ridges.CurvatureRadius = 9f;
                ridges.MaxSlope = 60f;

                var heights = Heights(terrainProfile, 3, ExecutionMode.Managed);
                var managed = TerrainTexturing.ComputeWeights(profile, heights, Size, terrainProfile.SeaLevel, 96, new SeededRandom(3), ExecutionMode.Managed);
                var burst = TerrainTexturing.ComputeWeights(profile, heights, Size, terrainProfile.SeaLevel, 96, new SeededRandom(3), ExecutionMode.Burst);

                var painted = 0;
                for (var y = 0; y < 96; y++)
                for (var x = 0; x < 96; x++)
                {
                    for (var k = 0; k < managed.GetLength(2); k++)
                        Assert.That(burst[y, x, k], Is.EqualTo(managed[y, x, k]).Within(WeightTolerance), $"at [{y}, {x}, {k}]");
                    if (managed[y, x, 1] > 0.5f)
                        painted++;
                }

                Assert.That(painted, Is.GreaterThan(0), "the hollow rule paints somewhere, or this test checks nothing");
            }
            finally
            {
                Object.DestroyImmediate(terrainProfile);
                Object.DestroyImmediate(profile);
                foreach (var layer in layers)
                    Object.DestroyImmediate(layer);
            }
        }

        [Test]
        public void TextureWeights_WithNoRules_AreAllBase_InBurstMode()
        {
            var profile = ScriptableObject.CreateInstance<TextureProfile>();
            var baseLayer = new TerrainLayer();
            try
            {
                profile.BaseLayer = baseLayer;
                var weights = TerrainTexturing.ComputeWeights(profile, new float[9, 9], Size, 0.5f, 8, new SeededRandom(1), ExecutionMode.Burst);

                Assert.That(weights.GetLength(2), Is.EqualTo(1));
                Assert.That(weights[3, 3, 0], Is.EqualTo(1f));
            }
            finally
            {
                Object.DestroyImmediate(profile);
                Object.DestroyImmediate(baseLayer);
            }
        }

        [Test]
        public void TheEngine_DefaultsToBurst_AndBothModesGenerateTheSameTerrain()
        {
            const int resolution = 65;
            var data = new TerrainData { heightmapResolution = resolution, size = Size };
            var terrainObject = Terrain.CreateTerrainGameObject(data);
            var profile = TerrainProfile.Create(TerrainTemplate.Island);
            WithoutSequentialLayers(profile);
            var engine = LevelDesignerEngine.Create();
            try
            {
                engine.Terrain = terrainObject.GetComponent<Terrain>();
                engine.TerrainProfile = profile;
                engine.Randomness.SetFixedSeed(21);
                Assert.That(engine.Execution, Is.EqualTo(ExecutionMode.Burst));

                TerrainGeneration.Generate(engine);
                var burst = engine.Terrain.terrainData.GetHeights(0, 0, resolution, resolution);
                engine.Execution = ExecutionMode.Managed;
                TerrainGeneration.Generate(engine);
                var managed = engine.Terrain.terrainData.GetHeights(0, 0, resolution, resolution);

                AssertSame(managed, burst, 3f / 65535f);
            }
            finally
            {
                var current = engine.Terrain != null ? engine.Terrain.terrainData : null;
                Object.DestroyImmediate(engine.gameObject);
                Object.DestroyImmediate(terrainObject);
                if (current != null && current != data)
                    Object.DestroyImmediate(current);
                Object.DestroyImmediate(data);
                Object.DestroyImmediate(profile);
            }
        }
    }
}
