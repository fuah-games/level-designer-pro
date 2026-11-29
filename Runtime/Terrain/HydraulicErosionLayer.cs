// The droplet simulation is adapted from Hydraulic-Erosion, Copyright (c) 2019 Sebastian Lague, MIT License.
// See "Third Party Notices.md".
using System;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Terrains.Jobs;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// The less common settings of <see cref="HydraulicErosionLayer"/>, which have good defaults. The Inspector shows them
    /// in an "Advanced" foldout.
    /// </summary>
    [Serializable]
    public sealed class HydraulicErosionAdvanced
    {
        [SerializeField]
        [Range(0f, 0.95f)]
        [Tooltip("How much a droplet keeps going the way it was heading instead of turning downhill. 0 follows the slope exactly; higher values make straighter, wider channels.")]
        private float inertia = 0.05f;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("How much sediment a droplet can carry, relative to its speed, water and the slope. Higher values carve deeper channels before depositing.")]
        private float capacity = 4f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("The least slope that still counts when working out how much a droplet can carry, so droplets on flat ground still pick up a little.")]
        private float minSlope = 0.01f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("How fast droplets speed up going downhill and slow down going uphill.")]
        private float gravity = 4f;

        [SerializeField]
        [Range(1, 8)]
        [Tooltip("Radius of the area a droplet erodes around itself, in heightmap cells. Larger values give smoother, wider valleys.")]
        private int brushRadius = 3;

        /// <summary>How much a droplet keeps its heading instead of turning downhill (0-0.95).</summary>
        public float Inertia
        {
            get => inertia;
            set => inertia = Mathf.Clamp(value, 0f, 0.95f);
        }

        /// <summary>How much sediment a droplet can carry relative to its speed, water and the slope (at least
        /// 0.1).</summary>
        public float Capacity
        {
            get => capacity;
            set => capacity = Mathf.Max(0.1f, value);
        }

        /// <summary>The least slope that counts when working out the capacity (0 or more).</summary>
        public float MinSlope
        {
            get => minSlope;
            set => minSlope = Mathf.Max(0f, value);
        }

        /// <summary>How fast droplets speed up downhill and slow down uphill (0 or more).</summary>
        public float Gravity
        {
            get => gravity;
            set => gravity = Mathf.Max(0f, value);
        }

        /// <summary>Radius a droplet erodes around itself, in heightmap cells (1-8).</summary>
        public int BrushRadius
        {
            get => brushRadius;
            set => brushRadius = Mathf.Clamp(value, 1, 8);
        }
    }

    /// <summary>
    /// Droplet-based hydraulic erosion (after Beyer and Lague): a droplet is dropped at a random point, rolls downhill,
    /// picks up sediment where it runs fast down steep ground, and deposits it where it slows down. Thousands of droplets
    /// carve gullies and valleys into the terrain and fill the hollows below them.
    /// </summary>
    [Serializable]
    public sealed class HydraulicErosionLayer : HeightLayer
    {
        [SerializeField]
        [Min(0f)]
        [Tooltip("How many droplets are dropped, per 1000 heightmap cells, so a bigger heightmap gets proportionally more. More droplets erode more and take longer.")]
        private float dropletsPer1000Cells = 200f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How quickly droplets pick up sediment from the ground.")]
        private float erosion = 0.3f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How quickly droplets drop the sediment they carry above their capacity.")]
        private float deposition = 0.3f;

        [SerializeField]
        [Range(0f, 0.5f)]
        [Tooltip("How much of a droplet's water evaporates each step. Higher values make shorter, weaker streams.")]
        private float evaporation = 0.01f;

        [SerializeField]
        [Min(1)]
        [Tooltip("How many steps a droplet rolls before it disappears.")]
        private int lifetime = 30;

        [SerializeField]
        private HydraulicErosionAdvanced advanced = new HydraulicErosionAdvanced();

        /// <summary>Droplets per 1000 heightmap cells (0 or more).</summary>
        public float DropletsPer1000Cells
        {
            get => dropletsPer1000Cells;
            set => dropletsPer1000Cells = Mathf.Max(0f, value);
        }

        /// <summary>How quickly droplets pick up sediment (0-1).</summary>
        public float Erosion
        {
            get => erosion;
            set => erosion = Mathf.Clamp01(value);
        }

        /// <summary>How quickly droplets drop surplus sediment (0-1).</summary>
        public float Deposition
        {
            get => deposition;
            set => deposition = Mathf.Clamp01(value);
        }

        /// <summary>Water a droplet loses at each step (0-0.5).</summary>
        public float Evaporation
        {
            get => evaporation;
            set => evaporation = Mathf.Clamp(value, 0f, 0.5f);
        }

        /// <summary>Steps a droplet rolls before it disappears (at least 1).</summary>
        public int Lifetime
        {
            get => lifetime;
            set => lifetime = Mathf.Max(1, value);
        }

        /// <summary>The less common settings (inertia, capacity, gravity, brush radius).</summary>
        public HydraulicErosionAdvanced Advanced => advanced;

        /// <summary>How many droplets this layer drops on a heightmap of <paramref name="resolution"/> samples per side.</summary>
        /// <param name="resolution">Heightmap samples per side.</param>
        /// <returns>The number of droplets on the whole terrain.</returns>
        public int DropletCount(int resolution)
        {
            return Mathf.RoundToInt(dropletsPer1000Cells * resolution * (long)resolution / 1000f);
        }

        /// <inheritdoc/>
        public override string DisplayName => "Hydraulic Erosion";

        /// <inheritdoc/>
        public override string SettingsSummary => $"{Short(dropletsPer1000Cells)} droplets/1k";

        /// <inheritdoc/>
        public override string Summary => "water-carved valleys";

        /// <inheritdoc/>
        public override string Description =>
            "Simulates rain running over the ground: thousands of droplets roll downhill, carve sediment out of steep ground and deposit it lower down, " +
            "so noise hills become valleys, gullies and ridges that look weathered. Put it after the layers that make the ground and before the island masks. " +
            "Droplets sets how much erosion there is (it scales with the heightmap, so it looks alike at any resolution), Erosion and Deposition how greedily droplets take and drop sediment, " +
            "and Lifetime how far a droplet travels. More droplets take longer; the Burst Execution mode makes it cheap. " +
            "Limited to an area (Area of Effect), the droplets fall inside it, at the same density.";

        /// <inheritdoc/>
        public override string GetInfo(int resolution)
        {
            if (resolution <= 1)
                return null;

            // Limited to an area, the droplets fall inside it at the same density, so the total depends on its size.
            return AreaOfEffect.LimitsToInside
                ? $"Droplets fall inside this layer's area only ({dropletsPer1000Cells:0.#} per 1000 cells of it)"
                : $"= {DropletCount(resolution):N0} droplets on this terrain ({resolution} x {resolution})";
        }

        /// <summary>
        /// How many droplets this layer drops on the terrain of <paramref name="context"/>. Like <see cref="DropletCount(int)"/>, but
        /// when the layer is limited to an area the droplets only fall in and around it (at the same density per cell), so it is smaller.
        /// </summary>
        /// <param name="context">The terrain being shaped.</param>
        /// <returns>The number of droplets, taking the area of effect into account.</returns>
        public int DropletCount(HeightContext context)
        {
            DropletPlan(context, out var count, out _, out _, out _, out _);
            return count;
        }

        // How many droplets there are and where they can start, in heightmap cells: the whole map, or, when the layer is limited
        // to the inside of an area, the cells around the area at the same density per cell. A droplet travels at most Lifetime
        // cells (and erodes a brush radius around itself), so the start region reaches that far beyond the area's feather: droplets
        // that start just outside still flow into it, and the erosion near the border is as it would be on the whole terrain.
        // Without a limit the start range is the original one, so seeds give the same erosion as before.
        private void DropletPlan(HeightContext context, out int count, out float minX, out float rangeX, out float minY, out float rangeY)
        {
            var resolution = context.Resolution;
            var limit = resolution - 1.01f;
            minX = 0f;
            minY = 0f;
            rangeX = limit;
            rangeY = limit;
            var cells = resolution * (long)resolution;

            if (AreaOfEffect.LimitsToInside)
            {
                var reach = AreaOfEffect.Area.Feather + (lifetime + advanced.BrushRadius) * (context.Size.x / (resolution - 1f));
                context.CellBounds(AreaOfEffect.Area, reach, out var x0, out var x1, out var y0, out var y1);
                minX = x0;
                minY = y0;
                rangeX = Mathf.Max(0f, Mathf.Min(x1, limit) - x0);
                rangeY = Mathf.Max(0f, Mathf.Min(y1, limit) - y0);
                cells = (x1 - x0 + 1L) * (y1 - y0 + 1L);
            }

            // The unlimited count is computed exactly as before, so existing seeds give the same erosion.
            count = AreaOfEffect.LimitsToInside ? Mathf.RoundToInt(dropletsPer1000Cells * cells / 1000f) : DropletCount(resolution);
        }

        /// <inheritdoc/>
        public override string GetWarning(IReadOnlyList<HeightLayer> stack, int index)
        {
            var warning = base.GetWarning(stack, index);
            if (warning != null || !Enabled)
                return warning;

            if (dropletsPer1000Cells <= 0f)
                return "Droplets is 0, so this layer does nothing.";

            if (HasGroundAbove(stack, index))
                return null;

            return AreaOfEffect.Limit
                ? "There is nothing to erode inside this layer's area: no enabled layer above adds height there, and the terrain starts flat at 0."
                : "There is nothing to erode: no enabled layer above this one adds height, and the terrain starts flat at 0.";
        }

        // The flat heightmap's cells and the shape of the droplets' brush, shared by both paths so they agree.
        internal void Brush(out int[] offsetX, out int[] offsetY, out float[] weights)
        {
            var radius = advanced.BrushRadius;
            var xs = new List<int>();
            var ys = new List<int>();
            var ws = new List<float>();
            var sum = 0f;
            for (var y = -radius; y <= radius; y++)
            for (var x = -radius; x <= radius; x++)
            {
                var distance = Mathf.Sqrt(x * x + y * y);
                if (distance >= radius)
                    continue;
                xs.Add(x);
                ys.Add(y);
                var weight = 1f - distance / radius;
                ws.Add(weight);
                sum += weight;
            }

            for (var i = 0; i < ws.Count; i++)
                ws[i] /= sum;
            offsetX = xs.ToArray();
            offsetY = ys.ToArray();
            weights = ws.ToArray();
        }

        /// <inheritdoc/>
        public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
        {
            var resolution = context.Resolution;
            DropletPlan(context, out var droplets, out var startMinX, out var startRangeX, out var startMinY, out var startRangeY);
            if (droplets <= 0 || Strength <= 0f)
                return;

            // Heights in "cells": the work happens in units of one heightmap cell, so slopes are real slopes.
            var cellSize = context.Size.x / (resolution - 1f);
            var toCells = context.Size.y / cellSize;
            var original = new float[resolution * resolution];
            var map = new float[resolution * resolution];
            for (var y = 0; y < resolution; y++)
            for (var x = 0; x < resolution; x++)
            {
                original[y * resolution + x] = heights[y, x];
                map[y * resolution + x] = heights[y, x] * toCells;
            }

            Brush(out var brushX, out var brushY, out var brushWeights);
            for (var droplet = 0; droplet < droplets; droplet++)
            {
                // Start points are drawn here, in order, so the Burst path (which draws them up front) matches.
                var startX = startMinX + random.NextFloat() * startRangeX;
                var startY = startMinY + random.NextFloat() * startRangeY;
                Run(map, resolution, startX, startY, brushX, brushY, brushWeights);
            }

            var strength = Strength;
            for (var y = 0; y < resolution; y++)
            for (var x = 0; x < resolution; x++)
            {
                var eroded = Mathf.Clamp01(map[y * resolution + x] / toCells);
                heights[y, x] = Mathf.Lerp(original[y * resolution + x], eroded, strength);
            }
        }

        // One droplet, on a heightmap in cell units.
        private void Run(float[] map, int resolution, float posX, float posY, int[] brushX, int[] brushY, float[] brushWeights)
        {
            var inertia = advanced.Inertia;
            var capacityFactor = advanced.Capacity;
            var minSlope = advanced.MinSlope;
            var gravity = advanced.Gravity;
            float dirX = 0f, dirY = 0f, speed = 1f, water = 1f, sediment = 0f;

            for (var step = 0; step < lifetime; step++)
            {
                var nodeX = (int)posX;
                var nodeY = (int)posY;
                var u = posX - nodeX;
                var v = posY - nodeY;
                var index = nodeY * resolution + nodeX;

                // Height and gradient at the droplet, by bilinear interpolation of its cell.
                var h00 = map[index];
                var h10 = map[index + 1];
                var h01 = map[index + resolution];
                var h11 = map[index + resolution + 1];
                var gradX = (h10 - h00) * (1f - v) + (h11 - h01) * v;
                var gradY = (h01 - h00) * (1f - u) + (h11 - h10) * u;
                var height = h00 * (1f - u) * (1f - v) + h10 * u * (1f - v) + h01 * (1f - u) * v + h11 * u * v;

                dirX = dirX * inertia - gradX * (1f - inertia);
                dirY = dirY * inertia - gradY * (1f - inertia);
                var length = Mathf.Sqrt(dirX * dirX + dirY * dirY);
                if (length != 0f)
                {
                    dirX /= length;
                    dirY /= length;
                }

                posX += dirX;
                posY += dirY;
                if ((dirX == 0f && dirY == 0f) || posX < 0f || posX >= resolution - 1 || posY < 0f || posY >= resolution - 1)
                    break;

                // Height at the new position.
                var newNodeX = (int)posX;
                var newNodeY = (int)posY;
                var nu = posX - newNodeX;
                var nv = posY - newNodeY;
                var newIndex = newNodeY * resolution + newNodeX;
                var newHeight = map[newIndex] * (1f - nu) * (1f - nv) + map[newIndex + 1] * nu * (1f - nv)
                                + map[newIndex + resolution] * (1f - nu) * nv + map[newIndex + resolution + 1] * nu * nv;
                var deltaHeight = newHeight - height;

                var capacity = Mathf.Max(-deltaHeight, minSlope) * speed * water * capacityFactor;
                if (sediment > capacity || deltaHeight > 0f)
                {
                    // Uphill, fill the hollow up to the new height; otherwise drop the surplus.
                    var amount = deltaHeight > 0f ? Mathf.Min(deltaHeight, sediment) : (sediment - capacity) * deposition;
                    sediment -= amount;
                    map[index] += amount * (1f - u) * (1f - v);
                    map[index + 1] += amount * u * (1f - v);
                    map[index + resolution] += amount * (1f - u) * v;
                    map[index + resolution + 1] += amount * u * v;
                }
                else
                {
                    // Pick up sediment, never digging below the new height, spread over the brush.
                    var amount = Mathf.Min((capacity - sediment) * erosion, -deltaHeight);
                    for (var i = 0; i < brushWeights.Length; i++)
                    {
                        var x = nodeX + brushX[i];
                        var y = nodeY + brushY[i];
                        if (x < 0 || x >= resolution || y < 0 || y >= resolution)
                            continue;

                        var cell = y * resolution + x;
                        var wanted = amount * brushWeights[i];
                        var taken = map[cell] < wanted ? map[cell] : wanted;
                        map[cell] -= taken;
                        sediment += taken;
                    }
                }

                // Downhill speeds the droplet up, uphill slows it down.
                speed = Mathf.Sqrt(Mathf.Max(0f, speed * speed - deltaHeight * gravity));
                water *= 1f - evaporation;
            }
        }

        internal override bool TryApplyBurst(NativeArray<float> heights, HeightContext context, SeededRandom random)
        {
            var resolution = context.Resolution;
            DropletPlan(context, out var droplets, out var startMinX, out var startRangeX, out var startMinY, out var startRangeY);
            if (droplets <= 0 || Strength <= 0f)
                return true;

            var cellSize = context.Size.x / (resolution - 1f);
            var toCells = context.Size.y / cellSize;

            // Start points are drawn in the same order as Apply draws them.
            var starts = new NativeArray<float2>(droplets, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            for (var droplet = 0; droplet < droplets; droplet++)
            {
                var startX = startMinX + random.NextFloat() * startRangeX;
                var startY = startMinY + random.NextFloat() * startRangeY;
                starts[droplet] = new float2(startX, startY);
            }

            Brush(out var brushX, out var brushY, out var brushWeights);
            var offsets = new NativeArray<int2>(brushWeights.Length, Allocator.TempJob);
            var weights = new NativeArray<float>(brushWeights, Allocator.TempJob);
            for (var i = 0; i < offsets.Length; i++)
                offsets[i] = new int2(brushX[i], brushY[i]);
            var work = new NativeArray<float>(heights.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            try
            {
                new HydraulicErosionJob
                {
                    Heights = heights,
                    Work = work,
                    Starts = starts,
                    BrushOffsets = offsets,
                    BrushWeights = weights,
                    Resolution = resolution,
                    ToCells = toCells,
                    Strength = Strength,
                    Lifetime = lifetime,
                    Inertia = advanced.Inertia,
                    CapacityFactor = advanced.Capacity,
                    MinSlope = advanced.MinSlope,
                    Gravity = advanced.Gravity,
                    Erosion = erosion,
                    Deposition = deposition,
                    Evaporation = evaporation,
                }.Schedule().Complete();
            }
            finally
            {
                starts.Dispose();
                offsets.Dispose();
                weights.Dispose();
                work.Dispose();
            }

            return true;
        }
    }
}
