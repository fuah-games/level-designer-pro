using System;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Placement;
using FuahGames.LevelDesignerPro.Areas;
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
    /// Code API for generating terrain. The Editor's Terrain Generation section uses this same API.
    /// </summary>
    public static class TerrainGeneration
    {
        [NoAutoStaticsCleanup]
        private static readonly Dictionary<Type, ProfilerMarker> LayerMarkers = new Dictionary<Type, ProfilerMarker>();
        private static readonly ProfilerMarker GenerateMarker = new ProfilerMarker("LDP.Terrain.GenerateHeights");
        private static readonly ProfilerMarker WriteMarker = new ProfilerMarker("LDP.Terrain.SetHeights");

        // Set by the Editor assembly: records the terrain data for Undo in edit mode, before its heights change.
        [NoAutoStaticsCleanup]
        internal static Action<TerrainData, string> EditorRecordTerrain;

        // Set by the Editor assembly: registers a created river surface for Undo, and destroys one with Undo.
        [NoAutoStaticsCleanup]
        internal static Action<GameObject, string> EditorRegisterCreated;
        [NoAutoStaticsCleanup]
        internal static Action<GameObject> EditorDestroy;

        /// <summary>
        /// Whether <see cref="Generate"/> can run on <paramref name="engine"/>. When it can't, <paramref name="problem"/> says why.
        /// </summary>
        /// <param name="engine">The engine to check.</param>
        /// <param name="problem">Why it can't run, ready to show to a user; null when it can.</param>
        /// <returns>True when it can run.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static bool CanGenerate(LevelDesignerEngine engine, out string problem)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));

            if (engine.Terrain == null)
                problem = "Assign a Terrain to generate on.";
            else if (engine.Terrain.terrainData == null)
                problem = "The Terrain has no Terrain Data.";
            else if (engine.TerrainProfile == null)
                problem = "Assign a Terrain Profile to generate from.";
            else if (!engine.TerrainProfile.HasEnabledLayers)
                problem = "The Terrain Profile has no enabled layers.";
            else
                problem = null;

            return problem == null;
        }

        /// <summary>
        /// Rewrites the heightmap of the engine's <see cref="LevelDesignerEngine.Terrain"/> from its
        /// <see cref="LevelDesignerEngine.TerrainProfile"/>. This is one generation: it uses the engine's seed (or
        /// joins the open <see cref="LevelDesignerEngine.BeginGeneration"/> scope), and in edit mode it is one Undo step.
        /// Placed objects are left where they are. River layers with a <see cref="RiverLayer.SurfaceMaterial"/> get their
        /// surface rebuilt under the terrain (see <see cref="RiverSurfaceObject"/>).
        /// </summary>
        /// <remarks>
        /// In play mode the terrain gets its own copy of its data first, so the asset on disk is never modified.
        /// </remarks>
        /// <param name="engine">The engine to use.</param>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        /// <exception cref="InvalidOperationException">See <see cref="CanGenerate"/>.</exception>
        public static void Generate(LevelDesignerEngine engine)
        {
            if (!CanGenerate(engine, out var problem))
                throw new InvalidOperationException(problem);

            ObjectPlacement.InGeneration(engine, $"Generate {engine.name} Terrain", random =>
            {
                var data = engine.PrepareTerrainData();
                var heights = GenerateHeights(engine.TerrainProfile, data.heightmapResolution, data.size, random, engine.Execution, engine.BlockedAreas);

                if (!Application.isPlaying)
                    EditorRecordTerrain?.Invoke(data, "Generate Terrain");

                using (WriteMarker.Auto())
                    data.SetHeights(0, 0, heights);

                // On the final ground, so it fits what the layers after the rivers did.
                RiverSurfaceObject.Rebuild(engine.Terrain, engine.TerrainProfile.Layers);

                // Same generation, so one seed and one Undo step; it draws after the heights, which it doesn't change.
                if (engine.PaintAfterGenerating && TerrainTexturing.CanPaint(engine, out _))
                    TerrainTexturing.PaintWith(engine, random);
                return heights;
            });
        }

        /// <summary>
        /// Whether <see cref="ResetTerrain"/> can run on <paramref name="engine"/>. When it can't, <paramref name="problem"/> says why.
        /// </summary>
        /// <param name="engine">The engine to check.</param>
        /// <param name="problem">Why it can't run, ready to show to a user; null when it can.</param>
        /// <returns>True when it can run.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static bool CanReset(LevelDesignerEngine engine, out string problem)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));

            if (engine.Terrain == null)
                problem = "Assign a Terrain to reset.";
            else if (engine.Terrain.terrainData == null)
                problem = "The Terrain has no Terrain Data.";
            else
                problem = null;

            return problem == null;
        }

        /// <summary>
        /// Flattens the heightmap of the engine's <see cref="LevelDesignerEngine.Terrain"/> back to 0, as a new terrain
        /// starts (the counterpart of <see cref="ObjectPlacement.ClearPlaced"/> for the ground). Handy to start a test
        /// over. It is not a generation: no seed is used or changed, the profile isn't needed, and placed objects and
        /// textures are left alone; river surfaces are removed. In edit mode it is one Undo step; in play mode it works on the terrain's own copy of
        /// the data, like <see cref="Generate"/>.
        /// </summary>
        /// <param name="engine">The engine to use.</param>
        /// <exception cref="InvalidOperationException">The engine has no terrain to reset.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static void ResetTerrain(LevelDesignerEngine engine)
        {
            if (!CanReset(engine, out var problem))
                throw new InvalidOperationException(problem);

            var data = engine.PrepareTerrainData();
            var flat = new float[data.heightmapResolution, data.heightmapResolution];

            if (!Application.isPlaying)
                EditorRecordTerrain?.Invoke(data, "Reset Terrain");

            using (WriteMarker.Auto())
                data.SetHeights(0, 0, flat);

            RiverSurfaceObject.Clear(engine.Terrain);
        }

        /// <summary>
        /// Computes the heights a profile gives, without touching any terrain: <c>[row, column]</c>, normalized 0-1.
        /// Each layer gets its own random sequence drawn from <paramref name="random"/> in stack order, even when it is
        /// disabled, so switching a layer on or off doesn't change the others.
        /// </summary>
        /// <remarks>
        /// <paramref name="mode"/> picks how the per-cell loops run: <see cref="ExecutionMode.Managed"/> (plain C#, the
        /// default here) or <see cref="ExecutionMode.Burst"/> (jobs; the same heights within float
        /// rounding). A layer without a Burst version runs managed inside a Burst generation.
        /// <para>
        /// <paramref name="blockedAreas"/> (the engine's blocked areas, for example) are kept clear: islands and river paths avoid
        /// them while the layers run, and once they have all run the ground inside is flattened to each area's height.
        /// </para>
        /// </remarks>
        /// <param name="profile">The layers and sea level.</param>
        /// <param name="resolution">Heightmap samples per side.</param>
        /// <param name="size">World size of the terrain in meters.</param>
        /// <param name="random">Source of randomness.</param>
        /// <param name="mode">How the loops run.</param>
        /// <param name="blockedAreas">Areas to keep clear, or null.</param>
        /// <returns>The heights, <c>[row, column]</c> from 0 to 1.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="profile"/> or <paramref name="random"/> is
        /// null.</exception>
        public static float[,] GenerateHeights(TerrainProfile profile, int resolution, Vector3 size, SeededRandom random, ExecutionMode mode = ExecutionMode.Managed, IReadOnlyList<BlockedArea> blockedAreas = null)
        {
            if (profile == null)
                throw new ArgumentNullException(nameof(profile));
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            var context = new HeightContext(resolution, size, profile.SeaLevel, blockedAreas);
            if (mode == ExecutionMode.Burst)
                return GenerateHeightsBurst(profile, context, random);

            var heights = new float[context.Resolution, context.Resolution];

            using (GenerateMarker.Auto())
            {
                foreach (var layer in profile.Layers)
                {
                    var layerRandom = new SeededRandom((int)(random.NextUInt() & int.MaxValue));
                    if (layer == null || !layer.Enabled)
                        continue;

                    // A layer limited to an area is blended back by its weight (times its own Strength).
                    var weights = layer.AreaOfEffect.WeightMap(context);
                    var before = weights != null ? (float[,])heights.Clone() : null;

                    using (MarkerFor(layer).Auto())
                        layer.Apply(heights, context, layerRandom);

                    if (weights != null)
                        BlendByWeights(heights, before, weights, context.Resolution);
                }
            }

            BlockedAreaFlattening.Apply(heights, context);
            return heights;
        }

        private static float[,] GenerateHeightsBurst(TerrainProfile profile, HeightContext context, SeededRandom random)
        {
            var resolution = context.Resolution;
            var native = new NativeArray<float>(resolution * resolution, Allocator.TempJob);
            try
            {
                using (GenerateMarker.Auto())
                {
                    foreach (var layer in profile.Layers)
                    {
                        var layerRandom = new SeededRandom((int)(random.NextUInt() & int.MaxValue));
                        if (layer == null || !layer.Enabled)
                            continue;

                        // A limited layer: its weights are computed by a job, and its result is blended back afterwards.
                        var limited = layer.AreaOfEffect.Limit;
                        var before = limited ? new NativeArray<float>(native, Allocator.TempJob) : default;
                        var nativeWeights = limited ? new NativeArray<float>(resolution * resolution, Allocator.TempJob, NativeArrayOptions.UninitializedMemory) : default;
                        try
                        {
                            if (limited)
                                layer.AreaOfEffect.WeightJob(context, nativeWeights).Schedule(resolution, 4).Complete();

                            using (MarkerFor(layer).Auto())
                            {
                                if (!layer.TryApplyBurst(native, context, layerRandom))
                                    ApplyManaged(layer, native, context, layerRandom);
                            }

                            if (limited)
                                new AreaBlendJob { Heights = native, Before = before, Weights = nativeWeights, Resolution = resolution }.Schedule(resolution, 4).Complete();
                        }
                        finally
                        {
                            if (limited)
                            {
                                before.Dispose();
                                nativeWeights.Dispose();
                            }
                        }
                    }
                }

                var heights = new float[resolution, resolution];
                for (var y = 0; y < resolution; y++)
                for (var x = 0; x < resolution; x++)
                    heights[y, x] = native[y * resolution + x];
                BlockedAreaFlattening.Apply(heights, context);
                return heights;
            }
            finally
            {
                native.Dispose();
            }
        }

        // lerp(before, after, weight) per cell: the layer only has its effect where its area of effect says so.
        private static void BlendByWeights(float[,] heights, float[,] before, float[] weights, int resolution)
        {
            for (var y = 0; y < resolution; y++)
            for (var x = 0; x < resolution; x++)
                heights[y, x] = Mathf.Lerp(before[y, x], heights[y, x], weights[y * resolution + x]);
        }

        // For a layer with no Burst version: round trip through a managed heightmap.
        private static void ApplyManaged(HeightLayer layer, NativeArray<float> native, HeightContext context, SeededRandom random)
        {
            var resolution = context.Resolution;
            var heights = new float[resolution, resolution];
            for (var y = 0; y < resolution; y++)
            for (var x = 0; x < resolution; x++)
                heights[y, x] = native[y * resolution + x];

            layer.Apply(heights, context, random);

            for (var y = 0; y < resolution; y++)
            for (var x = 0; x < resolution; x++)
                native[y * resolution + x] = heights[y, x];
        }

        /// <summary>World Y of the sea surface of the engine's terrain. Use it with the prefab height filters.</summary>
        /// <param name="engine">The engine to use.</param>
        /// <returns>The height in world units.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="engine"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The engine has no terrain or terrain profile.</exception>
        public static float SeaLevelWorldY(LevelDesignerEngine engine)
        {
            if (engine == null)
                throw new ArgumentNullException(nameof(engine));
            if (engine.Terrain == null || engine.Terrain.terrainData == null || engine.TerrainProfile == null)
                throw new InvalidOperationException("The engine needs a Terrain and a Terrain Profile.");

            return engine.Terrain.transform.position.y + engine.TerrainProfile.SeaLevel * engine.Terrain.terrainData.size.y;
        }

        private static ProfilerMarker MarkerFor(HeightLayer layer)
        {
            var type = layer.GetType();
            if (!LayerMarkers.TryGetValue(type, out var marker))
            {
                marker = new ProfilerMarker($"LDP.Terrain.{type.Name}");
                LayerMarkers[type] = marker;
            }

            return marker;
        }
    }
}
