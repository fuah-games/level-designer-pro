using System;
using System.Collections.Generic;
using System.Globalization;
using FuahGames.LevelDesignerPro.Areas;
using Unity.Collections;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// One step of a <see cref="TerrainProfile"/>. Layers run in order, each reshaping the heightmap the previous ones
    /// left. Every layer type has its own meaning (noise adds hills, a mask fades the edges to the sea...), and
    /// <see cref="Strength"/> fades its effect in or out.
    /// </summary>
    [Serializable]
    public abstract class HeightLayer
    {
        [SerializeField]
        [Tooltip("Your own name for this layer, shown in the layer list instead of its type, to tell similar layers apart. It doesn't affect the generation.")]
        private string customName = string.Empty;

        [SerializeField]
        [Tooltip("Whether this layer takes part in the generation.")]
        private bool enabled = true;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much of this layer's effect is applied. 0 does nothing; 1 is the full effect.")]
        private float strength = 1f;

        [SerializeField]
        private AreaOfEffect areaOfEffect = new AreaOfEffect();

        /// <summary>Whether the layer takes part in the generation. On by default.</summary>
        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }

        /// <summary>
        /// Your own name for the layer, to tell similar layers apart; empty by default. Never null. It doesn't affect the
        /// generation.
        /// </summary>
        public string CustomName
        {
            get => customName ?? string.Empty;
            set => customName = value ?? string.Empty;
        }

        /// <summary>
        /// The layer's main settings in a few characters (for example "Max 0.6"), shown on its row in the Inspector's layer
        /// list. Null if it has none.
        /// </summary>
        public virtual string SettingsSummary => null;

        /// <summary>A number as <see cref="SettingsSummary"/> shows it: at most two decimals, with a dot.</summary>
        /// <param name="value">The number to format.</param>
        /// <returns>The text.</returns>
        protected static string Short(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>How much of the layer's effect is applied, from 0 (none) to 1 (full). Values outside are clamped.</summary>
        public float Strength
        {
            get => strength;
            set => strength = Mathf.Clamp01(value);
        }

        /// <summary>
        /// Limits the layer to part of the terrain (off by default, so the layer acts on the whole terrain). The terrain
        /// generation blends the layer's result in by the area's weight (times <see cref="Strength"/>), so any layer, built
        /// in or your own, supports it without doing anything.
        /// </summary>
        public AreaOfEffect AreaOfEffect => areaOfEffect ??= new AreaOfEffect();

        /// <summary>A copy of this layer with the same settings, sharing nothing with it.</summary>
        /// <returns>The copy, of the same type.</returns>
        public HeightLayer Clone()
        {
            return (HeightLayer)JsonUtility.FromJson(JsonUtility.ToJson(this), GetType());
        }

        /// <summary>
        /// A message when the layer's current settings can't give a sensible result (for example heights below the seabed),
        /// or null when they're fine. The Inspector shows it under the layer's fields; generation still runs.
        /// </summary>
        public virtual string Warning => null;

        /// <summary>
        /// Whether this layer, as it is set now, adds height to the terrain below it. Layers that dig, fade or only reshape
        /// return false. Used to tell whether a layer that subtracts height has anything to subtract from.
        /// </summary>
        public virtual bool RaisesHeights => false;

        /// <summary>
        /// Like <see cref="Warning"/>, for a layer at <paramref name="index"/> of <paramref name="stack"/>: it can also
        /// warn about its position (for example a layer that subtracts height with nothing above it to subtract from).
        /// The Inspector shows this one.
        /// </summary>
        /// <param name="stack">The profile's layers.</param>
        /// <param name="index">Position of this layer in the stack.</param>
        /// <returns>The message, or null.</returns>
        public virtual string GetWarning(IReadOnlyList<HeightLayer> stack, int index) => Warning;

        /// <summary>
        /// Whether an enabled layer above <paramref name="index"/> adds height where this layer has effect: an earlier layer
        /// that <see cref="RaisesHeights"/> and acts on the whole terrain or on an area that overlaps this layer's. Layers that
        /// carve, shape or mask the ground use it to warn when they have nothing to work on.
        /// </summary>
        /// <param name="stack">The profile's layers.</param>
        /// <param name="index">Position of this layer in the stack.</param>
        /// <returns>True when there is ground for this layer to work on.</returns>
        protected bool HasGroundAbove(IReadOnlyList<HeightLayer> stack, int index)
        {
            for (var i = 0; i < index && i < stack.Count; i++)
            {
                if (stack[i] != null && stack[i].RaisesHeights && AreaOfEffect.Overlaps(stack[i].AreaOfEffect))
                    return true;
            }

            return false;
        }

        /// <summary>A few words on what the layer is for, shown next to its name in the Inspector's add menu. Null if it has none.</summary>
        public virtual string Summary => null;

        /// <summary>
        /// A short explanation of what the layer is for and how to combine it with others, shown in the Inspector under
        /// "About this layer". Null if it has none.
        /// </summary>
        public virtual string Description => null;

        /// <summary>
        /// A line of extra information about the layer on a heightmap of <paramref name="resolution"/> samples per side (for
        /// example how many droplets erosion drops), shown under its fields in the Inspector. Null if it has none.
        /// </summary>
        /// <param name="resolution">Heightmap samples per side.</param>
        /// <returns>The line, or null.</returns>
        public virtual string GetInfo(int resolution) => null;

        /// <summary>Name shown in the Inspector's layer list.</summary>
        public virtual string DisplayName => GetType().Name;

        /// <summary>
        /// Reshapes <paramref name="heights"/> (indexed <c>[row, column]</c>, normalized 0-1). Use only
        /// <paramref name="random"/> for randomness: it belongs to this layer alone, so other layers don't depend on it.
        /// </summary>
        /// <param name="heights">The heightmap to change, <c>[row, column]</c> from 0 to 1.</param>
        /// <param name="context">Resolution, size, sea level and blocked areas of the terrain.</param>
        /// <param name="random">This layer's own random sequence.</param>
        public abstract void Apply(float[,] heights, HeightContext context, SeededRandom random);

        /// <summary>
        /// The Burst version of <see cref="Apply"/>, on the heightmap as a flat native array (row after row). It must give
        /// the result <see cref="Apply"/> gives (within float rounding) and use <paramref name="random"/> exactly as
        /// <see cref="Apply"/> does. Layers without one return false, without touching the heights or the random, and
        /// <see cref="TerrainGeneration"/> runs <see cref="Apply"/> for them instead.
        /// </summary>
        internal virtual bool TryApplyBurst(NativeArray<float> heights, HeightContext context, SeededRandom random) => false;
    }
}
