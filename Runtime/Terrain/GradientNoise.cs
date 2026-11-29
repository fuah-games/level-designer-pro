using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// Seeded 2D gradient (Perlin) noise. The permutation table is shuffled from a <see cref="SeededRandom"/>, so the
    /// same seed always gives the same noise and a different seed gives a different shape (no far-away offsets, which
    /// lose float precision). All values are in [0, 1].
    /// </summary>
    public sealed class GradientNoise
    {
        private const int TableSize = 256;
        private const float Diagonal = 0.70710678f;
        // The largest value 2D gradient noise reaches with unit gradients is √2 / 2.
        private const float Normalize = 1.41421356f;

        private static readonly Vector2[] Gradients =
        {
            new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
            new Vector2(Diagonal, Diagonal), new Vector2(-Diagonal, Diagonal),
            new Vector2(Diagonal, -Diagonal), new Vector2(-Diagonal, -Diagonal),
        };

        private readonly byte[] permutation = new byte[TableSize * 2];
        private readonly float offsetX;
        private readonly float offsetY;

        /// <summary>Creates a noise whose shape comes from the random sequence.</summary>
        /// <param name="random">Source of randomness.</param>
        public GradientNoise(SeededRandom random)
        {
            var table = new byte[TableSize];
            for (var i = 0; i < TableSize; i++)
                table[i] = (byte)i;

            // Fisher–Yates.
            for (var i = TableSize - 1; i > 0; i--)
            {
                var j = (int)(random.NextUInt() % (uint)(i + 1));
                (table[i], table[j]) = (table[j], table[i]);
            }

            for (var i = 0; i < permutation.Length; i++)
                permutation[i] = table[i & (TableSize - 1)];

            // Moves the lattice off the origin, so every octave isn't zero at the terrain's corner.
            offsetX = random.Range(0f, TableSize);
            offsetY = random.Range(0f, TableSize);
        }

        // The shuffled table and lattice offset, for the Burst jobs, which repeat Sample on native memory.
        internal byte[] Permutation => permutation;
        internal float OffsetX => offsetX;
        internal float OffsetY => offsetY;

        /// <summary>Single octave at (x, y), in lattice units: one lattice cell per unit.</summary>
        /// <param name="x">X in lattice units.</param>
        /// <param name="y">Y in lattice units.</param>
        /// <returns>The value, from 0 to 1.</returns>
        public float Sample(float x, float y)
        {
            x += offsetX;
            y += offsetY;

            var x0 = Mathf.FloorToInt(x);
            var y0 = Mathf.FloorToInt(y);
            var fx = x - x0;
            var fy = y - y0;

            var xi = x0 & (TableSize - 1);
            var yi = y0 & (TableSize - 1);

            var n00 = Dot(permutation[permutation[xi] + yi], fx, fy);
            var n10 = Dot(permutation[permutation[xi + 1] + yi], fx - 1f, fy);
            var n01 = Dot(permutation[permutation[xi] + yi + 1], fx, fy - 1f);
            var n11 = Dot(permutation[permutation[xi + 1] + yi + 1], fx - 1f, fy - 1f);

            var u = Fade(fx);
            var v = Fade(fy);
            var value = Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v);
            return Mathf.Clamp01(value * Normalize * 0.5f + 0.5f);
        }

        /// <summary>
        /// Fractal Brownian motion: <paramref name="octaves"/> layers of noise, each <paramref name="lacunarity"/> times
        /// finer and <paramref name="persistence"/> times weaker than the one before. Rolling hills.
        /// </summary>
        /// <param name="x">X in lattice units.</param>
        /// <param name="y">Y in lattice units.</param>
        /// <param name="octaves">Number of layers of noise.</param>
        /// <param name="persistence">Strength of each octave compared to the previous one.</param>
        /// <param name="lacunarity">How much finer each octave is.</param>
        /// <returns>The value, from 0 to 1.</returns>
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

        /// <summary>
        /// Ridged fractal noise: like <see cref="Fbm"/>, but each octave is folded into a sharp crest, raised to
        /// <paramref name="sharpness"/>. Mountain ranges.
        /// </summary>
        /// <param name="x">X in lattice units.</param>
        /// <param name="y">Y in lattice units.</param>
        /// <param name="octaves">Number of layers of noise.</param>
        /// <param name="persistence">Strength of each octave compared to the previous one.</param>
        /// <param name="lacunarity">How much finer each octave is.</param>
        /// <param name="sharpness">Exponent that narrows the crests.</param>
        /// <returns>The value, from 0 to 1.</returns>
        public float Ridged(float x, float y, int octaves, float persistence, float lacunarity, float sharpness)
        {
            float sum = 0f, amplitude = 1f, total = 0f, frequency = 1f;
            for (var octave = 0; octave < octaves; octave++)
            {
                var n = Sample(x * frequency + octave * 31.7f, y * frequency + octave * 17.3f);
                var ridge = 1f - Mathf.Abs(n * 2f - 1f);
                sum += amplitude * Mathf.Pow(ridge, sharpness);
                total += amplitude;
                amplitude *= persistence;
                frequency *= lacunarity;
            }

            return total > 0f ? sum / total : 0f;
        }

        private float Dot(int hash, float x, float y)
        {
            var gradient = Gradients[hash & 7];
            return gradient.x * x + gradient.y * y;
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    }
}
