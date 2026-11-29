using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace FuahGames.LevelDesignerPro.Placement
{
    /// <summary>
    /// A reusable set of prefabs to place. Engines reference a palette; in Area mode (and in Single
    /// mode with <see cref="SingleModePick.WeightedRandom"/>) each instance picks an entry by weight.
    /// </summary>
    [CreateAssetMenu(menuName = "FUAH Level Designer Pro/Prefab Palette", fileName = "PrefabPalette")]
    public sealed class PrefabPalette : ScriptableObject
    {
        [SerializeField]
        private List<PaletteEntry> entries = new List<PaletteEntry>();

        /// <summary>The palette's entries. Changes from code are not recorded for Undo.</summary>
        public List<PaletteEntry> Entries => entries;

        /// <summary>
        /// Creates a palette in memory. Save it with <c>AssetDatabase.CreateAsset</c> to reuse it in the Editor.
        /// </summary>
        /// <param name="prefabs">The prefabs of the first entries, each with weight 1.</param>
        /// <returns>The new palette.</returns>
        public static PrefabPalette Create(params GameObject[] prefabs)
        {
            var palette = CreateInstance<PrefabPalette>();
            foreach (var prefab in prefabs)
                palette.Add(prefab);
            return palette;
        }

        /// <summary>Adds an entry at the end of the palette.</summary>
        /// <param name="prefab">What the entry places.</param>
        /// <param name="weight">Relative chance in weighted picks.</param>
        /// <returns>The new entry.</returns>
        public PaletteEntry Add(GameObject prefab, float weight = 1f)
        {
            var entry = new PaletteEntry(prefab, weight);
            entries.Add(entry);
            return entry;
        }

        /// <summary>Whether any entry can be chosen by <see cref="PickWeighted"/>.</summary>
        public bool HasPickableEntries
        {
            get
            {
                foreach (var entry in entries)
                {
                    if (entry != null && entry.IsPickable)
                        return true;
                }

                return false;
            }
        }

        /// <summary>
        /// Picks an enabled entry with a prefab at random, with a chance proportional to its weight.
        /// </summary>
        /// <returns>The entry picked.</returns>
        /// <exception cref="InvalidOperationException">No entry is enabled, has a prefab, and has a weight above 0.</exception>
        public PaletteEntry PickWeighted()
        {
            return PickWeighted(() => Random.value, null) ?? throw NothingPickable();
        }

        /// <summary>
        /// Picks an entry like <see cref="PickWeighted()"/>, using <paramref name="random"/>, so the pick is repeatable.
        /// </summary>
        /// <param name="random">Source of randomness.</param>
        /// <returns>The entry picked.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
        /// <exception cref="InvalidOperationException">No entry can be picked.</exception>
        public PaletteEntry PickWeighted(SeededRandom random)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            return PickWeighted(random.NextFloat, null) ?? throw NothingPickable();
        }

        /// <summary>
        /// Picks, by weight, among the pickable entries that <paramref name="accepts"/>, for example the entries whose
        /// slope and height filters accept a surface point. Returns null when no entry is accepted, without using
        /// <paramref name="random"/>.
        /// </summary>
        /// <param name="random">Source of randomness.</param>
        /// <param name="accepts">Which entries may be picked.</param>
        /// <returns>The entry picked, or null.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> or <paramref name="accepts"/> is
        /// null.</exception>
        public PaletteEntry PickWeighted(SeededRandom random, Predicate<PaletteEntry> accepts)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));
            if (accepts == null)
                throw new ArgumentNullException(nameof(accepts));

            return PickWeighted(random.NextFloat, accepts);
        }

        private InvalidOperationException NothingPickable() =>
            new InvalidOperationException($"Palette '{name}' has no enabled entries with a prefab and a weight above 0.");

        // Draws a random value only when there is something to pick, so a rejected point doesn't shift the sequence.
        private PaletteEntry PickWeighted(Func<float> nextValue, Predicate<PaletteEntry> accepts)
        {
            bool Candidate(PaletteEntry entry) => entry != null && entry.IsPickable && (accepts == null || accepts(entry));

            var total = 0f;
            foreach (var entry in entries)
            {
                if (Candidate(entry))
                    total += entry.Weight;
            }

            if (total <= 0f)
                return null;

            var pick = nextValue() * total;
            PaletteEntry last = null;
            foreach (var entry in entries)
            {
                if (!Candidate(entry))
                    continue;

                last = entry;
                pick -= entry.Weight;
                if (pick < 0f)
                    return entry;
            }

            // UnityEngine.Random.value can return exactly 1.
            return last;
        }
    }
}
