using System;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Placement;
using FuahGames.LevelDesignerPro.Terrains.Jobs;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine;
#if UNITY_6000_6_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// Code API for painting a terrain's textures from a <see cref="TextureProfile"/>. The Editor's Texture Painting
    /// section uses this same API.
    /// </summary>
    public static class TerrainTexturing
    {
        private static readonly ProfilerMarker WeightsMarker = new ProfilerMarker("LDP.Terrain.TextureWeights");
        private static readonly ProfilerMarker WriteMarker = new ProfilerMarker("LDP.Terrain.SetAlphamaps");

        // Set by the Editor assembly: records the terrain data and its splatmaps for Undo in edit mode, before they change.
        [NoAutoStaticsCleanup]
        internal static Action<TerrainData, string> EditorRecordTextures;

        /// <summary>
        /// Whether <see cref="Paint"/> can run on <paramref name="engine"/>. When it can't, <paramref name="problem"/> says why.
        /// </summary>
        /// <param name="engine">The engine to check.</param>
        /// <param name="problem">Why it can't run, ready to show to a user; null when it can.</param>
        /// <returns>True when it can run.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static bool CanPaint(LevelDesignerEngine engine, out string problem)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));

            if (engine.Terrain == null)
                problem = "Assign a Terrain to paint.";
            else if (engine.Terrain.terrainData == null)
                problem = "The Terrain has no Terrain Data.";
            else if (engine.TextureProfile == null)
                problem = "Assign a Texture Profile to paint from.";
            else if (!engine.TextureProfile.CanPaint)
                problem = "The Texture Profile needs a Base Layer.";
            else
                problem = null;

            return problem == null;
        }

        /// <summary>
        /// Paints the engine's <see cref="LevelDesignerEngine.TextureProfile"/> onto its terrain, from the terrain's current
        /// heights: the profile's layers replace the terrain's layers and its splatmap is rewritten. This is one generation
        /// (the seed shapes the rules' noise; it joins an open <see cref="LevelDesignerEngine.BeginGeneration"/> scope), and in
        /// edit mode it is one Undo step. Placed objects and heights are left alone.
        /// </summary>
        /// <remarks>In play mode the terrain gets its own copy of its data first, so the asset on disk is never modified.</remarks>
        /// <param name="engine">The engine to use.</param>
        /// <exception cref="InvalidOperationException">See <see cref="CanPaint"/>.</exception>
        public static void Paint(LevelDesignerEngine engine)
        {
            if (!CanPaint(engine, out var problem))
                throw new InvalidOperationException(problem);

            ObjectPlacement.InGeneration(engine, $"Paint {engine.name} Textures", random =>
            {
                PaintWith(engine, random);
                return 0;
            });
        }

        /// <summary>
        /// Whether <see cref="ResetTextures"/> can run on <paramref name="engine"/>: it needs what <see cref="Paint"/> needs.
        /// When it can't, <paramref name="problem"/> says why.
        /// </summary>
        /// <param name="engine">The engine to check.</param>
        /// <param name="problem">Why it can't run, ready to show to a user; null when it can.</param>
        /// <returns>True when it can run.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static bool CanReset(LevelDesignerEngine engine, out string problem) => CanPaint(engine, out problem);

        /// <summary>
        /// Covers the engine's terrain with the texture profile's Base Layer only, as if the profile had no rules: handy to
        /// start a test over. It is not a generation: no seed is used or changed, and heights and placed objects are left
        /// alone. In edit mode it is one Undo step; in play mode it works on the terrain's own copy of the data, like
        /// <see cref="Paint"/>.
        /// </summary>
        /// <param name="engine">The engine to use.</param>
        /// <exception cref="InvalidOperationException">See <see cref="CanReset"/>.</exception>
        public static void ResetTextures(LevelDesignerEngine engine)
        {
            if (!CanReset(engine, out var problem))
                throw new InvalidOperationException(problem);

            var data = engine.PrepareTerrainData();
            var resolution = data.alphamapResolution;
            var weights = new float[resolution, resolution, 1];
            for (var y = 0; y < resolution; y++)
            for (var x = 0; x < resolution; x++)
                weights[y, x, 0] = 1f;

            if (!Application.isPlaying)
                EditorRecordTextures?.Invoke(data, "Reset Textures");

            data.terrainLayers = new[] { engine.TextureProfile.BaseLayer };
            using (WriteMarker.Auto())
                data.SetAlphamaps(0, 0, weights);
        }

        // Paints inside a generation that is already open (Paint, or Generate Terrain with paint after generating).
        internal static void PaintWith(LevelDesignerEngine engine, SeededRandom random)
        {
            var data = engine.PrepareTerrainData();
            var profile = engine.TextureProfile;
            var heights = data.GetHeights(0, 0, data.heightmapResolution, data.heightmapResolution);
            var seaLevel = engine.TerrainProfile != null ? engine.TerrainProfile.SeaLevel : 0f;
            var weights = ComputeWeights(profile, heights, data.size, seaLevel, data.alphamapResolution, random, engine.Execution, RiversOf(engine.TerrainProfile));

            if (!Application.isPlaying)
                EditorRecordTextures?.Invoke(data, "Paint Textures");

            data.terrainLayers = profile.TerrainLayers();
            using (WriteMarker.Auto())
                data.SetAlphamaps(0, 0, weights);
        }

        // The rivers the profile's Rivers layers made the last time the terrain was generated.
        private static List<River> RiversOf(TerrainProfile terrainProfile)
        {
            var rivers = new List<River>();
            if (terrainProfile == null)
                return rivers;

            foreach (var layer in terrainProfile.Layers)
            {
                if (layer is RiverLayer riverLayer && riverLayer.Enabled)
                    rivers.AddRange(riverLayer.LastRivers);
            }

            return rivers;
        }

        /// <summary>
        /// Computes the splatmap a profile gives for some heights, without touching any terrain: <c>[row, column, layer]</c>,
        /// where layer 0 is the profile's base layer and the others follow <see cref="TextureProfile.PaintingRules"/>. At
        /// every cell the weights add up to 1. Rules are painted in order, each taking its coverage from the layers below.
        /// Each rule gets its own random sequence drawn from <paramref name="random"/> in list order, even when it is
        /// disabled, so switching a rule on or off doesn't change the others' noise.
        /// </summary>
        /// <param name="profile">The base layer and rules.</param>
        /// <param name="heights">Heightmap <c>[row, column]</c>, normalized 0-1.</param>
        /// <param name="size">World size of the terrain in meters.</param>
        /// <param name="seaLevel">Sea level as a fraction (0-1) of the terrain's height: only where rules with <see cref="HeightReference.SeaLevel"/> measure from.</param>
        /// <param name="resolution">Splatmap samples per side.</param>
        /// <param name="random">Source of randomness for the rules' noise.</param>
        /// <param name="mode">How the loop runs: <see cref="ExecutionMode.Managed"/> (plain C#) or <see cref="ExecutionMode.Burst"/> (jobs, the same weights within float rounding).</param>
        /// <param name="rivers">The rivers rules with <see cref="TextureRule.NearRivers"/> measure from (for example <see cref="RiverLayer.LastRivers"/>). Null or empty: those rules paint nothing.</param>
        /// <returns>The weights, <c>[row, column, layer]</c>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="profile"/> or <paramref name="heights"/> or
        /// <paramref name="random"/> is null.</exception>
        public static float[,,] ComputeWeights(TextureProfile profile, float[,] heights, Vector3 size, float seaLevel, int resolution, SeededRandom random, ExecutionMode mode = ExecutionMode.Managed, IReadOnlyList<River> rivers = null)
        {
            if (profile == null)
                throw new ArgumentNullException(nameof(profile));
            if (heights == null)
                throw new ArgumentNullException(nameof(heights));
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            resolution = Mathf.Max(2, resolution);
            var rules = new System.Collections.Generic.List<TextureRule>();
            var noises = new System.Collections.Generic.List<GradientNoise>();
            foreach (var rule in profile.Rules)
            {
                var ruleRandom = new SeededRandom((int)(random.NextUInt() & int.MaxValue));
                if (!TextureProfile.IsPainting(rule))
                    continue;
                rules.Add(rule);
                noises.Add(new GradientNoise(ruleRandom));
            }

            // The distance to the nearest river, only worked out when a rule asks for it.
            float[] riverDistances = null;
            var reach = -1f;
            foreach (var rule in rules)
            {
                if (rule.NearRivers)
                    reach = Mathf.Max(reach, rule.RiverDistance + rule.RiverBlend);
            }

            if (reach >= 0f && rivers != null && rivers.Count > 0)
                riverDistances = RiverDistanceField.Compute(rivers, resolution, size, reach);

            if (mode == ExecutionMode.Burst)
                return ComputeWeightsBurst(rules, noises, heights, size, seaLevel, resolution, riverDistances);

            var channels = rules.Count + 1;
            var weights = new float[resolution, resolution, channels];
            var seaMeters = Mathf.Clamp01(seaLevel) * size.y;
            var heightRes = heights.GetLength(0);

            using (WeightsMarker.Auto())
            {
                for (var row = 0; row < resolution; row++)
                {
                    var v = row / (float)(resolution - 1);
                    for (var column = 0; column < resolution; column++)
                    {
                        var u = column / (float)(resolution - 1);
                        var meters = Sample(heights, heightRes, u, v) * size.y;
                        var slope = SlopeDegrees(heights, heightRes, u, v, size);

                        weights[row, column, 0] = 1f;
                        for (var i = 0; i < rules.Count; i++)
                        {
                            var rule = rules[i];
                            var height = rule.HeightReference == HeightReference.SeaLevel ? meters - seaMeters : meters;
                            var coverage = rule.Strength * rule.Coverage(height, slope);
                            if (rule.UsesCurvature && coverage > 0f)
                                coverage *= rule.CurvatureCoverage(Curvature(heights, heightRes, u, v, size, rule.CurvatureRadius));
                            if (rule.NearRivers)
                                coverage *= rule.RiverCoverage(riverDistances != null ? riverDistances[row * resolution + column] : float.MaxValue);
                            if (coverage > 0f && rule.NoiseAmount > 0f)
                                coverage *= NoiseFactor(rule, noises[i], u * size.x, v * size.z);

                            // Paint over what is below: everything painted so far gives way by the rule's coverage.
                            for (var j = 0; j <= i; j++)
                                weights[row, column, j] *= 1f - coverage;
                            weights[row, column, i + 1] = coverage;
                        }
                    }
                }
            }

            return weights;
        }

        private static float[,,] ComputeWeightsBurst(System.Collections.Generic.List<TextureRule> rules, System.Collections.Generic.List<GradientNoise> noises, float[,] heights, Vector3 size, float seaLevel, int resolution, float[] riverDistances)
        {
            var heightResolution = heights.GetLength(0);
            var channels = rules.Count + 1;
            var nativeHeights = new NativeArray<float>(heightResolution * heightResolution, Allocator.TempJob);
            var ruleData = new NativeArray<TextureRuleData>(rules.Count, Allocator.TempJob);
            var permutations = new NativeArray<byte>(Mathf.Max(1, rules.Count) * NoiseTable.TableLength, Allocator.TempJob);
            var nativeWeights = new NativeArray<float>(resolution * resolution * channels, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var nativeRivers = new NativeArray<float>(riverDistances != null ? riverDistances : new float[1], Allocator.TempJob);
            try
            {
                for (var y = 0; y < heightResolution; y++)
                for (var x = 0; x < heightResolution; x++)
                    nativeHeights[y * heightResolution + x] = heights[y, x];

                for (var i = 0; i < rules.Count; i++)
                {
                    var start = i * NoiseTable.TableLength;
                    NativeArray<byte>.Copy(noises[i].Permutation, 0, permutations, start, NoiseTable.TableLength);
                    ruleData[i] = TextureRuleData.From(rules[i], start, noises[i]);
                }

                using (WeightsMarker.Auto())
                {
                    new TextureWeightsJob
                    {
                        Heights = nativeHeights,
                        Rules = ruleData,
                        Permutations = permutations,
                        RiverDistances = nativeRivers,
                        HasRivers = riverDistances != null,
                        Weights = nativeWeights,
                        HeightResolution = heightResolution,
                        Resolution = resolution,
                        SizeX = size.x,
                        SizeY = size.y,
                        SizeZ = size.z,
                        SeaMeters = Mathf.Clamp01(seaLevel) * size.y,
                    }.Schedule(resolution, 4).Complete();
                }

                var weights = new float[resolution, resolution, channels];
                for (var y = 0; y < resolution; y++)
                for (var x = 0; x < resolution; x++)
                for (var k = 0; k < channels; k++)
                    weights[y, x, k] = nativeWeights[(y * resolution + x) * channels + k];
                return weights;
            }
            finally
            {
                nativeHeights.Dispose();
                ruleData.Dispose();
                permutations.Dispose();
                nativeWeights.Dispose();
                nativeRivers.Dispose();
            }
        }

        // Noise in 0-1 around 0.5 is stretched so patches have real gaps, then mixed in by the rule's amount.
        private static float NoiseFactor(TextureRule rule, GradientNoise noise, float x, float z)
        {
            var value = noise.Fbm(x / rule.NoiseScale, z / rule.NoiseScale, 3, 0.5f, 2f);
            var patch = Mathf.Clamp01((value - 0.5f) * 3f + 0.5f);
            return Mathf.Lerp(1f, patch, rule.NoiseAmount);
        }

        // Bilinear height at (u, v) in 0-1.
        private static float Sample(float[,] heights, int resolution, float u, float v)
        {
            var x = Mathf.Clamp01(u) * (resolution - 1);
            var y = Mathf.Clamp01(v) * (resolution - 1);
            var x0 = Mathf.Min((int)x, resolution - 2);
            var y0 = Mathf.Min((int)y, resolution - 2);
            var fx = x - x0;
            var fy = y - y0;
            var bottom = Mathf.Lerp(heights[y0, x0], heights[y0, x0 + 1], fx);
            var top = Mathf.Lerp(heights[y0 + 1, x0], heights[y0 + 1, x0 + 1], fx);
            return Mathf.Lerp(bottom, top, fy);
        }

        // Meters the ground at (u, v) lies above the average of eight points on a circle of `radius` meters around it.
        private static float Curvature(float[,] heights, int resolution, float u, float v, Vector3 size, float radius)
        {
            var du = radius / size.x;
            var dv = radius / size.z;
            var sum = 0f;
            for (var k = 0; k < 8; k++)
            {
                var angle = k * (Mathf.PI / 4f);
                sum += Sample(heights, resolution, u + Mathf.Cos(angle) * du, v + Mathf.Sin(angle) * dv);
            }

            return (Sample(heights, resolution, u, v) - sum / 8f) * size.y;
        }

        // Slope in degrees from flat, from the height difference one heightmap cell either side.
        private static float SlopeDegrees(float[,] heights, int resolution, float u, float v, Vector3 size)
        {
            var step = 1f / (resolution - 1);
            var dx = (Sample(heights, resolution, u + step, v) - Sample(heights, resolution, u - step, v)) * size.y / (2f * step * size.x);
            var dz = (Sample(heights, resolution, u, v + step) - Sample(heights, resolution, u, v - step)) * size.y / (2f * step * size.z);
            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
        }
    }
}
