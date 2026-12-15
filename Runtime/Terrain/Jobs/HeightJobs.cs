using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace FuahGames.LevelDesignerPro.Terrains.Jobs
{
    // Burst versions of the layers' Apply loops. Each job handles one row of the heightmap per Execute call (heights are
    // flat, row by row), and mirrors the managed loop line by line: the managed layers are the reference.

    [BurstCompile]
    internal struct NoiseLayerJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<float> Heights;
        public NoiseTable Noise;
        public int Resolution;
        public float SizeX, SizeZ;
        public float OffsetX, OffsetY;
        public float InverseScale, Height, Strength;
        public int Octaves;
        public float Persistence, Lacunarity, Sharpness;
        public bool Ridged;
        public int Combine; // NoiseCombine

        public void Execute(int y)
        {
            var last = Resolution - 1f;
            var worldZ = y / last * SizeZ + OffsetY;
            for (var x = 0; x < Resolution; x++)
            {
                var worldX = x / last * SizeX + OffsetX;
                var px = worldX * InverseScale;
                var pz = worldZ * InverseScale;
                var n = (Ridged ? Noise.Ridged(px, pz, Octaves, Persistence, Lacunarity, Sharpness) : Noise.Fbm(px, pz, Octaves, Persistence, Lacunarity)) * Height;

                var index = y * Resolution + x;
                var h = Heights[index];
                switch (Combine)
                {
                    case (int)NoiseCombine.Max:
                        h = BurstMath.Lerp(h, math.max(h, n), Strength);
                        break;
                    case (int)NoiseCombine.Subtract:
                        h -= Strength * n;
                        break;
                    default:
                        h += Strength * n;
                        break;
                }

                Heights[index] = math.saturate(h);
            }
        }
    }

    [BurstCompile]
    internal struct TerraceLayerJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<float> Heights;
        public int Resolution;
        public float StepHeight, BaseHeight, Wall, Strength;

        public void Execute(int y)
        {
            for (var x = 0; x < Resolution; x++)
            {
                var index = y * Resolution + x;
                var h = Heights[index];
                if (h <= BaseHeight)
                    continue;

                var steps = (h - BaseHeight) / StepHeight;
                var level = math.floor(steps);
                var rise = math.saturate((steps - level - 0.5f) / Wall + 0.5f);
                var terraced = BaseHeight + (level + rise) * StepHeight;
                Heights[index] = math.saturate(BurstMath.Lerp(h, terraced, Strength));
            }
        }
    }

    [BurstCompile]
    internal struct IslandMaskJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<float> Heights;
        public NoiseTable Noise;
        public int Resolution;
        public float SizeX, SizeZ;
        public bool Square;
        public float Radius, Falloff, BaseHeight, CoastNoise, InverseScale, Strength;
        public bool Cone;
        public float ConeCurve;
        // Limited to an area, the island is centered on it and its extent replaces the half size of the terrain.
        public bool FitToArea;
        public float2 AreaCenter, AreaExtent;

        public void Execute(int y)
        {
            var last = Resolution - 1f;
            var ny = FitToArea ? (y / last * SizeZ - SizeZ * 0.5f - AreaCenter.y) / AreaExtent.y : y / last * 2f - 1f;
            for (var x = 0; x < Resolution; x++)
            {
                var nx = FitToArea ? (x / last * SizeX - SizeX * 0.5f - AreaCenter.x) / AreaExtent.x : x / last * 2f - 1f;
                var distance = Square ? math.max(math.abs(nx), math.abs(ny)) : math.sqrt(nx * nx + ny * ny);

                if (CoastNoise > 0f)
                    distance += (Noise.Sample(x / last * SizeX * InverseScale, y / last * SizeZ * InverseScale) - 0.5f) * CoastNoise;

                var land = Cone
                    ? math.pow(math.saturate(1f - distance / Radius), ConeCurve)
                    : 1f - BurstMath.Smooth(BurstMath.InverseLerp(Radius - Falloff, Radius, distance));
                land = BurstMath.Lerp(1f, land, Strength);

                var index = y * Resolution + x;
                var h = Heights[index];
                Heights[index] = BurstMath.Lerp(math.min(BaseHeight, h), h, land);
            }
        }
    }

    /// <summary>First archipelago pass: how much land each point is and which island owns it.</summary>
    [BurstCompile]
    internal struct ArchipelagoLandJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<float> Land;
        [NativeDisableParallelForRestriction] public NativeArray<int> Owner;
        [ReadOnly] public NativeArray<float4> Islands; // center x, center y, radius, peak
        public NoiseTable Noise;
        public int Resolution;
        public float SizeX, SizeZ;
        public float CoastNoise, InverseScale, Falloff;
        public bool Cone;
        public float ConeCurve;

        public void Execute(int y)
        {
            var last = Resolution - 1f;
            var ny = y / last * 2f - 1f;
            for (var x = 0; x < Resolution; x++)
            {
                var nx = x / last * 2f - 1f;
                var wobble = CoastNoise > 0f
                    ? (Noise.Sample(x / last * SizeX * InverseScale, y / last * SizeZ * InverseScale) - 0.5f) * CoastNoise
                    : 0f;

                var best = 0f;
                var bestIsland = -1;
                for (var i = 0; i < Islands.Length; i++)
                {
                    var island = Islands[i];
                    var dx = nx - island.x;
                    var dy = ny - island.y;
                    var distance = math.sqrt(dx * dx + dy * dy) + wobble * island.z;
                    var slope = island.z * Falloff;
                    var here = Cone
                        ? math.pow(math.saturate(1f - distance / island.z), ConeCurve)
                        : 1f - BurstMath.Smooth(BurstMath.InverseLerp(island.z - slope, island.z, distance));
                    if (here > best)
                    {
                        best = here;
                        bestIsland = i;
                    }
                }

                Land[y * Resolution + x] = best;
                Owner[y * Resolution + x] = bestIsland;
            }
        }
    }

    /// <summary>
    /// For each island, the largest scale that keeps every one of its points at or below its peak once faded. It is a
    /// minimum over all cells, so it runs on one thread.
    /// </summary>
    [BurstCompile]
    internal struct ArchipelagoLimitJob : IJob
    {
        [ReadOnly] public NativeArray<float> Heights;
        [ReadOnly] public NativeArray<float> Land;
        [ReadOnly] public NativeArray<int> Owner;
        [ReadOnly] public NativeArray<float4> Islands;
        public NativeArray<float> Limit;
        public float BaseHeight;

        public void Execute()
        {
            for (var i = 0; i < Limit.Length; i++)
                Limit[i] = float.PositiveInfinity;

            for (var index = 0; index < Heights.Length; index++)
            {
                var island = Owner[index];
                if (island >= 0 && Heights[index] > 1e-6f)
                {
                    var best = Land[index];
                    var peak = math.max(Islands[island].w, BaseHeight);
                    var fit = (peak - BaseHeight * (1f - best)) / (Heights[index] * best);
                    Limit[island] = math.min(Limit[island], fit);
                }
            }
        }
    }

    /// <summary>Second archipelago pass: scale the islands, then fade everything else down to the base height.</summary>
    [BurstCompile]
    internal struct ArchipelagoApplyJob : IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<float> Heights;
        [ReadOnly] public NativeArray<float> Land;
        [ReadOnly] public NativeArray<int> Owner;
        [ReadOnly] public NativeArray<float> Scale;
        public int Resolution;
        public float BaseHeight, Strength;

        public void Execute(int y)
        {
            for (var x = 0; x < Resolution; x++)
            {
                var index = y * Resolution + x;
                var h = Heights[index];
                if (Owner[index] >= 0)
                    h = math.saturate(h * Scale[Owner[index]]);

                var keep = BurstMath.Lerp(1f, Land[index], Strength);
                Heights[index] = BurstMath.Lerp(math.min(BaseHeight, h), h, keep);
            }
        }
    }
}
