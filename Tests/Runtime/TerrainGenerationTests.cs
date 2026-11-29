using System;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Tests
{
    public class TerrainGenerationTests
    {
        private const int Resolution = 65;
        private static readonly Vector3 Size = new Vector3(500f, 100f, 500f);

        private LevelDesignerEngine engine;
        private TerrainData data;
        private GameObject terrainObject;
        private TerrainProfile profile;

        [SetUp]
        public void SetUp()
        {
            data = new TerrainData { heightmapResolution = Resolution, size = Size };
            terrainObject = Terrain.CreateTerrainGameObject(data);
            profile = TerrainProfile.Create(TerrainTemplate.Island);

            engine = LevelDesignerEngine.Create();
            engine.Terrain = terrainObject.GetComponent<Terrain>();
            engine.TerrainProfile = profile;
            // These tests compare with GenerateHeights, which is managed by default; Burst parity has its own tests.
            engine.Execution = ExecutionMode.Managed;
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
            Object.DestroyImmediate(profile);
        }

        // The terrain's current data: in play mode generation writes to a copy, not to the original asset.
        private TerrainData CurrentData => engine.Terrain.terrainData;

        private float[,] Heights() => CurrentData.GetHeights(0, 0, Resolution, Resolution);

        private static float[,] Compute(TerrainProfile profile, int seed) =>
            TerrainGeneration.GenerateHeights(profile, Resolution, Size, new SeededRandom(seed));

        // Unity stores heights as 16-bit values, so a height read back differs from the one written by up to one step.
        private const float StoredTolerance = 3f / 65535f;

        private static void AssertEqual(float[,] a, float[,] b, float tolerance = 1e-6f)
        {
            Assert.That(a.GetLength(0), Is.EqualTo(b.GetLength(0)));
            for (var y = 0; y < a.GetLength(0); y++)
            for (var x = 0; x < a.GetLength(1); x++)
                Assert.That(a[y, x], Is.EqualTo(b[y, x]).Within(tolerance), $"({x}, {y})");
        }

        [Test]
        public void SettingsSummary_SaysTheMainSettingsOfEachLayer()
        {
            Assert.That(new NoiseLayer { Combine = NoiseCombine.Subtract, Height = 0.25f }.SettingsSummary, Is.EqualTo("Subtract 0.25"));
            Assert.That(new IslandMaskLayer().SettingsSummary, Is.EqualTo("Circle 0.8"));
            Assert.That(new ArchipelagoMaskLayer { Count = 1 }.SettingsSummary, Is.EqualTo("1 island"));
            Assert.That(new HydraulicErosionLayer().SettingsSummary, Is.EqualTo("200 droplets/1k"));
            Assert.That(new ThermalErosionLayer().SettingsSummary, Is.EqualTo("35\u00B0, 50 passes"));
            Assert.That(new RiverLayer().SettingsSummary, Is.EqualTo("3 rivers"));
        }

        [Test]
        public void SameSeed_GivesSameHeights_DifferentSeedDiffers()
        {
            AssertEqual(Compute(profile, 5), Compute(profile, 5));

            var a = Compute(profile, 5);
            var b = Compute(profile, 6);
            var different = false;
            for (var y = 0; y < Resolution && !different; y++)
            for (var x = 0; x < Resolution; x++)
                different |= Mathf.Abs(a[y, x] - b[y, x]) > 1e-4f;
            Assert.That(different, Is.True);
        }

        [Test]
        public void IslandEdges_EndAtOrBelowSeaLevel()
        {
            var heights = Compute(profile, 11);
            for (var i = 0; i < Resolution; i++)
            {
                Assert.That(heights[0, i], Is.LessThanOrEqualTo(profile.SeaLevel + 1e-4f));
                Assert.That(heights[Resolution - 1, i], Is.LessThanOrEqualTo(profile.SeaLevel + 1e-4f));
                Assert.That(heights[i, 0], Is.LessThanOrEqualTo(profile.SeaLevel + 1e-4f));
                Assert.That(heights[i, Resolution - 1], Is.LessThanOrEqualTo(profile.SeaLevel + 1e-4f));
            }

            Assert.That(heights[Resolution / 2, Resolution / 2], Is.GreaterThan(profile.SeaLevel));
        }

        [Test]
        public void SeaLevel_NeverChangesTheHeights_OnlyWhatIsUnderWater()
        {
            foreach (TerrainTemplate template in Enum.GetValues(typeof(TerrainTemplate)))
            {
                profile.ApplyTemplate(template);

                profile.SeaLevel = 0.05f;
                var low = Compute(profile, 17);
                profile.SeaLevel = 0.6f;
                var high = Compute(profile, 17);

                AssertEqual(low, high);
            }
        }

        [Test]
        public void RaisingTheSeaLevel_FloodsMoreOfTheSameTerrain()
        {
            profile.SeaLevel = 0.15f;
            var heights = Compute(profile, 17);
            var landAtLow = heights.Cast<float>().Count(h => h > 0.15f);
            var landAtHigh = heights.Cast<float>().Count(h => h > 0.3f);

            Assert.That(landAtHigh, Is.LessThan(landAtLow));
        }

        [Test]
        public void IslandMask_BaseHeightIsItsOwnHeight_NotTiedToTheSeaLevel()
        {
            var layer = new IslandMaskLayer { BaseHeight = 0.2f, Radius = 0.5f };
            foreach (var seaLevel in new[] { 0.1f, 0.9f })
            {
                var heights = new float[Resolution, Resolution];
                for (var y = 0; y < Resolution; y++)
                for (var x = 0; x < Resolution; x++)
                    heights[y, x] = 0.6f;

                layer.Apply(heights, new HeightContext(Resolution, Size, seaLevel), new SeededRandom(1));

                Assert.That(heights[0, 0], Is.EqualTo(0.2f).Within(1e-5f), $"corner sits at the base height with sea level {seaLevel}");
                Assert.That(heights[Resolution / 2, Resolution / 2], Is.EqualTo(0.6f).Within(1e-5f));
            }
        }

        [Test]
        public void DisablingALayer_DoesNotChangeTheOthers()
        {
            // Stack: noise, ridged, mask. Disabling the ridged layer must leave the mask's own noise (coast) unchanged:
            // compare with a profile where the ridged layer has Strength 0 (same random draws, no effect).
            profile.Layers[1].Enabled = false;
            var disabled = Compute(profile, 21);

            profile.Layers[1].Enabled = true;
            profile.Layers[1].Strength = 0f;
            var zeroStrength = Compute(profile, 21);

            AssertEqual(disabled, zeroStrength);
        }

        [Test]
        public void Strength_Zero_HasNoEffect()
        {
            var noise = new NoiseLayer { Strength = 0f };
            var heights = new float[Resolution, Resolution];
            noise.Apply(heights, new HeightContext(Resolution, Size, 0.1f), new SeededRandom(1));

            foreach (var h in heights)
                Assert.That(h, Is.EqualTo(0f));
        }

        [Test]
        public void CombineModes_BehaveAsDocumented()
        {
            var context = new HeightContext(Resolution, Size, 0.1f);
            float[,] Start()
            {
                var h = new float[Resolution, Resolution];
                for (var y = 0; y < Resolution; y++)
                for (var x = 0; x < Resolution; x++)
                    h[y, x] = 0.5f;
                return h;
            }

            var layer = new NoiseLayer { Height = 0.4f, Scale = 100f };

            var added = Start();
            layer.Combine = NoiseCombine.Add;
            layer.Apply(added, context, new SeededRandom(2));

            var max = Start();
            layer.Combine = NoiseCombine.Max;
            layer.Apply(max, context, new SeededRandom(2));

            var subtracted = Start();
            layer.Combine = NoiseCombine.Subtract;
            layer.Apply(subtracted, context, new SeededRandom(2));

            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
            {
                Assert.That(added[y, x], Is.GreaterThanOrEqualTo(0.5f));
                Assert.That(max[y, x], Is.GreaterThanOrEqualTo(0.5f));
                Assert.That(max[y, x], Is.LessThanOrEqualTo(added[y, x] + 1e-5f));
                Assert.That(subtracted[y, x], Is.LessThanOrEqualTo(0.5f));
                // Add and Subtract at full strength are mirror images around the start value.
                Assert.That(added[y, x] - 0.5f, Is.EqualTo(0.5f - subtracted[y, x]).Within(1e-5f));
            }
        }

        [Test]
        public void Generate_WritesTheHeightmap()
        {
            engine.Randomness.SetFixedSeed(33);
            TerrainGeneration.Generate(engine);

            AssertEqual(Heights(), Compute(profile, 33), StoredTolerance);
        }

        [Test]
        public void Generate_WithoutFixedSeed_PicksNewSeed_WithFixed_KeepsIt()
        {
            engine.Randomness.UseFixedSeed = false;
            engine.Randomness.Seed = 1;
            TerrainGeneration.Generate(engine);
            Assert.That(engine.Randomness.Seed, Is.Not.EqualTo(1));

            engine.Randomness.SetFixedSeed(77);
            TerrainGeneration.Generate(engine);
            Assert.That(engine.Randomness.Seed, Is.EqualTo(77));
        }

        [Test]
        public void FailingCanGenerate_KeepsTheSeed()
        {
            engine.Randomness.UseFixedSeed = false;
            engine.Randomness.Seed = 9;
            engine.TerrainProfile = null;

            Assert.That(TerrainGeneration.CanGenerate(engine, out var problem), Is.False);
            Assert.That(problem, Is.Not.Empty);
            Assert.Throws<InvalidOperationException>(() => TerrainGeneration.Generate(engine));
            Assert.That(engine.Randomness.Seed, Is.EqualTo(9));
        }

        [Test]
        public void CanGenerate_ReportsEachMissingPiece()
        {
            profile.Layers.ForEach(layer => layer.Enabled = false);
            Assert.That(TerrainGeneration.CanGenerate(engine, out _), Is.False);

            profile.Layers.ForEach(layer => layer.Enabled = true);
            Assert.That(TerrainGeneration.CanGenerate(engine, out _), Is.True);

            engine.Terrain = null;
            Assert.That(TerrainGeneration.CanGenerate(engine, out _), Is.False);
        }

        [Test]
        public void InsideAScope_CallsContinueOneSequence()
        {
            engine.Randomness.SetFixedSeed(4);
            float[,] first, second;
            using (var scope = engine.BeginGeneration())
            {
                TerrainGeneration.Generate(engine);
                first = Heights();
                TerrainGeneration.Generate(engine);
                second = Heights();

                // The seed was chosen once for the whole scope.
                Assert.That(engine.Randomness.Seed, Is.EqualTo(scope.Seed));
            }

            // The first call starts the scope's sequence, so it matches a standalone generation from that seed...
            AssertEqual(first, Compute(profile, 4), StoredTolerance);

            // ...and the second continues it instead of restarting, so it is a different terrain.
            var different = false;
            for (var y = 0; y < Resolution && !different; y++)
            for (var x = 0; x < Resolution; x++)
                different |= Mathf.Abs(first[y, x] - second[y, x]) > 1e-4f;
            Assert.That(different, Is.True);
        }

        [Test]
        public void InPlayMode_GenerationWritesToACopy_AndLeavesTheAssetUntouched()
        {
            Assert.That(Application.isPlaying, Is.True, "Runtime tests run in play mode.");

            engine.Randomness.SetFixedSeed(8);
            TerrainGeneration.Generate(engine);
            var copy = CurrentData;
            Assert.That(copy, Is.Not.SameAs(data));
            Assert.That(terrainObject.GetComponent<TerrainCollider>().terrainData, Is.SameAs(copy));
            Assert.That(Heights().Cast<float>().Any(h => h > 0f), Is.True);
            Assert.That(data.GetHeights(0, 0, Resolution, Resolution).Cast<float>().All(h => h == 0f), Is.True);

            // Generating again reuses the copy instead of cloning every time.
            TerrainGeneration.Generate(engine);
            Assert.That(CurrentData, Is.SameAs(copy));
        }

        [Test]
        public void ResetTerrain_FlattensTheHeightmapBackToZero()
        {
            engine.Randomness.SetFixedSeed(8);
            TerrainGeneration.Generate(engine);
            Assert.That(Heights().Cast<float>().Any(h => h > 0f), Is.True);

            TerrainGeneration.ResetTerrain(engine);

            Assert.That(Heights().Cast<float>().All(h => h == 0f), Is.True);
        }

        [Test]
        public void ResetTerrain_InPlayMode_WorksOnTheCopy_AndLeavesTheAssetUntouched()
        {
            TerrainGeneration.Generate(engine);
            var copy = CurrentData;
            Assert.That(copy, Is.Not.SameAs(data));

            TerrainGeneration.ResetTerrain(engine);

            Assert.That(CurrentData, Is.SameAs(copy), "reuses the copy instead of cloning again");
            Assert.That(Heights().Cast<float>().All(h => h == 0f), Is.True);
            Assert.That(data.GetHeights(0, 0, Resolution, Resolution).Cast<float>().All(h => h == 0f), Is.True);
        }

        [Test]
        public void ResetTerrain_IsNotAGeneration_SoItKeepsTheSeedAndThePlacedObjects()
        {
            var child = new GameObject("Placed");
            child.transform.SetParent(engine.transform);
            engine.Randomness.UseFixedSeed = false;
            engine.Randomness.Seed = 9;
            TerrainGeneration.Generate(engine);
            var seedAfterGenerate = engine.Randomness.Seed;

            TerrainGeneration.ResetTerrain(engine);

            Assert.That(engine.Randomness.Seed, Is.EqualTo(seedAfterGenerate), "no seed is used or changed");
            Assert.That(engine.transform.childCount, Is.EqualTo(1), "placed objects are left alone");
        }

        [Test]
        public void ResetTerrain_DoesntNeedAProfile()
        {
            TerrainGeneration.Generate(engine);
            engine.TerrainProfile = null;

            Assert.That(TerrainGeneration.CanReset(engine, out _), Is.True);
            Assert.DoesNotThrow(() => TerrainGeneration.ResetTerrain(engine));
            Assert.That(Heights().Cast<float>().All(h => h == 0f), Is.True);
        }

        [Test]
        public void ResetTerrain_WithoutATerrain_ExplainsAndThrows()
        {
            engine.Terrain = null;

            Assert.That(TerrainGeneration.CanReset(engine, out var problem), Is.False);
            Assert.That(problem, Does.Contain("Terrain"));
            Assert.Throws<InvalidOperationException>(() => TerrainGeneration.ResetTerrain(engine));
            Assert.Throws<ArgumentNullException>(() => TerrainGeneration.CanReset(null, out _));
        }

        [Test]
        public void Generate_DoesNotTouchPlacedObjects()
        {
            var child = new GameObject("Placed");
            child.transform.SetParent(engine.transform);
            child.transform.position = new Vector3(1f, 2f, 3f);

            TerrainGeneration.Generate(engine);

            Assert.That(engine.transform.childCount, Is.EqualTo(1));
            Assert.That(child.transform.position, Is.EqualTo(new Vector3(1f, 2f, 3f)));
        }

        [Test]
        public void PlacementLandsOnTheGeneratedSurface()
        {
            engine.Randomness.SetFixedSeed(12);
            TerrainGeneration.Generate(engine);
            Physics.SyncTransforms();

            var centre = terrainObject.transform.position + new Vector3(Size.x * 0.5f, 0f, Size.z * 0.5f);
            Assert.That(ObjectPlacement.TryGetSurfacePoint(new Ray(centre + Vector3.up * 1000f, Vector3.down), out var hit), Is.True);

            var expected = CurrentData.GetInterpolatedHeight(0.5f, 0.5f) + terrainObject.transform.position.y;
            Assert.That(hit.point.y, Is.EqualTo(expected).Within(0.5f));
            Assert.That(hit.point.y, Is.GreaterThan(TerrainGeneration.SeaLevelWorldY(engine)));
        }

        [Test]
        public void SeaLevelWorldY_IsAFractionOfTheTerrainHeight()
        {
            profile.SeaLevel = 0.25f;
            Assert.That(TerrainGeneration.SeaLevelWorldY(engine), Is.EqualTo(25f).Within(1e-4f));
        }

        [Test]
        public void Templates_FillTheStack()
        {
            foreach (TerrainTemplate template in Enum.GetValues(typeof(TerrainTemplate)))
            {
                profile.ApplyTemplate(template);
                Assert.That(profile.Layers.Count, Is.GreaterThan(0), template.ToString());
                Assert.That(profile.HasEnabledLayers, Is.True, template.ToString());
            }
        }

        [Test]
        public void Template_Replace_ClearsLayersAndTakesTheSeaLevel()
        {
            profile.Layers.Add(new NoiseLayer());
            profile.SeaLevel = 0.7f;

            profile.ApplyTemplate(TerrainTemplate.Hills, TemplateMode.Replace);

            Assert.That(profile.Layers.Count, Is.EqualTo(2));
            Assert.That(profile.Layers[0], Is.TypeOf<NoiseLayer>());
            Assert.That(profile.Layers[1], Is.TypeOf<HydraulicErosionLayer>());
            Assert.That(profile.SeaLevel, Is.EqualTo(0.1f));
        }

        [Test]
        public void Template_Append_KeepsLayersAndSeaLevel_AndAddsTheTemplateAfter()
        {
            var existing = profile.Layers.ToList();
            profile.SeaLevel = 0.7f;

            profile.ApplyTemplate(TerrainTemplate.Mountains, TemplateMode.Append);

            Assert.That(profile.Layers.Count, Is.EqualTo(existing.Count + 4));
            Assert.That(profile.Layers.Take(existing.Count), Is.EqualTo(existing));
            Assert.That(profile.Layers.Last(), Is.TypeOf<RiverLayer>());
            Assert.That(profile.SeaLevel, Is.EqualTo(0.7f));
        }

        [Test]
        public void Template_IsOnlyAStartingPoint_ProfilesDontShareLayers()
        {
            profile.ApplyTemplate(TerrainTemplate.Hills);
            var other = TerrainProfile.Create(TerrainTemplate.Hills);
            try
            {
                ((NoiseLayer)profile.Layers[0]).Height = 0.9f;
                Assert.That(((NoiseLayer)other.Layers[0]).Height, Is.EqualTo(0.4f), "a new profile from the same template is unaffected");
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void ApplyTemplate_FromAnotherProfile_CopiesLayersAndSettings()
        {
            var source = TerrainProfile.Create(TerrainTemplate.Archipelago);
            try
            {
                ((NoiseLayer)source.Layers[0]).Height = 0.33f;
                source.Layers[1].Enabled = false;
                source.SeaLevel = 0.4f;

                profile.ApplyTemplate(source);

                Assert.That(profile.Layers.Select(l => l.GetType()), Is.EqualTo(source.Layers.Select(l => l.GetType())));
                Assert.That(((NoiseLayer)profile.Layers[0]).Height, Is.EqualTo(0.33f));
                Assert.That(profile.Layers[1].Enabled, Is.False);
                Assert.That(profile.SeaLevel, Is.EqualTo(0.4f));

                // Independent copies: editing one profile doesn't touch the other.
                Assert.That(profile.Layers[0], Is.Not.SameAs(source.Layers[0]));
                ((NoiseLayer)profile.Layers[0]).Height = 0.9f;
                Assert.That(((NoiseLayer)source.Layers[0]).Height, Is.EqualTo(0.33f));
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void ApplyTemplate_FromAnotherProfile_Append_KeepsSeaLevel()
        {
            var source = TerrainProfile.Create(TerrainTemplate.Hills);
            try
            {
                profile.SeaLevel = 0.6f;
                var count = profile.Layers.Count;

                profile.ApplyTemplate(source, TemplateMode.Append);

                Assert.That(profile.Layers.Count, Is.EqualTo(count + 2));
                Assert.That(profile.SeaLevel, Is.EqualTo(0.6f));
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void ApplyTemplate_FromItself_Appending_DuplicatesTheLayers()
        {
            var count = profile.Layers.Count;
            profile.ApplyTemplate(profile, TemplateMode.Append);

            Assert.That(profile.Layers.Count, Is.EqualTo(count * 2));
            Assert.That(profile.Layers[count], Is.Not.SameAs(profile.Layers[0]));
        }

        [Test]
        public void ApplyTemplate_FromNull_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => profile.ApplyTemplate((TerrainProfile)null));
        }

        [Test]
        public void Clone_CopiesSettings_AndSharesNothing()
        {
            var original = new RidgedNoiseLayer { Combine = NoiseCombine.Subtract, Height = 0.3f, Sharpness = 3f, Strength = 0.5f, Enabled = false };
            var clone = (RidgedNoiseLayer)original.Clone();

            Assert.That(clone, Is.Not.SameAs(original));
            Assert.That(clone.Combine, Is.EqualTo(NoiseCombine.Subtract));
            Assert.That(clone.Height, Is.EqualTo(0.3f));
            Assert.That(clone.Sharpness, Is.EqualTo(3f));
            Assert.That(clone.Strength, Is.EqualTo(0.5f));
            Assert.That(clone.Enabled, Is.False);
        }

        [Test]
        public void Subtract_WithNothingAboveToSubtractFrom_WarnsThatItDoesNothing()
        {
            var subtract = new NoiseLayer { Combine = NoiseCombine.Subtract };
            profile.Layers.Clear();
            profile.Layers.Add(subtract);

            Assert.That(subtract.GetWarning(profile.Layers, 0), Does.Contain("nothing to subtract"));

            // And it really does nothing: the terrain is flat 0 with or without it.
            var heights = Compute(profile, 3);
            Assert.That(heights.Cast<float>().All(h => h == 0f), Is.True);
        }

        [Test]
        public void Subtract_AfterALayerThatRaisesTheTerrain_HasNoWarning()
        {
            var subtract = new NoiseLayer { Combine = NoiseCombine.Subtract };
            foreach (var above in new HeightLayer[]
                     {
                         new NoiseLayer { Combine = NoiseCombine.Add },
                         new NoiseLayer { Combine = NoiseCombine.Max },
                         new RidgedNoiseLayer { Combine = NoiseCombine.Max },
                     })
            {
                profile.Layers.Clear();
                profile.Layers.Add(above);
                profile.Layers.Add(subtract);
                Assert.That(subtract.GetWarning(profile.Layers, 1), Is.Null, above.GetType().Name + " " + ((NoiseLayer)above).Combine);
            }
        }

        [Test]
        public void Subtract_WarnsWhenTheLayersAboveItDontActuallyRaiseAnything()
        {
            var subtract = new NoiseLayer { Combine = NoiseCombine.Subtract };
            var cases = new HeightLayer[]
            {
                new NoiseLayer { Combine = NoiseCombine.Add, Enabled = false },
                new NoiseLayer { Combine = NoiseCombine.Add, Strength = 0f },
                new NoiseLayer { Combine = NoiseCombine.Add, Height = 0f },
                new NoiseLayer { Combine = NoiseCombine.Subtract },
                new IslandMaskLayer(),
                new ArchipelagoMaskLayer(),
            };

            foreach (var above in cases)
            {
                profile.Layers.Clear();
                profile.Layers.Add(above);
                profile.Layers.Add(subtract);
                Assert.That(subtract.GetWarning(profile.Layers, 1), Does.Contain("nothing to subtract"), above.GetType().Name);
            }
        }

        [Test]
        public void Subtract_IgnoresLayersBelowIt_AndADisabledSubtractDoesntWarn()
        {
            var subtract = new NoiseLayer { Combine = NoiseCombine.Subtract };
            profile.Layers.Clear();
            profile.Layers.Add(subtract);
            profile.Layers.Add(new NoiseLayer { Combine = NoiseCombine.Add });

            Assert.That(subtract.GetWarning(profile.Layers, 0), Does.Contain("nothing to subtract"), "a layer below doesn't count");

            subtract.Enabled = false;
            Assert.That(subtract.GetWarning(profile.Layers, 0), Is.Null);
        }

        [Test]
        public void AddAndMax_NeverWarnAboutTheirPosition()
        {
            foreach (var combine in new[] { NoiseCombine.Add, NoiseCombine.Max })
            {
                var layer = new NoiseLayer { Combine = combine };
                profile.Layers.Clear();
                profile.Layers.Add(layer);
                Assert.That(layer.GetWarning(profile.Layers, 0), Is.Null, combine.ToString());
            }
        }

        [Test]
        public void BuiltInLayers_ExplainWhatTheyAreFor()
        {
            var layers = new HeightLayer[] { new NoiseLayer(), new RidgedNoiseLayer(), new IslandMaskLayer(), new ArchipelagoMaskLayer() };

            foreach (var layer in layers)
            {
                Assert.That(layer.Summary, Is.Not.Empty, layer.DisplayName);
                Assert.That(layer.Summary.Length, Is.LessThan(40), layer.DisplayName + " summary is a few words");
                Assert.That(layer.Summary, Does.Not.Contain("/"), layer.DisplayName + " summary must not create a submenu");
                Assert.That(layer.Description, Is.Not.Empty, layer.DisplayName);
            }

            Assert.That(layers.Select(l => l.Summary).Distinct().Count(), Is.EqualTo(layers.Length));
            Assert.That(layers.Select(l => l.Description).Distinct().Count(), Is.EqualTo(layers.Length));
            // The point of the ridged layer: how it differs from plain noise and how to combine them.
            Assert.That(new RidgedNoiseLayer().Description, Does.Contain("Noise").And.Contain("Max"));
        }

        [Test]
        public void Settings_ClampInvalidValues()
        {
            var noise = new NoiseLayer { Height = 5f, Scale = -3f, Octaves = 99, Persistence = 2f, Lacunarity = 0f, Strength = 3f };
            Assert.That(noise.Height, Is.EqualTo(1f));
            Assert.That(noise.Scale, Is.EqualTo(1f));
            Assert.That(noise.Octaves, Is.EqualTo(8));
            Assert.That(noise.Persistence, Is.EqualTo(1f));
            Assert.That(noise.Lacunarity, Is.EqualTo(1f));
            Assert.That(noise.Strength, Is.EqualTo(1f));
        }
    }
}
