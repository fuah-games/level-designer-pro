using System;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Placement
{
    /// <summary>
    /// World-space Perlin noise that decides where Area mode places instances, giving natural patches and clearings.
    /// The pattern is fixed in the world and shifted by a seed, so the same seed always gives the same patches.
    /// </summary>
    /// <remarks>
    /// Raw Perlin values cluster around 0.5, so a plain threshold wouldn't match the requested coverage. <see cref="Rank"/>
    /// converts each value to its rank among typical noise values (a lookup table built once), which is close to uniform:
    /// keeping points whose rank is above <c>1 - coverage</c> covers about that fraction of the ground.
    /// </remarks>
    public static class DensityNoise
    {
        /// <summary>Half-width, in rank units, of the soft fade at the edge of each patch.</summary>
        public const float EdgeSoftness = 0.05f;

        private const int TableSide = 128;
        private static readonly float[] SortedSamples = BuildTable();

        // Samples the noise on an irregular grid (avoiding integer coordinates, where Perlin noise is always 0.5) and sorts them.
        private static float[] BuildTable()
        {
            var samples = new float[TableSide * TableSide];
            for (var y = 0; y < TableSide; y++)
            for (var x = 0; x < TableSide; x++)
                samples[y * TableSide + x] = Mathf.PerlinNoise((x + 0.37f) * 0.173f, (y + 0.61f) * 0.219f);
            Array.Sort(samples);
            return samples;
        }

        /// <summary>
        /// The noise at a world position (X and Z), as a rank between 0 and 1 that is close to uniformly distributed.
        /// </summary>
        /// <param name="position">World position. Only X and Z are used.</param>
        /// <param name="scale">Size of the patches, in world units.</param>
        /// <param name="seed">Shifts the whole pattern; the same seed always gives the same pattern.</param>
        /// <returns>The rank, from 0 to 1.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is 0 or less.</exception>
        public static float Rank(Vector3 position, float scale, int seed)
        {
            if (scale <= 0f)
                throw new ArgumentOutOfRangeException(nameof(scale), "The noise scale must be greater than 0.");

            var offset = Offset(seed);
            var value = Mathf.PerlinNoise(position.x / scale + offset.x, position.z / scale + offset.y);

            var index = Array.BinarySearch(SortedSamples, value);
            if (index < 0)
                index = ~index;
            return (float)index / SortedSamples.Length;
        }

        /// <summary>
        /// The chance, from 0 to 1, that a point at <paramref name="position"/> is kept with the given <paramref name="coverage"/>:
        /// 1 inside a patch, 0 in a clearing, and a soft fade between them.
        /// </summary>
        /// <param name="position">World position. Only X and Z are used.</param>
        /// <param name="scale">Size of the patches, in world units.</param>
        /// <param name="coverage">Share of the ground the patches cover, from 0 to 1.</param>
        /// <param name="seed">Shifts the whole pattern.</param>
        /// <returns>The chance, from 0 to 1.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is 0 or less, with a coverage between
        /// 0 and 1.</exception>
        public static float KeepChance(Vector3 position, float scale, float coverage, int seed)
        {
            if (coverage >= 1f)
                return 1f;
            if (coverage <= 0f)
                return 0f;

            var threshold = 1f - coverage;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(threshold - EdgeSoftness, threshold + EdgeSoftness, Rank(position, scale, seed)));
        }

        // A per-seed shift, kept within a few hundred units because Perlin noise loses precision far from the origin.
        private static Vector2 Offset(int seed)
        {
            var random = new SeededRandom(seed);
            return new Vector2(random.Range(-500f, 500f), random.Range(-500f, 500f));
        }
    }
}
