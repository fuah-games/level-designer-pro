// The droplet simulation is adapted from Hydraulic-Erosion, Copyright (c) 2019 Sebastian Lague, MIT License.
// See "Third Party Notices.md".
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace FuahGames.LevelDesignerPro.Terrains.Jobs
{
    /// <summary>
    /// Burst version of <see cref="HydraulicErosionLayer"/>'s droplets. Droplets change the ground the next ones roll
    /// over, so they run one after another on a single thread, in the same order as the managed code, with strict float
    /// math. A droplet usually gives the managed result to
    /// within a float step, but erosion is chaotic (a droplet's path depends on every earlier droplet, and one rounding
    /// difference can flip a branch), so a full run doesn't match the managed code cell by cell: it matches statistically
    /// (same mean height and roughness), and the Burst path always gives the same result for the same seed.
    /// </summary>
    [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
    internal struct HydraulicErosionJob : IJob
    {
        public NativeArray<float> Heights; // normalized, flat; the result is written back here
        public NativeArray<float> Work; // the same map in cell units
        [ReadOnly] public NativeArray<float2> Starts;
        [ReadOnly] public NativeArray<int2> BrushOffsets;
        [ReadOnly] public NativeArray<float> BrushWeights;
        public int Resolution;
        public float ToCells, Strength;
        public int Lifetime;
        public float Inertia, CapacityFactor, MinSlope, Gravity, Erosion, Deposition, Evaporation;

        public void Execute()
        {
            for (var i = 0; i < Heights.Length; i++)
                Work[i] = Heights[i] * ToCells;

            for (var droplet = 0; droplet < Starts.Length; droplet++)
                Run(Starts[droplet].x, Starts[droplet].y);

            for (var i = 0; i < Heights.Length; i++)
            {
                var eroded = math.saturate(Work[i] / ToCells);
                Heights[i] = BurstMath.Lerp(Heights[i], eroded, Strength);
            }
        }

        private void Run(float posX, float posY)
        {
            float dirX = 0f, dirY = 0f, speed = 1f, water = 1f, sediment = 0f;

            for (var step = 0; step < Lifetime; step++)
            {
                var nodeX = (int)posX;
                var nodeY = (int)posY;
                var u = posX - nodeX;
                var v = posY - nodeY;
                var index = nodeY * Resolution + nodeX;

                var h00 = Work[index];
                var h10 = Work[index + 1];
                var h01 = Work[index + Resolution];
                var h11 = Work[index + Resolution + 1];
                var gradX = (h10 - h00) * (1f - v) + (h11 - h01) * v;
                var gradY = (h01 - h00) * (1f - u) + (h11 - h10) * u;
                var height = h00 * (1f - u) * (1f - v) + h10 * u * (1f - v) + h01 * (1f - u) * v + h11 * u * v;

                dirX = dirX * Inertia - gradX * (1f - Inertia);
                dirY = dirY * Inertia - gradY * (1f - Inertia);
                var length = math.sqrt(dirX * dirX + dirY * dirY);
                if (length != 0f)
                {
                    dirX /= length;
                    dirY /= length;
                }

                posX += dirX;
                posY += dirY;
                if ((dirX == 0f && dirY == 0f) || posX < 0f || posX >= Resolution - 1 || posY < 0f || posY >= Resolution - 1)
                    break;

                var newNodeX = (int)posX;
                var newNodeY = (int)posY;
                var nu = posX - newNodeX;
                var nv = posY - newNodeY;
                var newIndex = newNodeY * Resolution + newNodeX;
                var newHeight = Work[newIndex] * (1f - nu) * (1f - nv) + Work[newIndex + 1] * nu * (1f - nv)
                                + Work[newIndex + Resolution] * (1f - nu) * nv + Work[newIndex + Resolution + 1] * nu * nv;
                var deltaHeight = newHeight - height;

                var capacity = math.max(-deltaHeight, MinSlope) * speed * water * CapacityFactor;
                if (sediment > capacity || deltaHeight > 0f)
                {
                    var amount = deltaHeight > 0f ? math.min(deltaHeight, sediment) : (sediment - capacity) * Deposition;
                    sediment -= amount;
                    Work[index] += amount * (1f - u) * (1f - v);
                    Work[index + 1] += amount * u * (1f - v);
                    Work[index + Resolution] += amount * (1f - u) * v;
                    Work[index + Resolution + 1] += amount * u * v;
                }
                else
                {
                    var amount = math.min((capacity - sediment) * Erosion, -deltaHeight);
                    for (var i = 0; i < BrushWeights.Length; i++)
                    {
                        var x = nodeX + BrushOffsets[i].x;
                        var y = nodeY + BrushOffsets[i].y;
                        if (x < 0 || x >= Resolution || y < 0 || y >= Resolution)
                            continue;

                        var cell = y * Resolution + x;
                        var wanted = amount * BrushWeights[i];
                        var taken = Work[cell] < wanted ? Work[cell] : wanted;
                        Work[cell] -= taken;
                        sediment += taken;
                    }
                }

                speed = math.sqrt(math.max(0f, speed * speed - deltaHeight * Gravity));
                water *= 1f - Evaporation;
            }
        }
    }

    /// <summary>
    /// Burst version of <see cref="Areas.AreaOfEffect"/>'s weight map: the weight of every heightmap sample, a row per Execute
    /// call. It mirrors <c>Area.SignedDistance</c> and <c>Area.Influence</c>.
    /// </summary>
    [BurstCompile]
    internal struct AreaWeightJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<float> Weights;
        public int Resolution;
        public float2 TerrainSize; // X and Z, in meters
        public bool Circle;
        public float2 Center, RectangleSize;
        public float Radius, Feather;
        public bool Invert;

        public void Execute(int y)
        {
            var last = Resolution - 1f;
            for (var x = 0; x < Resolution; x++)
            {
                var offset = new float2(x / last * TerrainSize.x - TerrainSize.x * 0.5f, y / last * TerrainSize.y - TerrainSize.y * 0.5f);
                var p = offset - Center;
                float distance;
                if (Circle)
                {
                    distance = math.length(p) - Radius;
                }
                else
                {
                    var q = new float2(math.abs(p.x) - RectangleSize.x * 0.5f, math.abs(p.y) - RectangleSize.y * 0.5f);
                    distance = math.length(math.max(q, 0f)) + math.min(math.max(q.x, q.y), 0f);
                }

                var influence = distance <= 0f ? 1f : Feather <= 0f ? 0f : 1f - BurstMath.Smooth(distance / Feather);
                Weights[y * Resolution + x] = Invert ? 1f - influence : influence;
            }
        }
    }

    /// <summary>Blends a layer's result back by its area of effect: <c>lerp(before, after, weight)</c> per cell, a row per Execute call.</summary>
    [BurstCompile]
    internal struct AreaBlendJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<float> Heights; // after the layer; the blend is written back here
        [ReadOnly] public NativeArray<float> Before;
        [ReadOnly] public NativeArray<float> Weights;
        public int Resolution;

        public void Execute(int y)
        {
            for (var x = 0; x < Resolution; x++)
            {
                var cell = y * Resolution + x;
                Heights[cell] = BurstMath.Lerp(Before[cell], Heights[cell], Weights[cell]);
            }
        }
    }

    // Burst versions of ThermalErosionLayer's passes. Every cell reads the map and writes only itself, so rows run in parallel.

    [BurstCompile]
    internal struct ThermalScaleJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Heights;
        [NativeDisableParallelForRestriction] public NativeArray<float> Map;
        public int Resolution;
        public float ToCells;

        public void Execute(int y)
        {
            for (var x = 0; x < Resolution; x++)
                Map[y * Resolution + x] = Heights[y * Resolution + x] * ToCells;
        }
    }

    /// <summary>First half of a pass: how much each cell sends to each lower neighbour.</summary>
    [BurstCompile]
    internal struct ThermalFlowJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Map;
        [NativeDisableParallelForRestriction] public NativeArray<float> Flows;
        public int Resolution;
        public float Talus;

        public void Execute(int y)
        {
            for (var x = 0; x < Resolution; x++)
            {
                var cell = y * Resolution + x;
                var height = Map[cell];
                float maxExcess = 0f, sumExcess = 0f;
                for (var d = 0; d < 8; d++)
                {
                    ThermalErosionLayer.Direction(d, out var dx, out var dy, out var distance);
                    var nx = x + dx;
                    var ny = y + dy;
                    float excess = 0f;
                    if (nx >= 0 && nx < Resolution && ny >= 0 && ny < Resolution)
                    {
                        excess = height - Map[ny * Resolution + nx] - Talus * distance;
                        if (excess < 0f)
                            excess = 0f;
                    }

                    Flows[cell * 8 + d] = excess;
                    sumExcess += excess;
                    if (excess > maxExcess)
                        maxExcess = excess;
                }

                for (var d = 0; d < 8; d++)
                    Flows[cell * 8 + d] = sumExcess > 0f ? 0.5f * maxExcess * Flows[cell * 8 + d] / sumExcess : 0f;
            }
        }
    }

    /// <summary>Second half of a pass: every cell adds what its neighbours send it and subtracts what it sends.</summary>
    [BurstCompile]
    internal struct ThermalApplyJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Map;
        [ReadOnly] public NativeArray<float> Flows;
        [NativeDisableParallelForRestriction] public NativeArray<float> Next;
        public int Resolution;

        public void Execute(int y)
        {
            for (var x = 0; x < Resolution; x++)
            {
                var cell = y * Resolution + x;
                var delta = 0f;
                for (var d = 0; d < 8; d++)
                {
                    delta -= Flows[cell * 8 + d];
                    ThermalErosionLayer.Direction(d, out var dx, out var dy, out _);
                    var nx = x + dx;
                    var ny = y + dy;
                    if (nx >= 0 && nx < Resolution && ny >= 0 && ny < Resolution)
                        delta += Flows[(ny * Resolution + nx) * 8 + (7 - d)];
                }

                Next[cell] = Map[cell] + delta;
            }
        }
    }

    [BurstCompile]
    internal struct ThermalFinishJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<float> Heights;
        [ReadOnly] public NativeArray<float> Map;
        public int Resolution;
        public float ToCells, Strength;

        public void Execute(int y)
        {
            for (var x = 0; x < Resolution; x++)
            {
                var cell = y * Resolution + x;
                Heights[cell] = BurstMath.Lerp(Heights[cell], math.saturate(Map[cell] / ToCells), Strength);
            }
        }
    }

    /// <summary>
    /// Burst version of <see cref="RiverLayer"/>'s carving: every channel segment only ever lowers a cell, so the
    /// result doesn't depend on the order. Tracing the rivers is shared with the managed path (it is cheap and sequential).
    /// </summary>
    [BurstCompile]
    internal struct RiverCarveJob : IJob
    {
        public NativeArray<float> Heights; // normalized, flat; the result is written back here
        public NativeArray<float> Carved;
        [ReadOnly] public NativeArray<float4> SegmentsA; // start x, start z, end x, end z
        [ReadOnly] public NativeArray<float4> SegmentsB; // bed at start, bed at end, half width at start, half width at end
        public int Resolution;
        public float Cell, SizeY, Strength;

        public void Execute()
        {
            for (var segment = 0; segment < SegmentsA.Length; segment++)
            {
                var a = SegmentsA[segment];
                var b = SegmentsB[segment];
                var p = new float2(a.x, a.y);
                var q = new float2(a.z, a.w);
                var reach = math.max(b.z, b.w);
                var minX = math.max(0, (int)math.floor((math.min(p.x, q.x) - reach) / Cell));
                var maxX = math.min(Resolution - 1, (int)math.ceil((math.max(p.x, q.x) + reach) / Cell));
                var minY = math.max(0, (int)math.floor((math.min(p.y, q.y) - reach) / Cell));
                var maxY = math.min(Resolution - 1, (int)math.ceil((math.max(p.y, q.y) + reach) / Cell));
                var along = q - p;
                var lengthSquared = along.x * along.x + along.y * along.y;

                for (var y = minY; y <= maxY; y++)
                for (var x = minX; x <= maxX; x++)
                {
                    var cx = x * Cell;
                    var cy = y * Cell;
                    var s = lengthSquared > 0f ? math.saturate(((cx - p.x) * along.x + (cy - p.y) * along.y) / lengthSquared) : 0f;
                    var dx = cx - (p.x + along.x * s);
                    var dy = cy - (p.y + along.y * s);
                    var distance = math.sqrt(dx * dx + dy * dy);
                    var half = BurstMath.Lerp(b.z, b.w, s);
                    if (distance >= half)
                        continue;

                    var weight = 1f - BurstMath.Smooth(distance / half);
                    var bed = BurstMath.Lerp(b.x, b.y, s);
                    var index = y * Resolution + x;
                    var meters = Carved[index] * SizeY;
                    if (meters <= bed)
                        continue;

                    var lowered = (meters + (bed - meters) * weight) / SizeY;
                    if (lowered < Carved[index])
                        Carved[index] = lowered;
                }
            }

            for (var i = 0; i < Heights.Length; i++)
                Heights[i] = BurstMath.Lerp(Heights[i], math.saturate(Carved[i]), Strength);
        }
    }
}

