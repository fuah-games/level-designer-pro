using System;
using UnityEngine;

namespace FuahGames.LevelDesignerPro
{
    /// <summary>
    /// The engine's random seed, shared by every generation feature. Each generation call starts a new
    /// random sequence from <see cref="Seed"/>, so the same seed and inputs always give the same result.
    /// </summary>
    [Serializable]
    public sealed class RandomSettings
    {
        [SerializeField]
        [Tooltip("Use the seed below for every generation. When off, each generation picks a new seed and writes it here, so you can turn this on to repeat a result.")]
        private bool useFixedSeed;

        [SerializeField]
        [Tooltip("Seed of the random sequence. With Fixed on, the same seed and inputs always give the same result.")]
        private int seed;

        /// <summary>
        /// Whether generations use <see cref="Seed"/>. When false, each generation replaces it with a new seed first.
        /// </summary>
        public bool UseFixedSeed
        {
            get => useFixedSeed;
            set => useFixedSeed = value;
        }

        /// <summary>The seed used by the next generation (with <see cref="UseFixedSeed"/>) or by the last one (without).</summary>
        public int Seed
        {
            get => seed;
            set => seed = value;
        }

        /// <summary>Sets <see cref="Seed"/> and turns <see cref="UseFixedSeed"/> on.</summary>
        /// <param name="value">The seed to use.</param>
        public void SetFixedSeed(int value)
        {
            seed = value;
            useFixedSeed = true;
        }

        /// <summary>
        /// Picks a new random seed, different from the current one, and turns <see cref="UseFixedSeed"/> on: another
        /// variation that can be repeated.
        /// </summary>
        /// <returns>The new seed.</returns>
        public int SetNewSeed()
        {
            int value;
            do
                value = SeededRandom.NewSeed();
            while (value == seed);

            SetFixedSeed(value);
            return value;
        }

        // Picks a new seed first unless the seed is fixed. Called once at the start of each generation.
        internal SeededRandom StartGeneration(Action recordChange)
        {
            if (!useFixedSeed)
            {
                recordChange?.Invoke();
                seed = SeededRandom.NewSeed();
            }

            return new SeededRandom(seed);
        }
    }
}
