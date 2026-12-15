using System;
using System.Collections.Generic;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// A bowl dug into a peak: where its rim crests, how deep its floor lies, and where the layer put it. Read them from
    /// <see cref="CraterLayer.LastCraters"/> to place a lava pool, a lake or smoke inside.
    /// </summary>
    public readonly struct Crater
    {
        /// <summary>Creates a crater.</summary>
        /// <param name="center">Where the crater is, in meters from the center of the terrain (x, z).</param>
        /// <param name="radius">Distance in meters from the center to the crest of the rim.</param>
        /// <param name="floorHeight">Height of the floor, from 0 to 1 of the terrain's height.</param>
        /// <param name="crestHeight">Height of the rim's crest, from 0 to 1 of the terrain's height.</param>
        public Crater(Vector2 center, float radius, float floorHeight, float crestHeight)
        {
            Center = center;
            Radius = radius;
            FloorHeight = floorHeight;
            CrestHeight = crestHeight;
        }

        /// <summary>Where the crater is, in meters from the center of the terrain (x, z).</summary>
        public Vector2 Center { get; }

        /// <summary>Distance in meters from the center to the crest of the rim.</summary>
        public float Radius { get; }

        /// <summary>Height of the floor, from 0 to 1 of the terrain's height.</summary>
        public float FloorHeight { get; }

        /// <summary>Height of the rim's crest, from 0 to 1 of the terrain's height.</summary>
        public float CrestHeight { get; }

        /// <summary>The middle of the crater's floor in the scene.</summary>
        /// <param name="terrain">The terrain that was generated.</param>
        /// <returns>A world position on the floor, at the height the layer gave it.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="terrain"/> is null.</exception>
        public Vector3 WorldCenter(Terrain terrain)
        {
            if (terrain == null)
                throw new ArgumentNullException(nameof(terrain));

            var size = terrain.terrainData.size;
            return terrain.transform.position + new Vector3(Center.x + size.x * 0.5f, FloorHeight * size.y, Center.y + size.z * 0.5f);
        }
    }

    /// <summary>
    /// Digs a rimmed bowl into the highest points of the ground: the crater of a volcano, a caldera, a hollow hilltop. It
    /// looks for the tallest peaks above <see cref="MinHeight"/> that are at least <see cref="MinSeparation"/> apart, and
    /// after a generation <see cref="LastCraters"/> lists where it dug.
    /// </summary>
    [Serializable]
    public sealed class CraterLayer : HeightLayer
    {
        // Points around the rim that tell how high the ground is where the crater's rim will be.
        private const int RimSamples = 16;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Lowest peak that gets a crater, as a fraction of the terrain's height. Lower peaks are left alone.")]
        private float minHeight = 0.6f;

        [SerializeField]
        [Min(1)]
        [Tooltip("Most craters to dig. The tallest peaks get them first.")]
        private int count = 8;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Least distance in meters between two craters' peaks. It is raised to what two craters of the biggest size, rims included, need to stay apart.")]
        private float minSeparation = 40f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Chance that a peak gets its crater. 1 digs every one; lower leaves some peaks whole. The seed decides which.")]
        private float chance = 1f;

        [SerializeField]
        [Min(1f)]
        [Tooltip("Smallest radius in meters, from the center to the crest of the rim.")]
        private float minRadius = 6f;

        [SerializeField]
        [Min(1f)]
        [Tooltip("Largest radius in meters, from the center to the crest of the rim. Each crater gets a random radius between the two.")]
        private float maxRadius = 10f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How far the floor lies below the rim's crest, as a fraction of the terrain's height. A floor below the sea level makes a crater lake.")]
        private float depth = 0.08f;

        [SerializeField]
        [Range(0f, 0.9f)]
        [Tooltip("The flat part of the floor, as a fraction of the radius. 0 gives a V-shaped bowl; higher values give a wide floor with steeper walls.")]
        private float floorSize = 0.4f;

        [SerializeField]
        [Range(0f, 0.5f)]
        [Tooltip("How much the rim stands above the ground around it, as a fraction of the terrain's height.")]
        private float rimHeight = 0.02f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Width in meters of the slope from the rim's crest down to the ground outside. 0 gives a sharp edge.")]
        private float rimWidth = 3f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much noise roughens the floor, as a fraction of the depth. 0 gives a smooth floor.")]
        private float floorNoise = 0.15f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much noise bends the rim out of a perfect circle, as a fraction of the radius. 0 gives round craters.")]
        private float irregularity = 0.25f;

        [NonSerialized]
        private List<Crater> lastCraters = new List<Crater>();

        /// <summary>Lowest peak that gets a crater, from 0 to 1 of the terrain's height.</summary>
        public float MinHeight
        {
            get => minHeight;
            set => minHeight = Mathf.Clamp01(value);
        }

        /// <summary>Most craters to dig (at least 1). The tallest peaks get them first.</summary>
        public int Count
        {
            get => count;
            set => count = Mathf.Max(1, value);
        }

        /// <summary>Least distance in meters between two craters' peaks.</summary>
        public float MinSeparation
        {
            get => minSeparation;
            set => minSeparation = Mathf.Max(0f, value);
        }

        /// <summary>Chance, from 0 to 1, that a peak gets its crater.</summary>
        public float Chance
        {
            get => chance;
            set => chance = Mathf.Clamp01(value);
        }

        /// <summary>Smallest radius in meters (at least 1). The ranges work in either order.</summary>
        public float MinRadius
        {
            get => minRadius;
            set => minRadius = Mathf.Max(1f, value);
        }

        /// <summary>Largest radius in meters (at least 1).</summary>
        public float MaxRadius
        {
            get => maxRadius;
            set => maxRadius = Mathf.Max(1f, value);
        }

        /// <summary>How far the floor lies below the rim's crest, from 0 to 1 of the terrain's height.</summary>
        public float Depth
        {
            get => depth;
            set => depth = Mathf.Clamp01(value);
        }

        /// <summary>The flat part of the floor, from 0 to 0.9 of the radius.</summary>
        public float FloorSize
        {
            get => floorSize;
            set => floorSize = Mathf.Clamp(value, 0f, 0.9f);
        }

        /// <summary>How much the rim stands above the ground around it, from 0 to 0.5 of the terrain's height.</summary>
        public float RimHeight
        {
            get => rimHeight;
            set => rimHeight = Mathf.Clamp(value, 0f, 0.5f);
        }

        /// <summary>Width in meters of the slope from the crest down to the ground outside.</summary>
        public float RimWidth
        {
            get => rimWidth;
            set => rimWidth = Mathf.Max(0f, value);
        }

        /// <summary>How much noise roughens the floor, from 0 to 1 of the depth.</summary>
        public float FloorNoise
        {
            get => floorNoise;
            set => floorNoise = Mathf.Clamp01(value);
        }

        /// <summary>How much noise bends the rim out of a circle, from 0 to 1 of the radius.</summary>
        public float Irregularity
        {
            get => irregularity;
            set => irregularity = Mathf.Clamp01(value);
        }

        /// <inheritdoc/>
        public override string DisplayName => "Crater";

        /// <inheritdoc/>
        public override string SettingsSummary => $"up to {count}, {Short(Mathf.Min(minRadius, maxRadius))}-{Short(Mathf.Max(minRadius, maxRadius))} m";

        /// <inheritdoc/>
        public override string Summary => "bowls in the peaks";

        /// <inheritdoc/>
        public override string Description =>
            "Digs a rimmed crater into the highest peaks: a volcano's mouth, a caldera, a hollow hilltop. Only peaks above Min Height get one, " +
            "the tallest first, and never closer together than Min Separation. Put it after the layers that make the peaks (the masks and any shelf), and before a Terrace or Rivers layer. " +
            "After generating, the layer lists the craters it dug so a lava pool, a lake or smoke can be placed in them.";

        /// <inheritdoc/>
        public override string GetWarning(IReadOnlyList<HeightLayer> stack, int index)
        {
            var warning = base.GetWarning(stack, index);
            if (warning != null || !Enabled || HasGroundAbove(stack, index))
                return warning;

            return "There are no peaks to dig: no enabled layer above this one adds height, and the terrain starts flat at 0.";
        }

        /// <summary>
        /// The craters of the last <see cref="Apply"/> (empty before the first one). Use them to place things in the craters.
        /// This is not saved: it describes the last generation that ran in this session.
        /// </summary>
        public IReadOnlyList<Crater> LastCraters => lastCraters;

        /// <inheritdoc/>
        public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
        {
            var craters = new List<Crater>();
            lastCraters = craters;

            var rows = heights.GetLength(0);
            var columns = heights.GetLength(1);
            var cellX = context.Size.x / (columns - 1f);
            var cellZ = context.Size.z / (rows - 1f);
            var smallest = Mathf.Min(minRadius, maxRadius);
            var largest = Mathf.Max(minRadius, maxRadius);
            var terrainHeight = Mathf.Max(context.Size.y, 1e-3f);
            // Two craters of the biggest size, rims included, must not touch.
            var separation = Mathf.Max(minSeparation, 2f * (largest + rimWidth));
            var noise = new GradientNoise(random);

            // The peaks come from the ground as it is now, before any crater changes it.
            var original = (float[,])heights.Clone();
            // A layer limited to an area only digs peaks the area covers (the generator blends the rest back, but the craters it lists must be real).
            bool[,] inside = null;
            if (AreaOfEffect.Limit)
            {
                inside = new bool[rows, columns];
                for (var y = 0; y < rows; y++)
                for (var x = 0; x < columns; x++)
                    inside[y, x] = AreaOfEffect.Weight(new Vector2(x * cellX - context.Size.x * 0.5f, y * cellZ - context.Size.z * 0.5f)) >= 0.5f;
            }

            var peaks = new List<Vector2Int>();
            for (var i = 0; i < count; i++)
            {
                var best = new Vector2Int(-1, -1);
                var bestHeight = minHeight;
                for (var y = 0; y < rows; y++)
                for (var x = 0; x < columns; x++)
                {
                    var h = original[y, x];
                    if (h < bestHeight || (best.x >= 0 && h <= bestHeight))
                        continue;

                    if (inside != null && !inside[y, x])
                        continue;

                    if (TooClose(peaks, x, y, cellX, cellZ, separation))
                        continue;

                    best = new Vector2Int(x, y);
                    bestHeight = h;
                }

                if (best.x < 0)
                    break;

                peaks.Add(best);
            }

            // Every peak draws its numbers, dug or not, so the chance doesn't move the other craters' sizes.
            foreach (var peak in peaks)
            {
                var radius = random.Range(smallest, largest);
                var dig = random.Range(0f, 1f) < chance;
                if (!dig)
                    continue;

                craters.Add(Dig(heights, original, context, noise, peak, radius, cellX, cellZ, terrainHeight));
            }
        }

        private static bool TooClose(List<Vector2Int> peaks, int x, int y, float cellX, float cellZ, float separation)
        {
            foreach (var other in peaks)
            {
                var dx = (x - other.x) * cellX;
                var dz = (y - other.y) * cellZ;
                if (dx * dx + dz * dz < separation * separation)
                    return true;
            }

            return false;
        }

        private Crater Dig(float[,] heights, float[,] original, HeightContext context, GradientNoise noise, Vector2Int peak, float radius,
            float cellX, float cellZ, float terrainHeight)
        {
            var rows = heights.GetLength(0);
            var columns = heights.GetLength(1);
            var center = context.OffsetFromCenter(peak.x, peak.y);

            // The rim's crest sits at the height the ground has around the peak at that distance, so the bowl joins the
            // flank without a step, however tall the peak above it is.
            var ring = 0f;
            for (var i = 0; i < RimSamples; i++)
            {
                var angle = i * Mathf.PI * 2f / RimSamples;
                var x = Mathf.Clamp(Mathf.RoundToInt(peak.x + Mathf.Cos(angle) * radius / cellX), 0, columns - 1);
                var y = Mathf.Clamp(Mathf.RoundToInt(peak.y + Mathf.Sin(angle) * radius / cellZ), 0, rows - 1);
                ring += original[y, x];
            }

            var ground = ring / RimSamples;
            var crest = Mathf.Clamp01(ground + rimHeight);
            var floor = Mathf.Clamp01(ground - depth);
            var reach = radius * (1f + irregularity * 0.5f) + rimWidth;
            var spanX = Mathf.CeilToInt(reach / cellX);
            var spanY = Mathf.CeilToInt(reach / cellZ);
            var strength = Strength;

            for (var y = Mathf.Max(0, peak.y - spanY); y <= Mathf.Min(rows - 1, peak.y + spanY); y++)
            for (var x = Mathf.Max(0, peak.x - spanX); x <= Mathf.Min(columns - 1, peak.x + spanX); x++)
            {
                var dx = (x - peak.x) * cellX;
                var dz = (y - peak.y) * cellZ;
                var distance = Mathf.Sqrt(dx * dx + dz * dz);
                // The rim bends with the noise: the same wobble on the way in and out, so it stays one smooth wall.
                if (irregularity > 0f)
                    distance += (noise.Sample(context.WorldX(x) / (radius * 2f), context.WorldZ(y) / (radius * 2f)) - 0.5f) * irregularity * radius;

                var here = original[y, x];
                float target;
                if (distance >= radius)
                {
                    var fade = rimWidth > 0f ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius, radius + rimWidth, distance)) : 0f;
                    target = here + rimHeight * fade;
                }
                else
                {
                    var wall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(floorSize * radius, radius, distance));
                    var rough = floorNoise > 0f
                        ? (noise.Sample(context.WorldX(x) / (radius * 0.4f) + 31f, context.WorldZ(y) / (radius * 0.4f) + 17f) - 0.5f) * floorNoise * depth * (1f - wall)
                        : 0f;
                    var bowl = Mathf.Lerp(floor + rough, crest, wall);
                    // Never above the ground it was cut from, plus the rim.
                    target = Mathf.Min(here + rimHeight, bowl);
                }

                heights[y, x] = Mathf.Clamp01(Mathf.Lerp(heights[y, x], target, strength));
            }

            return new Crater(center, radius, floor, crest);
        }
    }
}
