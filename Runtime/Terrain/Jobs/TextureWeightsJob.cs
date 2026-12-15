using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace FuahGames.LevelDesignerPro.Terrains.Jobs
{
    /// <summary>A <see cref="TextureRule"/>'s settings as plain data a job can read.</summary>
    internal struct TextureRuleData
    {
        public float Strength;
        public bool FromSeaLevel;
        public float MinHeight, MaxHeight, HeightBlend;
        public float MinSlope, MaxSlope, SlopeBlend;
        public float NoiseAmount, NoiseScale;
        public int NoiseStart; // where this rule's noise table starts in the shared permutation array
        public float NoiseOffsetX, NoiseOffsetY;
        public bool NearRivers;
        public float RiverDistance, RiverBlend;
        public bool UsesCurvature;
        public float MinCurvature, MaxCurvature, CurvatureRadius, CurvatureBlend;

        public static TextureRuleData From(TextureRule rule, int noiseStart, GradientNoise noise)
        {
            return new TextureRuleData
            {
                Strength = rule.Strength,
                FromSeaLevel = rule.HeightReference == HeightReference.SeaLevel,
                MinHeight = rule.MinHeight,
                MaxHeight = rule.MaxHeight,
                HeightBlend = rule.HeightBlend,
                MinSlope = rule.MinSlope,
                MaxSlope = rule.MaxSlope,
                SlopeBlend = rule.SlopeBlend,
                NoiseAmount = rule.NoiseAmount,
                NoiseScale = rule.NoiseScale,
                NoiseStart = noiseStart,
                NoiseOffsetX = noise.OffsetX,
                NoiseOffsetY = noise.OffsetY,
                NearRivers = rule.NearRivers,
                RiverDistance = rule.RiverDistance,
                RiverBlend = rule.RiverBlend,
                UsesCurvature = rule.UsesCurvature,
                MinCurvature = rule.MinCurvature,
                MaxCurvature = rule.MaxCurvature,
                CurvatureRadius = rule.CurvatureRadius,
                CurvatureBlend = rule.CurvatureBlend,
            };
        }
    }

    /// <summary>Burst version of <see cref="TerrainTexturing"/>'s weights loop, one splatmap row per Execute call.</summary>
    [BurstCompile]
    internal struct TextureWeightsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Heights;
        [ReadOnly] public NativeArray<TextureRuleData> Rules;
        [ReadOnly] public NativeArray<byte> Permutations;
        [ReadOnly] public NativeArray<float> RiverDistances; // [row * Resolution + column], or a single entry when there are no rivers
        public bool HasRivers;
        [NativeDisableParallelForRestriction] public NativeArray<float> Weights; // [(row * Resolution + column) * channels + layer]
        public int HeightResolution;
        public int Resolution;
        public float SizeX, SizeY, SizeZ;
        public float SeaMeters;

        public void Execute(int row)
        {
            var channels = Rules.Length + 1;
            var v = row / (float)(Resolution - 1);
            for (var column = 0; column < Resolution; column++)
            {
                var u = column / (float)(Resolution - 1);
                var meters = SampleHeight(u, v) * SizeY;
                var slope = SlopeDegrees(u, v);
                var cell = (row * Resolution + column) * channels;

                Weights[cell] = 1f;
                for (var i = 0; i < Rules.Length; i++)
                {
                    var rule = Rules[i];
                    var height = rule.FromSeaLevel ? meters - SeaMeters : meters;
                    var coverage = rule.Strength * Band(height, rule.MinHeight, rule.MaxHeight, rule.HeightBlend) * Band(slope, rule.MinSlope, rule.MaxSlope, rule.SlopeBlend);
                    if (rule.UsesCurvature && coverage > 0f)
                        coverage *= Band(Curvature(u, v, rule.CurvatureRadius), rule.MinCurvature, rule.MaxCurvature, rule.CurvatureBlend);
                    if (rule.NearRivers)
                        coverage *= Band(HasRivers ? RiverDistances[row * Resolution + column] : float.MaxValue, 0f, rule.RiverDistance, rule.RiverBlend);
                    if (coverage > 0f && rule.NoiseAmount > 0f)
                    {
                        var noise = new NoiseTable { Permutation = Permutations, Start = rule.NoiseStart, OffsetX = rule.NoiseOffsetX, OffsetY = rule.NoiseOffsetY };
                        var value = noise.Fbm(u * SizeX / rule.NoiseScale, v * SizeZ / rule.NoiseScale, 3, 0.5f, 2f);
                        var patch = math.saturate((value - 0.5f) * 3f + 0.5f);
                        coverage *= BurstMath.Lerp(1f, patch, rule.NoiseAmount);
                    }

                    for (var j = 0; j <= i; j++)
                        Weights[cell + j] *= 1f - coverage;
                    Weights[cell + i + 1] = coverage;
                }
            }
        }

        // Bilinear height at (u, v) in 0-1.
        private float SampleHeight(float u, float v)
        {
            var x = math.saturate(u) * (HeightResolution - 1);
            var y = math.saturate(v) * (HeightResolution - 1);
            var x0 = math.min((int)x, HeightResolution - 2);
            var y0 = math.min((int)y, HeightResolution - 2);
            var fx = x - x0;
            var fy = y - y0;
            var bottom = BurstMath.Lerp(Heights[y0 * HeightResolution + x0], Heights[y0 * HeightResolution + x0 + 1], fx);
            var top = BurstMath.Lerp(Heights[(y0 + 1) * HeightResolution + x0], Heights[(y0 + 1) * HeightResolution + x0 + 1], fx);
            return BurstMath.Lerp(bottom, top, fy);
        }

        private float SlopeDegrees(float u, float v)
        {
            var step = 1f / (HeightResolution - 1);
            var dx = (SampleHeight(u + step, v) - SampleHeight(u - step, v)) * SizeY / (2f * step * SizeX);
            var dz = (SampleHeight(u, v + step) - SampleHeight(u, v - step)) * SizeY / (2f * step * SizeZ);
            return math.atan(math.sqrt(dx * dx + dz * dz)) * (180f / math.PI);
        }

        // Meters the ground at (u, v) lies above the average of eight points on a circle around it.
        private float Curvature(float u, float v, float radius)
        {
            var du = radius / SizeX;
            var dv = radius / SizeZ;
            var sum = 0f;
            for (var k = 0; k < 8; k++)
            {
                var angle = k * (math.PI / 4f);
                sum += SampleHeight(u + math.cos(angle) * du, v + math.sin(angle) * dv);
            }

            return (SampleHeight(u, v) - sum / 8f) * SizeY;
        }

        // 1 inside [min, max] (either order), smoothly down to 0 over `blend` outside it.
        private static float Band(float value, float min, float max, float blend)
        {
            var low = math.min(min, max);
            var high = math.max(min, max);
            var outside = value < low ? low - value : value > high ? value - high : 0f;
            if (outside <= 0f)
                return 1f;
            if (blend <= 0f)
                return 0f;
            return 1f - BurstMath.Smooth(outside / blend);
        }
    }
}
