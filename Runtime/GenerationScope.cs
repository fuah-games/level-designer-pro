using System;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Placement;

namespace FuahGames.LevelDesignerPro
{
    /// <summary>
    /// Groups several generation calls into one generation, for building a whole level from code. Created by
    /// <see cref="LevelDesignerEngine.BeginGeneration"/> and ended by <see cref="Dispose"/> (use it in a <c>using</c> block).
    /// </summary>
    /// <remarks>
    /// While the scope is open, every placement call on its engine continues one shared random sequence instead of
    /// restarting from the seed, so different spawns don't repeat each other's pattern. The seed is chosen once, when
    /// the scope begins: replaying the same calls with <see cref="Seed"/> rebuilds the same level. In edit mode, the
    /// whole scope is a single Undo step.
    /// </remarks>
    public sealed class GenerationScope : IDisposable
    {
        private readonly LevelDesignerEngine engine;
        private readonly IDisposable undoBatch;
        private readonly bool ownsGeneration;
        private bool disposed;

        internal GenerationScope(LevelDesignerEngine engine, GenerationScope outer)
        {
            this.engine = engine;
            if (outer != null)
            {
                // A nested scope joins the open one: same sequence and counts, and only the outer scope ends the generation.
                Random = outer.Random;
                EntryCounts = outer.EntryCounts;
                return;
            }

            ownsGeneration = true;
            undoBatch = ObjectPlacement.EditorBeginBatch?.Invoke($"Generate {engine.name}");
            Random = engine.StartGeneration();
            EntryCounts = new Dictionary<PaletteEntry, int>();
        }

        // Instances placed so far in this scope, per palette entry with Limit Count on.
        internal Dictionary<PaletteEntry, int> EntryCounts { get; }

        /// <summary>The seed this generation started from. Set it as a fixed seed to rebuild the same level.</summary>
        public int Seed => Random.Seed;

        /// <summary>
        /// The generation's random sequence, shared with the placement calls. Use it for your own choices (positions,
        /// counts, which prefab to spawn) so they are repeatable from <see cref="Seed"/> too.
        /// </summary>
        public SeededRandom Random { get; }

        /// <summary>Ends the generation and, in edit mode, closes its Undo step. Disposing a nested scope, or disposing
        /// twice, does nothing.</summary>
        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            if (!ownsGeneration)
                return;

            if (engine != null)
                engine.EndGeneration(this);
            undoBatch?.Dispose();
        }
    }
}
