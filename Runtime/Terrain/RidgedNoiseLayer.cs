using System;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// Ridged fractal noise: sharp crests, for mountain ranges. Same options as <see cref="NoiseLayer"/> plus
    /// <see cref="Sharpness"/>.
    /// </summary>
    [Serializable]
    public sealed class RidgedNoiseLayer : NoiseLayer
    {
        [SerializeField]
        [Range(1f, 4f)]
        [Tooltip("How narrow the crests are. 1 is soft ridges; higher values give thin, sharp crests.")]
        private float sharpness = 2f;

        /// <summary>How narrow the crests are (1-4). 1 gives soft ridges.</summary>
        public float Sharpness
        {
            get => sharpness;
            set => sharpness = Mathf.Clamp(value, 1f, 4f);
        }

        /// <inheritdoc/>
        public override string DisplayName => "Ridged Noise";

        /// <inheritdoc/>
        public override string Summary => "mountain ranges";

        /// <inheritdoc/>
        public override string Description =>
            "Sharp crests and ridge lines, like mountain ranges. Plain Noise makes soft, rounded bumps; Ridged Noise folds the noise over so its peaks become narrow ridges with valleys between them. " +
            "Put it after a Noise layer with Combine = Max, so the mountains rise out of the hills without raising the valleys. " +
            "Sharpness makes the crests thinner.";

        internal override bool IsRidged => true;

        internal override float RidgedSharpness => sharpness;

        /// <inheritdoc/>
        protected override float Sample(GradientNoise noise, float x, float y)
        {
            return noise.Ridged(x, y, Octaves, Persistence, Lacunarity, sharpness);
        }
    }
}
