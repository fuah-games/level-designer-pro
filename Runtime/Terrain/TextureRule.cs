using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>What a <see cref="TextureRule"/>'s height range is measured from.</summary>
    public enum HeightReference
    {
        /// <summary>Meters above the bottom of the terrain (its origin).</summary>
        Terrain,

        /// <summary>Meters above the sea level (negative below the water), so "sand just above the water" works on any terrain.</summary>
        SeaLevel,
    }

    /// <summary>
    /// One step of a <see cref="TextureProfile"/>: paints its <see cref="Layer"/> where the ground is inside the height and
    /// slope ranges, optionally broken up by noise. Rules run in order, each blending over what the ones below painted.
    /// </summary>
    [Serializable]
    public sealed class TextureRule
    {
        // A height range end at or beyond this is as good as open.
        private const float OpenHeight = 1000f;

        // The same for the curvature range, in meters.
        private const float OpenCurvature = 1000f;

        [SerializeField]
        [Tooltip("Your own name for this rule, shown in the rule list instead of its texture's name. It doesn't affect the painting.")]
        private string customName = string.Empty;

        [SerializeField]
        [Tooltip("Whether this rule takes part in the painting.")]
        private bool enabled = true;

        [SerializeField]
        [Tooltip("The Terrain Layer (material) this rule paints.")]
        private TerrainLayer layer;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much of the rule's coverage is applied. 0 paints nothing; 1 paints it fully.")]
        private float strength = 1f;

        [SerializeField]
        [Tooltip("What Min Height and Max Height are measured from: the bottom of the terrain, or the sea level.")]
        private HeightReference heightReference = HeightReference.Terrain;

        [SerializeField]
        [Tooltip("Lowest height (meters, from the reference) the rule paints. The default covers everything.")]
        private float minHeight = -1000f;

        [SerializeField]
        [Tooltip("Highest height (meters, from the reference) the rule paints. The default covers everything.")]
        private float maxHeight = 1000f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Meters beyond the height range over which the paint fades out. 0 gives a hard edge.")]
        private float heightBlend = 2f;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("Flattest slope (degrees from flat) the rule paints.")]
        private float minSlope;

        [SerializeField]
        [Range(0f, 90f)]
        [Tooltip("Steepest slope (degrees from flat) the rule paints.")]
        private float maxSlope = 90f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Degrees beyond the slope range over which the paint fades out. 0 gives a hard edge.")]
        private float slopeBlend = 5f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much noise breaks up the rule into patches. 0 paints it evenly; 1 leaves gaps wherever the noise is low.")]
        private float noiseAmount;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("Size of the noise patches, in meters.")]
        private float noiseScale = 20f;

        [SerializeField]
        [Tooltip("Lowest curvature (meters) the rule paints. Curvature is how far the ground at a point lies above (positive: ridges, peaks, rims) or below (negative: hollows, crater floors, gullies) " +
                 "the average of the ground around it, at Curvature Radius. The default covers everything.")]
        private float minCurvature = -OpenCurvature;

        [SerializeField]
        [Tooltip("Highest curvature (meters) the rule paints. The default covers everything.")]
        private float maxCurvature = OpenCurvature;

        [SerializeField]
        [Min(0.5f)]
        [Tooltip("How far around each point the ground is compared, in meters. Small values pick out small hollows and ridges; large values only the broad ones.")]
        private float curvatureRadius = 4f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Meters of curvature beyond the range over which the paint fades out. 0 gives a hard edge.")]
        private float curvatureBlend = 0.5f;

        [SerializeField]
        [Tooltip("Paint only near rivers: within River Distance of a river made by a Rivers layer in the Terrain Profile (wet sand, mud, reeds' ground). It uses the rivers of the last Generate Terrain, so generate the terrain first; with no rivers, the rule paints nothing.")]
        private bool nearRivers;

        [SerializeField]
        [Min(0f)]
        [Tooltip("How far from a river's centre line the rule paints, in meters.")]
        private float riverDistance = 30f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Meters beyond River Distance over which the paint fades out. 0 gives a hard edge.")]
        private float riverBlend = 15f;

        /// <summary>Whether the rule takes part in the painting. On by default.</summary>
        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }

        /// <summary>
        /// Your own name for the rule, to tell similar rules apart; empty by default. Never null. It doesn't affect the
        /// painting.
        /// </summary>
        public string CustomName
        {
            get => customName ?? string.Empty;
            set => customName = value ?? string.Empty;
        }

        /// <summary>
        /// Where the rule paints, in a few characters (for example "1-4 m, 0-48°", "above 6 m" or "everywhere"), plus
        /// its strength when under 100%. Shown on its row in the Inspector's rule list. Noise and rivers aren't part of it.
        /// </summary>
        public string SettingsSummary
        {
            get
            {
                var parts = new List<string>();
                var height = HeightSummary();
                if (height != null)
                    parts.Add(height);

                var lowSlope = Mathf.Min(minSlope, maxSlope);
                var highSlope = Mathf.Max(minSlope, maxSlope);
                if (lowSlope > 0f || highSlope < 90f)
                    parts.Add($"{Short(lowSlope)}-{Short(highSlope)}\u00B0");

                var curvature = CurvatureSummary();
                if (curvature != null)
                    parts.Add(curvature);

                if (parts.Count == 0)
                    parts.Add("everywhere");
                if (strength < 1f)
                    parts.Add($"{Mathf.RoundToInt(strength * 100f)}%");
                return string.Join(", ", parts);
            }
        }

        // The height range in words, or null when it is open at both ends (the defaults, -1000 and 1000, count as open).
        private string HeightSummary()
        {
            var low = Mathf.Min(minHeight, maxHeight);
            var high = Mathf.Max(minHeight, maxHeight);
            var openBelow = low <= -OpenHeight;
            var openAbove = high >= OpenHeight;
            if (openBelow && openAbove)
                return null;

            // "1-4 m" reads well; with negative numbers a dash would not.
            var range = openBelow ? $"below {Short(high)} m"
                : openAbove ? $"above {Short(low)} m"
                : low < 0f || high < 0f ? $"{Short(low)} to {Short(high)} m"
                : $"{Short(low)}-{Short(high)} m";
            return heightReference == HeightReference.SeaLevel ? "sea: " + range : range;
        }

        // The curvature range in words, or null when it is open at both ends.
        private string CurvatureSummary()
        {
            if (!UsesCurvature)
                return null;

            var low = Mathf.Min(minCurvature, maxCurvature);
            var high = Mathf.Max(minCurvature, maxCurvature);
            if (low <= -OpenCurvature)
                return $"curvature below {Short(high)} m";
            if (high >= OpenCurvature)
                return $"curvature above {Short(low)} m";
            return $"curvature {Short(low)} to {Short(high)} m";
        }

        private static string Short(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>The Terrain Layer this rule paints. A rule without one is skipped.</summary>
        public TerrainLayer Layer
        {
            get => layer;
            set => layer = value;
        }

        /// <summary>How much of the coverage is applied, 0-1.</summary>
        public float Strength
        {
            get => strength;
            set => strength = Mathf.Clamp01(value);
        }

        /// <summary>What the height range is measured from: the bottom of the terrain, or the sea level.</summary>
        public HeightReference HeightReference
        {
            get => heightReference;
            set => heightReference = value;
        }

        /// <summary>Lowest painted height in meters from <see cref="HeightReference"/>. Min and max work in either order.</summary>
        public float MinHeight
        {
            get => minHeight;
            set => minHeight = value;
        }

        /// <summary>Highest painted height in meters from <see cref="HeightReference"/>.</summary>
        public float MaxHeight
        {
            get => maxHeight;
            set => maxHeight = value;
        }

        /// <summary>Meters outside the height range over which the paint fades out (0 = hard edge).</summary>
        public float HeightBlend
        {
            get => heightBlend;
            set => heightBlend = Mathf.Max(0f, value);
        }

        /// <summary>Flattest painted slope, in degrees from flat (0-90).</summary>
        public float MinSlope
        {
            get => minSlope;
            set => minSlope = Mathf.Clamp(value, 0f, 90f);
        }

        /// <summary>Steepest painted slope, in degrees from flat (0-90).</summary>
        public float MaxSlope
        {
            get => maxSlope;
            set => maxSlope = Mathf.Clamp(value, 0f, 90f);
        }

        /// <summary>Degrees outside the slope range over which the paint fades out (0 = hard edge).</summary>
        public float SlopeBlend
        {
            get => slopeBlend;
            set => slopeBlend = Mathf.Max(0f, value);
        }

        /// <summary>How much noise breaks up the rule into patches, 0-1 (0 = none).</summary>
        public float NoiseAmount
        {
            get => noiseAmount;
            set => noiseAmount = Mathf.Clamp01(value);
        }

        /// <summary>Size of the noise patches in meters.</summary>
        public float NoiseScale
        {
            get => noiseScale;
            set => noiseScale = Mathf.Max(0.1f, value);
        }

        /// <summary>Lowest curvature in meters the rule paints (ground below the average of its surroundings is negative).
        /// The default, -1000, covers everything.</summary>
        public float MinCurvature
        {
            get => minCurvature;
            set => minCurvature = value;
        }

        /// <summary>Highest curvature in meters the rule paints. The default, 1000, covers everything.</summary>
        public float MaxCurvature
        {
            get => maxCurvature;
            set => maxCurvature = value;
        }

        /// <summary>How far around each point the ground is compared, in meters (at least 0.5).</summary>
        public float CurvatureRadius
        {
            get => curvatureRadius;
            set => curvatureRadius = Mathf.Max(0.5f, value);
        }

        /// <summary>Meters of curvature beyond the range over which the paint fades out. 0 gives a hard edge.</summary>
        public float CurvatureBlend
        {
            get => curvatureBlend;
            set => curvatureBlend = Mathf.Max(0f, value);
        }

        // Whether the rule looks at curvature at all: with the range open at both ends it doesn't, and costs nothing.
        internal bool UsesCurvature => Mathf.Min(minCurvature, maxCurvature) > -OpenCurvature || Mathf.Max(minCurvature, maxCurvature) < OpenCurvature;

        /// <summary>How much of the rule's paint a point of the given curvature gets, from 0 to 1.</summary>
        /// <param name="curvature">Meters the ground at the point lies above the average of the ground around it, at <see cref="CurvatureRadius"/>.</param>
        /// <returns>1 inside the curvature range, fading to 0 over <see cref="CurvatureBlend"/> outside it; always 1 when the range is open.</returns>
        public float CurvatureCoverage(float curvature)
        {
            return UsesCurvature ? Band(curvature, minCurvature, maxCurvature, curvatureBlend) : 1f;
        }

        /// <summary>Whether the rule paints only near rivers.</summary>
        public bool NearRivers
        {
            get => nearRivers;
            set => nearRivers = value;
        }

        /// <summary>How far from a river the rule paints, in meters.</summary>
        public float RiverDistance
        {
            get => riverDistance;
            set => riverDistance = Mathf.Max(0f, value);
        }

        /// <summary>Meters beyond <see cref="RiverDistance"/> over which the paint fades out (0 = hard edge).</summary>
        public float RiverBlend
        {
            get => riverBlend;
            set => riverBlend = Mathf.Max(0f, value);
        }

        /// <summary>
        /// How much of the rule applies at <paramref name="distance"/> meters from the nearest river, 0-1: 1 within
        /// <see cref="RiverDistance"/>, fading to 0 over <see cref="RiverBlend"/>. Always 1 when <see cref="NearRivers"/> is off.
        /// </summary>
        /// <param name="distance">Meters from the nearest river.</param>
        /// <returns>The coverage, from 0 to 1.</returns>
        public float RiverCoverage(float distance)
        {
            return nearRivers ? Band(distance, 0f, riverDistance, riverBlend) : 1f;
        }

        /// <summary>The painted texture's name, shown in the Inspector's rule list when the rule has no <see cref="CustomName"/>.</summary>
        public string DisplayName => layer != null ? layer.name : "(no layer)";

        /// <summary>A copy of this rule with the same settings (the layer asset is shared).</summary>
        /// <returns>The copy.</returns>
        public TextureRule Clone() => (TextureRule)MemberwiseClone();

        /// <summary>
        /// How much of the rule applies at a place, 0-1, from height and slope alone (noise and strength are applied by
        /// <see cref="TerrainTexturing"/>). 1 inside both ranges, fading to 0 over the blend distance outside them.
        /// </summary>
        /// <param name="heightFromReference">Height in meters above the rule's <see cref="HeightReference"/>.</param>
        /// <param name="slope">Slope in degrees from flat.</param>
        /// <returns>The coverage, from 0 to 1.</returns>
        public float Coverage(float heightFromReference, float slope)
        {
            return Band(heightFromReference, minHeight, maxHeight, heightBlend) * Band(slope, minSlope, maxSlope, slopeBlend);
        }

        // 1 inside [min, max] (either order), smoothly down to 0 over `blend` outside it.
        private static float Band(float value, float min, float max, float blend)
        {
            var low = Mathf.Min(min, max);
            var high = Mathf.Max(min, max);
            var outside = value < low ? low - value : value > high ? value - high : 0f;
            if (outside <= 0f)
                return 1f;
            if (blend <= 0f)
                return 0f;
            return 1f - Mathf.SmoothStep(0f, 1f, outside / blend);
        }
    }
}
