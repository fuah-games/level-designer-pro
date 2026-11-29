// PCG32 adapted from pcg-c-basic, Copyright 2014 Melissa O'Neill, licensed under the Apache License 2.0.
// Changed from the original: rewritten in C#, fixed stream, int seed, helper methods. See "Third Party Notices.md".
using System;
using UnityEngine;

namespace FuahGames.LevelDesignerPro
{
    /// <summary>
    /// Deterministic random number generator (PCG32): the same seed gives the same sequence on every
    /// platform and Unity version, unlike <see cref="UnityEngine.Random"/> (global state) or
    /// <see cref="System.Random"/> (implementation may differ between runtimes).
    /// </summary>
    public sealed class SeededRandom
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong Increment = 1442695040888963407UL;

        private ulong state;

        /// <summary>Creates a generator. The same seed always gives the same sequence.</summary>
        /// <param name="seed">Any integer.</param>
        public SeededRandom(int seed)
        {
            Seed = seed;
            NextUInt();
            state += (uint)seed;
            NextUInt();
        }

        /// <summary>The seed this generator started from.</summary>
        public int Seed { get; }

        /// <summary>A new non-negative seed, different on each call.</summary>
        /// <returns>A seed from 0 to <c>int.MaxValue</c>.</returns>
        public static int NewSeed() => Guid.NewGuid().GetHashCode() & int.MaxValue;

        /// <summary>The next value of the sequence.</summary>
        /// <returns>Any unsigned 32 bit integer.</returns>
        public uint NextUInt()
        {
            var old = state;
            state = old * Multiplier + Increment;
            var xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            var rotation = (int)(old >> 59);
            return (xorShifted >> rotation) | (xorShifted << (-rotation & 31));
        }

        /// <summary>A float in [0, 1).</summary>
        /// <returns>A value from 0 (included) to 1 (excluded).</returns>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>A float between <paramref name="min"/> and <paramref name="max"/>.</summary>
        /// <param name="min">Lowest value.</param>
        /// <param name="max">Highest value.</param>
        /// <returns>A value from <paramref name="min"/> to <paramref name="max"/>.</returns>
        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>A uniformly distributed point inside a circle of radius 1.</summary>
        /// <returns>The point.</returns>
        public Vector2 InsideUnitCircle()
        {
            var angle = NextFloat() * 2f * Mathf.PI;
            var radius = Mathf.Sqrt(NextFloat());
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
    }
}
