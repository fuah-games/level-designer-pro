using System;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Samples
{
    /// <summary>
    /// A custom terrain layer: it flattens the ground that rises above a ceiling into a plateau. Add it to a Terrain
    /// Profile from the <b>+</b> menu, under <b>Custom</b>, after the layers that make the ground.
    /// </summary>
    [Serializable]
    public sealed class PlateauLayer : HeightLayer
    {
        [SerializeField, Min(0f)]
        [Tooltip("Height of the plateau, in meters above the bottom of the terrain.")]
        private float ceiling = 20f;

        [SerializeField, Range(0f, 0.95f)]
        [Tooltip("How much of the ground above the ceiling shows through. 0 gives a perfectly flat top.")]
        private float roughness = 0.1f;

        /// <summary>Height of the plateau in meters (at least 0).</summary>
        public float Ceiling
        {
            get => ceiling;
            set => ceiling = Mathf.Max(0f, value);
        }

        public override string DisplayName => "Plateau";
        public override string Summary => "flat tops";
        public override string SettingsSummary => $"{Short(ceiling)} m";

        public override string Description =>
            "Flattens the ground above a ceiling into a plateau. Put it after the layers that make the ground. The ceiling " +
            "is in meters, so it looks the same on any terrain; Roughness keeps some of the hills on top.";

        public override string GetWarning(System.Collections.Generic.IReadOnlyList<HeightLayer> stack, int index)
        {
            return Enabled && !HasGroundAbove(stack, index)
                ? "There is nothing to flatten: no enabled layer above this one adds height, and the terrain starts flat at 0."
                : null;
        }

        public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
        {
            // Heights are fractions of the terrain's height, so convert the ceiling from meters.
            var top = ceiling / context.Size.y;

            for (var y = 0; y < context.Resolution; y++)
            for (var x = 0; x < context.Resolution; x++)
            {
                var height = heights[y, x];
                if (height <= top)
                    continue;

                var flattened = top + (height - top) * roughness;

                // The layer applies its own Strength; the Area of Effect is handled by the package.
                heights[y, x] = Mathf.Lerp(height, flattened, Strength);
            }
        }
    }
}
