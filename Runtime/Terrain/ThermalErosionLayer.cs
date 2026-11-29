using System;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Terrains.Jobs;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// Thermal erosion (talus slides): ground steeper than the <see cref="TalusAngle"/> crumbles, and the material slides
    /// down to the lower neighbours, so cliffs soften into scree slopes and sharp peaks round off. Each pass moves some
    /// material between neighbouring cells, so a few dozen passes settle the slopes.
    /// </summary>
    [Serializable]
    public sealed class ThermalErosionLayer : HeightLayer
    {
        [SerializeField]
        [Range(1f, 89f)]
        [Tooltip("The steepest slope, in degrees from flat, the ground keeps. Anything steeper crumbles and slides down. Lower values give gentler slopes.")]
        private float talusAngle = 35f;

        [SerializeField]
        [Range(1, 500)]
        [Tooltip("How many passes of sliding. Material moves one cell per pass, so more passes (and larger heightmaps) settle the slopes closer to the Talus Angle, and take longer.")]
        private int iterations = 50;

        /// <summary>The steepest slope the ground keeps, in degrees from flat (1-89).</summary>
        public float TalusAngle
        {
            get => talusAngle;
            set => talusAngle = Mathf.Clamp(value, 1f, 89f);
        }

        /// <summary>How many sliding passes run (1-500).</summary>
        public int Iterations
        {
            get => iterations;
            set => iterations = Mathf.Clamp(value, 1, 500);
        }

        /// <inheritdoc/>
        public override string DisplayName => "Thermal Erosion";

        /// <inheritdoc/>
        public override string SettingsSummary => $"{Short(talusAngle)}\u00B0, {iterations} passes";

        /// <inheritdoc/>
        public override string Summary => "crumbling steep slopes";

        /// <inheritdoc/>
        public override string Description =>
            "Slides material down ground that is steeper than the Talus Angle, so cliffs soften into scree slopes and sharp peaks round off, " +
            "like rock crumbling over time. It doesn't carve valleys (use Hydraulic Erosion for that): it only limits how steep the ground can be. " +
            "Put it after the layers that make the ground and before the island masks. A lower Talus Angle gives gentler terrain, and more Iterations settle it further (material moves one cell per pass, so large steep terrain needs many).";

        /// <inheritdoc/>
        public override string GetWarning(IReadOnlyList<HeightLayer> stack, int index)
        {
            var warning = base.GetWarning(stack, index);
            if (warning != null || !Enabled)
                return warning;

            if (HasGroundAbove(stack, index))
                return null;

            return AreaOfEffect.Limit
                ? "There is nothing to smooth inside this layer's area: no enabled layer above adds height there, and the terrain starts flat at 0."
                : "There is nothing to smooth: no enabled layer above this one adds height, and the terrain starts flat at 0.";
        }

        // The eight neighbours, in the order the flows are stored: direction d is the opposite of 7 - d.
        internal static void Direction(int d, out int dx, out int dy, out float distance)
        {
            var cell = d < 4 ? d : d + 1;
            dx = cell % 3 - 1;
            dy = cell / 3 - 1;
            distance = dx != 0 && dy != 0 ? 1.41421356f : 1f;
        }

        /// <inheritdoc/>
        public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
        {
            if (Strength <= 0f)
                return;

            var resolution = context.Resolution;
            var cellSize = context.Size.x / (resolution - 1f);
            var toCells = context.Size.y / cellSize;
            var talus = Mathf.Tan(talusAngle * Mathf.Deg2Rad);
            var count = resolution * resolution;

            var original = new float[count];
            var map = new float[count];
            for (var y = 0; y < resolution; y++)
            for (var x = 0; x < resolution; x++)
            {
                original[y * resolution + x] = heights[y, x];
                map[y * resolution + x] = heights[y, x] * toCells;
            }

            var next = new float[count];
            var flows = new float[count * 8];
            for (var pass = 0; pass < iterations; pass++)
            {
                // First every cell decides how much it sends to each lower neighbour, then every cell adds what it gets.
                // Nothing is written while it is read, so the order of the cells doesn't matter.
                for (var y = 0; y < resolution; y++)
                for (var x = 0; x < resolution; x++)
                    Flow(map, flows, resolution, x, y, talus);

                for (var y = 0; y < resolution; y++)
                for (var x = 0; x < resolution; x++)
                    next[y * resolution + x] = map[y * resolution + x] + Delta(flows, resolution, x, y);

                var swap = map;
                map = next;
                next = swap;
            }

            var strength = Strength;
            for (var y = 0; y < resolution; y++)
            for (var x = 0; x < resolution; x++)
            {
                var settled = Mathf.Clamp01(map[y * resolution + x] / toCells);
                heights[y, x] = Mathf.Lerp(original[y * resolution + x], settled, strength);
            }
        }

        // How much the cell at (x, y) sends to each neighbour: only down slopes steeper than the talus, split in
        // proportion to how far past it each one is, and never more than half of the biggest excess in total.
        private static void Flow(float[] map, float[] flows, int resolution, int x, int y, float talus)
        {
            var cell = y * resolution + x;
            var height = map[cell];
            float maxExcess = 0f, sumExcess = 0f;
            for (var d = 0; d < 8; d++)
            {
                Direction(d, out var dx, out var dy, out var distance);
                var nx = x + dx;
                var ny = y + dy;
                float excess = 0f;
                if (nx >= 0 && nx < resolution && ny >= 0 && ny < resolution)
                {
                    excess = height - map[ny * resolution + nx] - talus * distance;
                    if (excess < 0f)
                        excess = 0f;
                }

                flows[cell * 8 + d] = excess;
                sumExcess += excess;
                if (excess > maxExcess)
                    maxExcess = excess;
            }

            for (var d = 0; d < 8; d++)
                flows[cell * 8 + d] = sumExcess > 0f ? 0.5f * maxExcess * flows[cell * 8 + d] / sumExcess : 0f;
        }

        // What the cell at (x, y) gains from its neighbours minus what it sends away.
        private static float Delta(float[] flows, int resolution, int x, int y)
        {
            var cell = y * resolution + x;
            var delta = 0f;
            for (var d = 0; d < 8; d++)
            {
                delta -= flows[cell * 8 + d];
                Direction(d, out var dx, out var dy, out _);
                var nx = x + dx;
                var ny = y + dy;
                if (nx >= 0 && nx < resolution && ny >= 0 && ny < resolution)
                    delta += flows[(ny * resolution + nx) * 8 + (7 - d)];
            }

            return delta;
        }

        internal override bool TryApplyBurst(NativeArray<float> heights, HeightContext context, SeededRandom random)
        {
            if (Strength <= 0f)
                return true;

            var resolution = context.Resolution;
            var cellSize = context.Size.x / (resolution - 1f);
            var toCells = context.Size.y / cellSize;
            var talus = Mathf.Tan(talusAngle * Mathf.Deg2Rad);

            var map = new NativeArray<float>(heights.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var next = new NativeArray<float>(heights.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var flows = new NativeArray<float>(heights.Length * 8, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            try
            {
                new ThermalScaleJob { Heights = heights, Map = map, Resolution = resolution, ToCells = toCells }
                    .Schedule(resolution, 4).Complete();

                for (var pass = 0; pass < iterations; pass++)
                {
                    var flowJob = new ThermalFlowJob { Map = map, Flows = flows, Resolution = resolution, Talus = talus }.Schedule(resolution, 4);
                    new ThermalApplyJob { Map = map, Flows = flows, Next = next, Resolution = resolution }.Schedule(resolution, 4, flowJob).Complete();

                    var swap = map;
                    map = next;
                    next = swap;
                }

                new ThermalFinishJob { Heights = heights, Map = map, Resolution = resolution, ToCells = toCells, Strength = Strength }
                    .Schedule(resolution, 4).Complete();
            }
            finally
            {
                map.Dispose();
                next.Dispose();
                flows.Dispose();
            }

            return true;
        }
    }
}
