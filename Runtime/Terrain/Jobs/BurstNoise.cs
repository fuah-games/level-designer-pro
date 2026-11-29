using Unity.Collections;
using Unity.Mathematics;

namespace FuahGames.LevelDesignerPro.Terrains.Jobs
{
    /// <summary>
    /// <see cref="GradientNoise"/> on native memory, for Burst jobs: the same table, the same maths, so a job gives the
    /// noise the managed class gives (within float rounding). Reading from several threads is safe.
    /// </summary>
    internal struct NoiseTable
    {
        internal const int TableLength = 512;
        private const float Diagonal = 0.70710678f;
        private const float Normalize = 1.41421356f;

        // Several tables can share one array: this one starts at Start.
        [ReadOnly] public NativeArray<byte> Permutation;
        public int Start;
        public float OffsetX;
        public float OffsetY;

        /// <summary>Copies <paramref name="noise"/>'s table into a new native array.</summary>
        public static NoiseTable Create(GradientNoise noise, Allocator allocator)
        {
            var table = new NoiseTable
            {
                Permutation = new NativeArray<byte>(noise.Permutation, allocator),
                OffsetX = noise.OffsetX,
                OffsetY = noise.OffsetY,
            };
            return table;
        }

        /// <summary>Single octave at (x, y), in lattice units, in [0, 1].</summary>
        public float Sample(float x, float y)
        {
            x += OffsetX;
            y += OffsetY;

            var x0 = (int)math.floor(x);
            var y0 = (int)math.floor(y);
            var fx = x - x0;
            var fy = y - y0;

            var xi = x0 & 255;
            var yi = y0 & 255;

            var n00 = Dot(Permutation[Start + Permutation[Start + xi] + yi], fx, fy);
            var n10 = Dot(Permutation[Start + Permutation[Start + xi + 1] + yi], fx - 1f, fy);
            var n01 = Dot(Permutation[Start + Permutation[Start + xi] + yi + 1], fx, fy - 1f);
            var n11 = Dot(Permutation[Start + Permutation[Start + xi + 1] + yi + 1], fx - 1f, fy - 1f);

            var u = Fade(fx);
            var v = Fade(fy);
            var value = BurstMath.Lerp(BurstMath.Lerp(n00, n10, u), BurstMath.Lerp(n01, n11, u), v);
            return math.saturate(value * Normalize * 0.5f + 0.5f);
        }

        public float Fbm(float x, float y, int octaves, float persistence, float lacunarity)
        {
            float sum = 0f, amplitude = 1f, total = 0f, frequency = 1f;
            for (var octave = 0; octave < octaves; octave++)
            {
                sum += amplitude * Sample(x * frequency + octave * 31.7f, y * frequency + octave * 17.3f);
                total += amplitude;
                amplitude *= persistence;
                frequency *= lacunarity;
            }

            return total > 0f ? sum / total : 0f;
        }

        public float Ridged(float x, float y, int octaves, float persistence, float lacunarity, float sharpness)
        {
            float sum = 0f, amplitude = 1f, total = 0f, frequency = 1f;
            for (var octave = 0; octave < octaves; octave++)
            {
                var n = Sample(x * frequency + octave * 31.7f, y * frequency + octave * 17.3f);
                var ridge = 1f - math.abs(n * 2f - 1f);
                sum += amplitude * math.pow(ridge, sharpness);
                total += amplitude;
                amplitude *= persistence;
                frequency *= lacunarity;
            }

            return total > 0f ? sum / total : 0f;
        }

        // The eight unit gradients of GradientNoise, picked by the low three bits of the hash.
        private static float Dot(int hash, float x, float y)
        {
            switch (hash & 7)
            {
                case 0: return x;
                case 1: return -x;
                case 2: return y;
                case 3: return -y;
                case 4: return Diagonal * x + Diagonal * y;
                case 5: return -Diagonal * x + Diagonal * y;
                case 6: return Diagonal * x - Diagonal * y;
                default: return -Diagonal * x - Diagonal * y;
            }
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    /// <summary>The <c>Mathf</c> helpers the managed layers use, written the same way for Burst.</summary>
    internal static class BurstMath
    {
        /// <summary>Like <c>Mathf.Lerp</c>: <paramref name="t"/> is clamped to 0-1.</summary>
        public static float Lerp(float a, float b, float t)
        {
            t = math.saturate(t);
            return a + (b - a) * t;
        }

        /// <summary>Like <c>Mathf.InverseLerp</c>: 0-1 position of <paramref name="value"/> between a and b (0 when they're equal).</summary>
        public static float InverseLerp(float a, float b, float value)
        {
            return a != b ? math.saturate((value - a) / (b - a)) : 0f;
        }

        /// <summary>Like <c>Mathf.SmoothStep(0, 1, t)</c>.</summary>
        public static float Smooth(float t)
        {
            t = math.saturate(t);
            return -2f * t * t * t + 3f * t * t;
        }
    }
}
