using System;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Terrains.Jobs;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// Cuts the ground above <see cref="BaseHeight"/> into flat ledges, one every <see cref="StepHeight"/>, joined by
    /// walls: stepped cliffs, mesas and rice fields. It only moves ground up or down by less than half a step.
    /// </summary>
    [Serializable]
    public sealed class TerraceLayer : HeightLayer
    {
        // The narrowest wall, as a share of a step: even at full sharpness it spans more than one rounding error.
        internal const float MinWall = 0.02f;

        [SerializeField]
        [Range(0.01f, 1f)]
        [Tooltip("Height between one ledge and the next, as a fraction of the terrain's height.")]
        private float stepHeight = 0.1f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Height of the lowest ledge, as a fraction of the terrain's height. Ground below it is left as it is, so a base just above the sea level keeps the sea floor and the shore smooth.")]
        private float baseHeight;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How steep the walls between ledges are. 0 leaves the ground as it is; 1 gives vertical walls and the widest ledges.")]
        private float sharpness = 0.7f;

        /// <summary>Height between one ledge and the next, from 0.01 to 1 of the terrain's height.</summary>
        public float StepHeight
        {
            get => stepHeight;
            set => stepHeight = Mathf.Clamp(value, 0.01f, 1f);
        }

        /// <summary>Height of the lowest ledge, from 0 to 1 of the terrain's height. Ground below it doesn't change.</summary>
        public float BaseHeight
        {
            get => baseHeight;
            set => baseHeight = Mathf.Clamp01(value);
        }

        /// <summary>How steep the walls are (0-1): 0 changes nothing, 1 gives vertical walls.</summary>
        public float Sharpness
        {
            get => sharpness;
            set => sharpness = Mathf.Clamp01(value);
        }

        /// <inheritdoc/>
        public override string DisplayName => "Terrace";

        /// <inheritdoc/>
        public override string SettingsSummary => $"steps of {Short(stepHeight)}";

        /// <inheritdoc/>
        public override string Summary => "flat ledges and walls";

        /// <inheritdoc/>
        public override string Description =>
            "Cuts the ground into flat ledges joined by walls, for stepped cliffs, mesas or rice fields. Ledges are at Base Height and every Step Height above it; " +
            "ground below Base Height stays as it is. Put it after the layers that make the ground, and after the island masks to give every island its ledges.";

        /// <inheritdoc/>
        public override string GetWarning(IReadOnlyList<HeightLayer> stack, int index)
        {
            var warning = base.GetWarning(stack, index);
            if (warning != null || !Enabled || HasGroundAbove(stack, index))
                return warning;

            return "There is nothing to cut: no enabled layer above this one adds height, and the terrain starts flat at 0.";
        }

        /// <inheritdoc/>
        public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
        {
            var wall = Mathf.Max(MinWall, 1f - sharpness);
            var strength = Strength;
            var rows = heights.GetLength(0);
            var columns = heights.GetLength(1);

            for (var y = 0; y < rows; y++)
            {
                for (var x = 0; x < columns; x++)
                {
                    var h = heights[y, x];
                    if (h <= baseHeight)
                        continue;

                    var steps = (h - baseHeight) / stepHeight;
                    var level = Mathf.Floor(steps);
                    // Across a step: flat on the ledges at both ends, with the wall in the middle.
                    var rise = Mathf.Clamp01((steps - level - 0.5f) / wall + 0.5f);
                    var terraced = baseHeight + (level + rise) * stepHeight;
                    heights[y, x] = Mathf.Clamp01(Mathf.Lerp(h, terraced, strength));
                }
            }
        }

        internal override bool TryApplyBurst(NativeArray<float> heights, HeightContext context, SeededRandom random)
        {
            new TerraceLayerJob
            {
                Heights = heights,
                Resolution = context.Resolution,
                StepHeight = stepHeight,
                BaseHeight = baseHeight,
                Wall = Mathf.Max(MinWall, 1f - sharpness),
                Strength = Strength,
            }.Schedule(context.Resolution, 4).Complete();
            return true;
        }
    }
}
