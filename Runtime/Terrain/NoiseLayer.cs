using System;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Terrains.Jobs;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>How a noise layer merges with the heights below it.</summary>
    public enum NoiseCombine
    {
        /// <summary>Adds the noise on top: hills over what is there.</summary>
        Add,

        /// <summary>Keeps the taller of the two: peaks rise without lifting the valleys.</summary>
        Max,

        /// <summary>Subtracts the noise: basins and valleys.</summary>
        Subtract,
    }

    /// <summary>
    /// Fractal noise (fBm): rolling hills. Feature sizes are in world meters, so a profile keeps its look on any terrain size.
    /// </summary>
    [Serializable]
    public class NoiseLayer : HeightLayer
    {
        [SerializeField]
        [Tooltip("How the noise merges with the heights below: Add on top, Max keeps the taller, Subtract digs.")]
        private NoiseCombine combine = NoiseCombine.Add;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Height of the noise, as a fraction of the terrain's height.")]
        private float height = 0.5f;

        [SerializeField]
        [Min(1f)]
        [Tooltip("Size in meters of the largest features.")]
        private float scale = 300f;

        [SerializeField]
        [Range(1, 8)]
        [Tooltip("Layers of detail. Each one adds finer features.")]
        private int octaves = 4;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much each octave contributes compared to the previous one. Higher is rougher.")]
        private float persistence = 0.5f;

        [SerializeField]
        [Min(1f)]
        [Tooltip("How much finer each octave is than the previous one.")]
        private float lacunarity = 2f;

        [SerializeField]
        [Tooltip("Moves the noise across the terrain, in meters.")]
        private Vector2 offset;

        /// <summary>How the noise merges with the heights below: added, the taller of both, or subtracted.</summary>
        public NoiseCombine Combine
        {
            get => combine;
            set => combine = value;
        }

        /// <summary>Height of the noise, from 0 to 1 of the terrain's height.</summary>
        public float Height
        {
            get => height;
            set => height = Mathf.Clamp01(value);
        }

        /// <summary>Size in meters of the largest features (at least 1).</summary>
        public float Scale
        {
            get => scale;
            set => scale = Mathf.Max(1f, value);
        }

        /// <summary>Layers of detail, each adding finer features (1-8).</summary>
        public int Octaves
        {
            get => octaves;
            set => octaves = Mathf.Clamp(value, 1, 8);
        }

        /// <summary>How much each octave contributes compared to the previous one (0-1). Higher is rougher.</summary>
        public float Persistence
        {
            get => persistence;
            set => persistence = Mathf.Clamp01(value);
        }

        /// <summary>How much finer each octave is than the previous one (at least 1).</summary>
        public float Lacunarity
        {
            get => lacunarity;
            set => lacunarity = Mathf.Max(1f, value);
        }

        /// <summary>Moves the noise across the terrain, in meters.</summary>
        public Vector2 Offset
        {
            get => offset;
            set => offset = value;
        }

        /// <inheritdoc/>
        public override string DisplayName => "Noise";

        /// <inheritdoc/>
        public override string SettingsSummary => $"{combine} {Short(height)}";

        /// <inheritdoc/>
        public override string Summary => "rolling hills and plains";

        /// <inheritdoc/>
        public override string Description =>
            "Smooth, rolling terrain: hills, plains and valleys. It is the base of most terrains, so put it first with Combine = Add. " +
            "With Combine = Max it keeps whichever is taller, the noise or the ground below it, and with Subtract it digs basins into the layers above it. " +
            "Scale is the size of the hills in meters, and more Octaves add finer detail.";

        /// <inheritdoc/>
        public override bool RaisesHeights => Enabled && Strength > 0f && height > 0f && combine != NoiseCombine.Subtract;

        /// <inheritdoc/>
        public override string GetWarning(IReadOnlyList<HeightLayer> stack, int index)
        {
            var warning = base.GetWarning(stack, index);
            if (warning != null || !Enabled || combine != NoiseCombine.Subtract || Strength <= 0f || height <= 0f)
                return warning;

            // The terrain starts flat at 0 and can't go lower, so Subtract needs a layer above it that has raised it.
            for (var i = 0; i < index && i < stack.Count; i++)
            {
                if (stack[i] != null && stack[i].RaisesHeights)
                    return null;
            }

            return "Subtract has nothing to subtract from: no enabled layer above it adds height, and the terrain starts flat at 0, " +
                   "so this layer does nothing. Move it below a noise layer, or use Add or Max.";
        }

        /// <summary>The noise at a point in lattice units, in [0, 1]. Ridged noise overrides this.</summary>
        /// <param name="noise">The layer's seeded noise.</param>
        /// <param name="x">X in lattice units.</param>
        /// <param name="y">Y in lattice units.</param>
        /// <returns>The value, from 0 to 1.</returns>
        protected virtual float Sample(GradientNoise noise, float x, float y)
        {
            return noise.Fbm(x, y, octaves, persistence, lacunarity);
        }

        // What Ridged Noise changes for the Burst job: which noise function it samples.
        internal virtual bool IsRidged => false;
        internal virtual float RidgedSharpness => 1f;

        internal override bool TryApplyBurst(NativeArray<float> heights, HeightContext context, SeededRandom random)
        {
            var table = NoiseTable.Create(new GradientNoise(random), Allocator.TempJob);
            try
            {
                new NoiseLayerJob
                {
                    Heights = heights,
                    Noise = table,
                    Resolution = context.Resolution,
                    SizeX = context.Size.x,
                    SizeZ = context.Size.z,
                    OffsetX = offset.x,
                    OffsetY = offset.y,
                    InverseScale = 1f / scale,
                    Height = height,
                    Strength = Strength,
                    Octaves = Octaves,
                    Persistence = Persistence,
                    Lacunarity = Lacunarity,
                    Sharpness = RidgedSharpness,
                    Ridged = IsRidged,
                    Combine = (int)combine,
                }.Schedule(context.Resolution, 4).Complete();
            }
            finally
            {
                table.Permutation.Dispose();
            }

            return true;
        }

        /// <inheritdoc/>
        public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
        {
            var noise = new GradientNoise(random);
            var inverseScale = 1f / scale;
            var strength = Strength;
            var rows = heights.GetLength(0);
            var columns = heights.GetLength(1);

            for (var y = 0; y < rows; y++)
            {
                var worldZ = context.WorldZ(y) + offset.y;
                for (var x = 0; x < columns; x++)
                {
                    var n = Sample(noise, (context.WorldX(x) + offset.x) * inverseScale, worldZ * inverseScale) * height;
                    var h = heights[y, x];
                    switch (combine)
                    {
                        case NoiseCombine.Max:
                            h = Mathf.Lerp(h, Mathf.Max(h, n), strength);
                            break;
                        case NoiseCombine.Subtract:
                            h -= strength * n;
                            break;
                        default:
                            h += strength * n;
                            break;
                    }

                    heights[y, x] = Mathf.Clamp01(h);
                }
            }
        }
    }
}
