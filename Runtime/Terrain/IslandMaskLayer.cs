using System;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Terrains.Jobs;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>Shape of the land an <see cref="IslandMaskLayer"/> keeps.</summary>
    public enum IslandShape
    {
        /// <summary>A round island in the middle of the terrain.</summary>
        Circle,

        /// <summary>Land that reaches toward the terrain's edges and corners, fading out only at the borders.</summary>
        Square,
    }

    /// <summary>How the land of an <see cref="IslandMaskLayer"/> or <see cref="ArchipelagoMaskLayer"/> rises from the sea.</summary>
    public enum IslandProfile
    {
        /// <summary>The ground keeps the shape the layers above gave it, and slopes down to the sea over the Falloff.</summary>
        Dome,

        /// <summary>One slope from the coast up to the peak, as steep or as curved as the Cone Curve says: a volcano, a hill, a spire.</summary>
        Cone,
    }

    /// <summary>
    /// Fades the terrain down to its <see cref="BaseHeight"/> toward its edges, leaving an island (or a plateau). The shape is
    /// measured in terrain coordinates, so it fits any terrain size.
    /// </summary>
    [Serializable]
    public sealed class IslandMaskLayer : HeightLayer
    {
        [SerializeField]
        [Tooltip("Shape of the land: Circle for an island, Square to keep the corners.")]
        private IslandShape shape = IslandShape.Circle;

        [SerializeField]
        [Tooltip("How the land rises from the sea. Dome keeps the ground as the layers above made it and slopes down at the coast (see Falloff); " +
                 "Cone makes the whole island one slope from the coast up to the middle, so the Cone Curve and the ground's roughness decide its look.")]
        private IslandProfile profile = IslandProfile.Dome;

        [SerializeField]
        [Range(0.3f, 4f)]
        [Tooltip("The cone's flank. 1 is a straight slope; above 1 the flanks are gentle low down and steepen toward the top, like a volcano; below 1 they are steep at the coast and flatten out, like a shield. " +
                 "Only matters for the Cone profile. The sea hides the lowest part of the slope, so the visible island is smaller than the Radius.")]
        private float coneCurve = 1.5f;

        [SerializeField]
        [Range(0.05f, 1f)]
        [Tooltip("Where the coast ends, as a fraction of the distance from the center to the terrain's edge.")]
        private float radius = 0.8f;

        [SerializeField]
        [Range(0.01f, 1f)]
        [Tooltip("Width of the slope from the land down to the sea, as a fraction of the half-size of the terrain. The Cone profile ignores it: its slope covers the whole radius.")]
        private float falloff = 0.3f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Height of everything outside the island (the ground around it), as a fraction of the terrain's height. " +
                 "It is separate from the profile's Sea Level, which only sets the water line and never moves the terrain: the water around the island is as deep as Sea Level minus Base Height, " +
                 "so keep the Base Height below the Sea Level if you want water around the island.")]
        private float baseHeight = 0f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much noise bends the coastline. 0 gives a perfect shape.")]
        private float coastNoise = 0.2f;

        [SerializeField]
        [Min(1f)]
        [Tooltip("Size in meters of the coastline's bays and capes. Small values give many small, jagged bends; large values give long, gentle ones. " +
                 "Only matters when Coast Noise is above 0.")]
        private float coastScale = 150f;

        /// <summary>Circle for a round island, Square to keep the corners.</summary>
        public IslandShape Shape
        {
            get => shape;
            set => shape = value;
        }

        /// <summary>How the land rises from the sea: <see cref="IslandProfile.Dome"/> (the default) or <see cref="IslandProfile.Cone"/>.</summary>
        public IslandProfile Profile
        {
            get => profile;
            set => profile = value;
        }

        /// <summary>The Cone profile's flank, from 0.3 to 4: 1 is straight, above 1 steepens toward the top, below 1 flattens out.</summary>
        public float ConeCurve
        {
            get => coneCurve;
            set => coneCurve = Mathf.Clamp(value, 0.3f, 4f);
        }

        /// <summary>Where the coast ends, as a fraction of the distance from the center to the terrain's edge
        /// (0.05-1).</summary>
        public float Radius
        {
            get => radius;
            set => radius = Mathf.Clamp(value, 0.05f, 1f);
        }

        /// <summary>Width of the slope down to the sea, as a fraction of the half-size of the terrain
        /// (0.01-1).</summary>
        public float Falloff
        {
            get => falloff;
            set => falloff = Mathf.Clamp(value, 0.01f, 1f);
        }

        /// <summary>Height of the ground outside the island, from 0 to 1 of the terrain's height.</summary>
        public float BaseHeight
        {
            get => baseHeight;
            set => baseHeight = Mathf.Clamp01(value);
        }

        /// <summary>How much noise bends the coastline (0-1).</summary>
        public float CoastNoise
        {
            get => coastNoise;
            set => coastNoise = Mathf.Clamp01(value);
        }

        /// <summary>Size in meters of the coastline's bays and capes (at least 1).</summary>
        public float CoastScale
        {
            get => coastScale;
            set => coastScale = Mathf.Max(1f, value);
        }

        /// <inheritdoc/>
        public override string DisplayName => "Island Mask";

        /// <inheritdoc/>
        public override string SettingsSummary => profile == IslandProfile.Cone ? $"{shape} cone {Short(radius)}" : $"{shape} {Short(radius)}";

        /// <inheritdoc/>
        public override string Summary => "one island";

        /// <inheritdoc/>
        public override string Description =>
            "Turns the terrain into a single island: everything outside a round (or square) shape sinks down to the Base Height, so the coast is where the shape ends. " +
            "Put it after the layers that make the ground: it only cuts ground away, so it needs land to shape. Use the Archipelago Mask instead for several islands. " +
            "The Cone profile turns the island into one slope up to its middle, for a volcano or a hill. " +
            "Limited to an area (Area of Effect, not inverted), the island is centered on the area and fits it: Radius and Falloff become fractions of the area's own size, and the rest of the terrain is left alone.";

        /// <inheritdoc/>
        public override string GetWarning(IReadOnlyList<HeightLayer> stack, int index)
        {
            var warning = base.GetWarning(stack, index);
            if (warning != null || !Enabled || !AreaOfEffect.Limit || HasGroundAbove(stack, index))
                return warning;

            return "There is no land to shape inside this layer's area: no enabled layer above adds height there, so the island would be flat ground at the base height. " +
                   "Add a Noise or Ridged Noise layer above it that covers the area (or limit that layer to the same area).";
        }

        // Limited to the inside of an area, the island is centered on it and fits its size, instead of being centered on the terrain.
        private bool FitsToArea(out Vector2 center, out Vector2 extent)
        {
            center = default;
            extent = default;
            if (!AreaOfEffect.LimitsToInside)
                return false;

            var area = AreaOfEffect.Area;
            center = area.Center;
            extent = area.Shape == Areas.AreaShape.Circle ? new Vector2(area.Radius, area.Radius) : area.Size * 0.5f;
            return extent.x > 0f && extent.y > 0f;
        }

        internal override bool TryApplyBurst(NativeArray<float> heights, HeightContext context, SeededRandom random)
        {
            var fits = FitsToArea(out var areaCenter, out var areaExtent);
            var table = NoiseTable.Create(new GradientNoise(random), Allocator.TempJob);
            try
            {
                new IslandMaskJob
                {
                    Heights = heights,
                    Noise = table,
                    Resolution = context.Resolution,
                    SizeX = context.Size.x,
                    SizeZ = context.Size.z,
                    Square = shape == IslandShape.Square,
                    Radius = radius,
                    Falloff = falloff,
                    Cone = profile == IslandProfile.Cone,
                    ConeCurve = coneCurve,
                    BaseHeight = baseHeight,
                    CoastNoise = coastNoise,
                    InverseScale = 1f / coastScale,
                    Strength = Strength,
                    FitToArea = fits,
                    AreaCenter = new Unity.Mathematics.float2(areaCenter.x, areaCenter.y),
                    AreaExtent = new Unity.Mathematics.float2(areaExtent.x, areaExtent.y),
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
            var inverseScale = 1f / coastScale;
            var strength = Strength;
            // Where everything outside the island fades to. It's the layer's own height, not derived from the sea level.
            var baseHeight = this.baseHeight;
            var rows = heights.GetLength(0);
            var columns = heights.GetLength(1);
            var fits = FitsToArea(out var areaCenter, out var areaExtent);

            for (var y = 0; y < rows; y++)
            {
                // -1 to 1 across the terrain, so 1 is the edge (or, limited to an area, across the area).
                var ny = fits ? (context.OffsetFromCenter(0, y).y - areaCenter.y) / areaExtent.y : context.Normalized(y) * 2f - 1f;
                for (var x = 0; x < columns; x++)
                {
                    var nx = fits ? (context.OffsetFromCenter(x, 0).x - areaCenter.x) / areaExtent.x : context.Normalized(x) * 2f - 1f;
                    var distance = shape == IslandShape.Circle
                        ? Mathf.Sqrt(nx * nx + ny * ny)
                        : Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));

                    if (coastNoise > 0f)
                        distance += (noise.Sample(context.WorldX(x) * inverseScale, context.WorldZ(y) * inverseScale) - 0.5f) * coastNoise;

                    var land = profile == IslandProfile.Cone
                        ? Mathf.Pow(Mathf.Clamp01(1f - distance / radius), coneCurve)
                        : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius - falloff, radius, distance));
                    land = Mathf.Lerp(1f, land, strength);

                    var h = heights[y, x];
                    heights[y, x] = Mathf.Lerp(Mathf.Min(baseHeight, h), h, land);
                }
            }
        }
    }
}
