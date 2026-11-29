using System;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Samples
{
    /// <summary>
    /// A custom terrain layer: it turns the slopes below it into flat steps. Add it to a Terrain Profile from the
    /// <b>+</b> menu, under <b>Custom</b>, after the layers that make the ground.
    /// </summary>
    [Serializable]
    public sealed class TerraceLayer : HeightLayer
    {
        [SerializeField, Min(0.5f)]
        [Tooltip("Height of each step, in meters.")]
        private float stepHeight = 5f;

        [SerializeField, Range(0f, 0.95f)]
        [Tooltip("How much of each step slopes up to the next one. 0 gives vertical walls.")]
        private float ramp = 0.35f;

        /// <summary>Height of each step in meters (at least 0.5).</summary>
        public float StepHeight
        {
            get => stepHeight;
            set => stepHeight = Mathf.Max(0.5f, value);
        }

        public override string DisplayName => "Terraces";
        public override string Summary => "flat steps";
        public override string SettingsSummary => $"{Short(stepHeight)} m";

        public override string Description =>
            "Cuts the ground into flat terraces. Put it after the layers that make the ground. Step Height is in meters, " +
            "so it looks the same on any terrain; Ramp softens the walls between steps.";

        public override string GetWarning(System.Collections.Generic.IReadOnlyList<HeightLayer> stack, int index)
        {
            return Enabled && !HasGroundAbove(stack, index)
                ? "There is nothing to cut: no enabled layer above this one adds height, and the terrain starts flat at 0."
                : null;
        }

        public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
        {
            // Heights are fractions of the terrain's height, so convert the step from meters.
            var step = stepHeight / context.Size.y;
            var wall = Mathf.Max(0.0001f, ramp);

            for (var y = 0; y < context.Resolution; y++)
            for (var x = 0; x < context.Resolution; x++)
            {
                var height = heights[y, x];
                var level = Mathf.Floor(height / step);
                var within = height / step - level; // 0 to 1 across the step
                var rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - wall, 1f, within));
                var terraced = (level + rise) * step;

                // The layer applies its own Strength; the Area of Effect is handled by the package.
                heights[y, x] = Mathf.Clamp01(Mathf.Lerp(height, terraced, Strength));
            }
        }
    }
}
