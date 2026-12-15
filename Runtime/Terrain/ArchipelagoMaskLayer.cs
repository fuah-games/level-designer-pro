using System;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Terrains.Jobs;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// One island of an <see cref="ArchipelagoMaskLayer"/>, in terrain coordinates: the terrain spans -1 to 1 on each axis,
    /// so (0, 0) is its centre and 1 is its edge.
    /// </summary>
    public readonly struct Island
    {
        /// <summary>Creates an island description.</summary>
        /// <param name="center">Center, from -1 to 1 across the terrain.</param>
        /// <param name="radius">Radius as a fraction of the distance from the terrain's center to its edge.</param>
        /// <param name="peak">Highest point, from 0 to 1 of the terrain's height.</param>
        public Island(Vector2 center, float radius, float peak)
        {
            Center = center;
            Radius = radius;
            Peak = peak;
        }

        /// <summary>Center of the island, from -1 to 1 across the terrain (X, then Z).</summary>
        public Vector2 Center { get; }

        /// <summary>Where the coast ends, as a fraction of the distance from the terrain's center to its edge.</summary>
        public float Radius { get; }

        /// <summary>Height of the island's highest point, as a fraction (0-1) of the terrain's height.</summary>
        public float Peak { get; }

        /// <summary>World position of the island's center, at the terrain's origin height.</summary>
        /// <param name="terrain">The terrain the island was generated on.</param>
        /// <returns>The position in world space.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="terrain"/> is null.</exception>
        public Vector3 WorldCenter(Terrain terrain)
        {
            if (terrain == null)
                throw new ArgumentNullException(nameof(terrain));

            var size = terrain.terrainData.size;
            return terrain.transform.position + new Vector3((Center.x * 0.5f + 0.5f) * size.x, 0f, (Center.y * 0.5f + 0.5f) * size.z);
        }

        /// <summary>World radius of the island in meters, along X.</summary>
        /// <param name="terrain">The terrain the island was generated on.</param>
        /// <returns>The radius in meters.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="terrain"/> is null.</exception>
        public float WorldRadius(Terrain terrain)
        {
            if (terrain == null)
                throw new ArgumentNullException(nameof(terrain));

            return Radius * 0.5f * terrain.terrainData.size.x;
        }
    }

    /// <summary>
    /// Leaves several separate islands: <see cref="Count"/> round islands of different sizes that don't touch, and sea
    /// everywhere else. Like <see cref="IslandMaskLayer"/>, but for a level made of many islands. Positions and sizes
    /// come from the seed; after a generation, <see cref="LastIslands"/> lists where they ended up.
    /// </summary>
    [Serializable]
    public sealed class ArchipelagoMaskLayer : HeightLayer
    {
        // Tries per island before giving up on fitting more.
        private const int AttemptsPerIsland = 60;

        [SerializeField]
        [Min(1)]
        [Tooltip("How many islands to place. Fewer are placed if they don't fit with these sizes and spacing.")]
        private int count = 4;

        [SerializeField]
        [Range(0.02f, 1f)]
        [Tooltip("Smallest island radius, as a fraction of the distance from the terrain's center to its edge.")]
        private float minRadius = 0.15f;

        [SerializeField]
        [Range(0.02f, 1f)]
        [Tooltip("Largest island radius, as a fraction of the distance from the terrain's center to its edge.")]
        private float maxRadius = 0.3f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Minimum sea between the coasts of two islands, as a fraction of the distance from the terrain's center to its edge. " +
                 "It is kept even when Coast Noise bends the coasts toward each other, so islands never merge; a higher Coast Noise needs more room, so fewer islands fit.")]
        private float minSpacing = 0.1f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Lowest peak an island can get, as a fraction of the terrain's height. Keep it above the sea level, or the island stays underwater.")]
        private float minHeight = 0.35f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Highest peak an island can get, as a fraction of the terrain's height. Each island gets a random peak between Min and Max Height; set both equal for islands of the same height.")]
        private float maxHeight = 0.7f;

        [SerializeField]
        [Tooltip("How each island rises from the sea. Dome keeps the ground as the layers above made it and slopes down at the coast (see Falloff); " +
                 "Cone makes each island one slope from its coast up to its middle, so the Cone Curve and the ground's roughness decide its look.")]
        private IslandProfile profile = IslandProfile.Dome;

        [SerializeField]
        [Range(0.3f, 4f)]
        [Tooltip("The cones' flank. 1 is a straight slope; above 1 the flanks are gentle low down and steepen toward the top, like a volcano; below 1 they are steep at the coast and flatten out, like a shield. " +
                 "Only matters for the Cone profile. The sea hides the lowest part of each slope, so the visible island is smaller than its radius.")]
        private float coneCurve = 1.5f;

        [SerializeField]
        [Range(0.01f, 1f)]
        [Tooltip("Width of each island's slope down to the sea, as a fraction of its own radius. The Cone profile ignores it: its slope covers the whole radius.")]
        private float falloff = 0.5f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Height of everything outside the islands (the ground around them), as a fraction of the terrain's height. " +
                 "It is separate from the profile's Sea Level, which only sets the water line and never moves the terrain: the water around the islands is as deep as Sea Level minus Base Height, " +
                 "so keep the Base Height below the Sea Level if you want water around the islands.")]
        private float baseHeight = 0f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much noise bends each island's coastline, as a fraction of its own radius: 1 moves the coast by up to half the radius " +
                 "(so a small island is bent as much as a big one, and never disappears). 0 gives perfect circles.")]
        private float coastNoise = 0.4f;

        [SerializeField]
        [Min(1f)]
        [Tooltip("Size in meters of the coastline's bays and capes. Small values give many small, jagged bends; large values give long, gentle ones. " +
                 "Only matters when Coast Noise is above 0.")]
        private float coastScale = 150f;

        [NonSerialized]
        private List<Island> lastIslands = new List<Island>();

        /// <summary>How each island rises from the sea: <see cref="IslandProfile.Dome"/> (the default) or <see cref="IslandProfile.Cone"/>.</summary>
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

        /// <summary>How many islands to place (at least 1). Fewer are placed if they don't fit.</summary>
        public int Count
        {
            get => count;
            set => count = Mathf.Max(1, value);
        }

        /// <summary>Smallest island radius, as a fraction of the distance from the terrain's center to its edge
        /// (0.02-1).</summary>
        public float MinRadius
        {
            get => minRadius;
            set => minRadius = Mathf.Clamp(value, 0.02f, 1f);
        }

        /// <summary>Largest island radius, as a fraction of the distance from the terrain's center to its edge
        /// (0.02-1).</summary>
        public float MaxRadius
        {
            get => maxRadius;
            set => maxRadius = Mathf.Clamp(value, 0.02f, 1f);
        }

        /// <summary>Least sea between two coasts, as a fraction of the distance from the terrain's center to its edge
        /// (0-1).</summary>
        public float MinSpacing
        {
            get => minSpacing;
            set => minSpacing = Mathf.Clamp01(value);
        }

        /// <summary>Lowest peak an island can get, from 0 to 1 of the terrain's height.</summary>
        public float MinHeight
        {
            get => minHeight;
            set => minHeight = Mathf.Clamp01(value);
        }

        /// <summary>Highest peak an island can get, from 0 to 1 of the terrain's height.</summary>
        public float MaxHeight
        {
            get => maxHeight;
            set => maxHeight = Mathf.Clamp01(value);
        }

        /// <summary>Width of each island's slope, as a fraction of its radius (0.01-1).</summary>
        public float Falloff
        {
            get => falloff;
            set => falloff = Mathf.Clamp(value, 0.01f, 1f);
        }

        /// <summary>Height of the ground outside the islands, from 0 to 1 of the terrain's height.</summary>
        public float BaseHeight
        {
            get => baseHeight;
            set => baseHeight = Mathf.Clamp01(value);
        }

        /// <summary>How much each coast bends, as a fraction of the island's own radius (0-1).</summary>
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
        public override string DisplayName => "Archipelago Mask";

        /// <inheritdoc/>
        public override string SettingsSummary => (count == 1 ? "1 island" : $"{count} islands") + (profile == IslandProfile.Cone ? ", cones" : string.Empty);

        /// <inheritdoc/>
        public override string Summary => "several islands";

        /// <inheritdoc/>
        public override string Description =>
            "Like the Island Mask, but leaves several separate islands of different sizes, each with its own peak height. Positions and sizes follow the seed, and islands never touch. " +
            "Put it after the layers that make the ground: they set the shape of each island, and Min and Max Height set how tall it ends up. " +
            "The Cone profile makes each island one slope up to its peak, for volcanoes and hills.";

        /// <inheritdoc/>
        public override string GetWarning(IReadOnlyList<HeightLayer> stack, int index)
        {
            var warning = base.GetWarning(stack, index);
            if (warning != null || !Enabled || !AreaOfEffect.Limit || HasGroundAbove(stack, index))
                return warning;

            return "There is no land to shape inside this layer's area: no enabled layer above adds height there, so the islands would be flat ground at the base height. " +
                   "Add a Noise or Ridged Noise layer above it that covers the area (or limit that layer to the same area).";
        }

        /// <inheritdoc/>
        public override string Warning
        {
            get
            {
                var lowest = Mathf.Min(minHeight, maxHeight);
                var highest = Mathf.Max(minHeight, maxHeight);
                if (lowest >= baseHeight)
                    return null;

                var which = highest < baseHeight ? "Every island's peak" : $"Min Height ({lowest:0.###})";
                return $"{which} is below the Base Height ({baseHeight:0.###}). Islands that low can't rise above the ground around them: they become dents in it instead of hills. " +
                       "Raise the heights or lower the Base Height.";
            }
        }

        /// <summary>
        /// The islands of the last <see cref="Apply"/> (empty before the first one). Use their centers and radii to place
        /// things per island. This is not saved: it describes the last generation that ran in this session.
        /// </summary>
        public IReadOnlyList<Island> LastIslands => lastIslands;

        /// <summary>
        /// Chooses the islands for the current options from <paramref name="random"/>, without touching any terrain.
        /// Each island is placed at a random spot where it stays on the terrain and keeps <see cref="MinSpacing"/> of sea
        /// from the others, even where <see cref="CoastNoise"/> pushes both coasts toward each other (each coast can move
        /// out by up to <c>CoastNoise / 2</c> of its own radius, which the planner reserves); if an island can't be
        /// placed after several tries, the layer settles for fewer islands.
        /// </summary>
        /// <remarks>
        /// When the layer is limited to an area (<see cref="HeightLayer.AreaOfEffect"/>) and <paramref name="size"/> is given, the islands
        /// are planned inside it: each one lies entirely within the area (or, with Invert, entirely beyond its feather), so none is cut
        /// by the area's edge and the count is spread over the area instead of the whole terrain.
        /// </remarks>
        /// <param name="random">Source of randomness.</param>
        /// <param name="size">The terrain's size in meters, to turn island positions into meters for <paramref name="blockedAreas"/> and for this layer's own area of effect.</param>
        /// <param name="blockedAreas">Blocked areas to keep clear of: an island (with its coast and the area's feather) never overlaps one. Needs <paramref name="size"/>.</param>
        /// <returns>The islands, possibly fewer than <see cref="Count"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
        public List<Island> PlanIslands(SeededRandom random, Vector3 size = default, IReadOnlyList<Areas.BlockedArea> blockedAreas = null)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            var placed = new List<(Vector2 center, float radius)>();
            // The ranges work in either order, like the other min/max options.
            var smallest = Mathf.Min(minRadius, maxRadius);
            var largest = Mathf.Max(minRadius, maxRadius);
            // The most a coast can move out: half the coast noise, as a fraction of the island's radius. The planner keeps
            // islands on the terrain and apart with it, so the edges stay underwater and islands never merge.
            var reachFactor = 1f + coastNoise * 0.5f;
            // The layer's own area of effect is in meters from the terrain's center; island space is -1..1 across the terrain.
            var inArea = AreaOfEffect.Limit && size.x > 0f && size.z > 0f;
            var half = new Vector2(size.x * 0.5f, size.z * 0.5f);

            for (var i = 0; i < count; i++)
            {
                for (var attempt = 0; attempt < AttemptsPerIsland; attempt++)
                {
                    var radius = random.Range(smallest, largest);
                    var reach = 1f - radius * reachFactor;
                    if (reach <= 0f)
                        continue;

                    // Limited to an area, the centers are drawn inside it, so no attempt is wasted outside. Without a limit this is
                    // the original draw, so seeds are unchanged.
                    float lowX = -reach, highX = reach, lowZ = -reach, highZ = reach;
                    if (inArea && AreaOfEffect.LimitsToInside)
                    {
                        AreaOfEffect.ShapeBounds(out var areaMin, out var areaMax);
                        var margin = radius * reachFactor;
                        lowX = Mathf.Max(-reach, areaMin.x / half.x + margin);
                        highX = Mathf.Min(reach, areaMax.x / half.x - margin);
                        lowZ = Mathf.Max(-reach, areaMin.y / half.y + margin);
                        highZ = Mathf.Min(reach, areaMax.y / half.y - margin);
                        // The island is bigger than the area: try another size.
                        if (lowX > highX || lowZ > highZ)
                            continue;
                    }

                    var center = new Vector2(random.Range(lowX, highX), random.Range(lowZ, highZ));
                    // The area tests draw no random numbers, so seeds are unchanged when there are no areas.
                    if (FitsAmong(placed, center, radius, reachFactor)
                        && !HitsBlockedArea(blockedAreas, size, center, radius * reachFactor)
                        && (!inArea || AreaOfEffect.FullyCovers(new Vector2(center.x * half.x, center.y * half.y), radius * reachFactor * half.x)))
                    {
                        placed.Add((center, radius));
                        break;
                    }
                }
            }

            // Peaks are drawn after all islands are placed, so the height range never moves the islands.
            var lowest = Mathf.Min(minHeight, maxHeight);
            var highest = Mathf.Max(minHeight, maxHeight);
            var islands = new List<Island>(placed.Count);
            foreach (var island in placed)
                islands.Add(new Island(island.center, island.radius, random.Range(lowest, highest)));

            return islands;
        }

        // Island space is -1..1 across the terrain; the radius is a fraction of the half size. The island must stay clear of
        // the area and its feather, so the flattening never cuts into it.
        private static bool HitsBlockedArea(IReadOnlyList<Areas.BlockedArea> blockedAreas, Vector3 size, Vector2 center, float reach)
        {
            if (blockedAreas == null)
                return false;

            var offset = new Vector2(center.x * size.x * 0.5f, center.y * size.z * 0.5f);
            var reachMeters = reach * size.x * 0.5f;
            foreach (var blocked in blockedAreas)
            {
                if (blocked != null && blocked.Enabled && blocked.BlocksIslands && blocked.Area.SignedDistance(offset) < reachMeters + blocked.Area.Feather)
                    return true;
            }

            return false;
        }

        private bool FitsAmong(List<(Vector2 center, float radius)> islands, Vector2 center, float radius, float reachFactor)
        {
            foreach (var other in islands)
            {
                // Each coast can be pushed out by up to half the coast noise of its own radius, so reserve that for both.
                if (Vector2.Distance(center, other.center) < (radius + other.radius) * reachFactor + minSpacing)
                    return false;
            }

            return true;
        }

        internal override bool TryApplyBurst(NativeArray<float> heights, HeightContext context, SeededRandom random)
        {
            // Islands first, then the coast noise, exactly as Apply does, so the same seed gives the same islands.
            var planned = PlanIslands(random, context.Size, context.BlockedAreas);
            lastIslands = planned;

            var table = NoiseTable.Create(new GradientNoise(random), Allocator.TempJob);
            var islands = new NativeArray<float4>(planned.Count, Allocator.TempJob);
            var land = new NativeArray<float>(heights.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var owner = new NativeArray<int>(heights.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var limit = new NativeArray<float>(planned.Count, Allocator.TempJob);
            var scale = new NativeArray<float>(planned.Count, Allocator.TempJob);
            try
            {
                for (var i = 0; i < planned.Count; i++)
                    islands[i] = new float4(planned[i].Center.x, planned[i].Center.y, planned[i].Radius, planned[i].Peak);

                var resolution = context.Resolution;
                new ArchipelagoLandJob
                {
                    Land = land,
                    Owner = owner,
                    Islands = islands,
                    Noise = table,
                    Resolution = resolution,
                    SizeX = context.Size.x,
                    SizeZ = context.Size.z,
                    CoastNoise = coastNoise,
                    InverseScale = 1f / coastScale,
                    Falloff = falloff,
                    Cone = profile == IslandProfile.Cone,
                    ConeCurve = coneCurve,
                }.Schedule(resolution, 4).Complete();

                new ArchipelagoLimitJob
                {
                    Heights = heights,
                    Land = land,
                    Owner = owner,
                    Islands = islands,
                    Limit = limit,
                    BaseHeight = baseHeight,
                }.Schedule().Complete();

                // An island the layers below left completely flat has nothing to scale, so it stays as it is.
                var strength = Strength;
                for (var i = 0; i < planned.Count; i++)
                    scale[i] = float.IsInfinity(limit[i]) ? 1f : Mathf.Lerp(1f, limit[i], strength);

                new ArchipelagoApplyJob
                {
                    Heights = heights,
                    Land = land,
                    Owner = owner,
                    Scale = scale,
                    Resolution = resolution,
                    BaseHeight = baseHeight,
                    Strength = strength,
                }.Schedule(resolution, 4).Complete();
            }
            finally
            {
                table.Permutation.Dispose();
                islands.Dispose();
                land.Dispose();
                owner.Dispose();
                limit.Dispose();
                scale.Dispose();
            }

            return true;
        }

        /// <inheritdoc/>
        public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
        {
            // Islands first, then the coast noise, so the islands don't depend on the noise's draws.
            var islands = PlanIslands(random, context.Size, context.BlockedAreas);
            lastIslands = islands;

            var noise = new GradientNoise(random);
            var inverseScale = 1f / coastScale;
            var strength = Strength;
            // Where everything that isn't an island fades to. It's the layer's own height, not derived from the sea level.
            var baseHeight = this.baseHeight;
            var rows = heights.GetLength(0);
            var columns = heights.GetLength(1);

            // First pass: how much land each point is, and which island it belongs to (the strongest one).
            var land = new float[rows, columns];
            var owner = new int[rows, columns];
            // For each island, the largest scale that keeps every one of its points at or below its peak once faded (see below).
            var limit = new float[islands.Count];
            for (var i = 0; i < limit.Length; i++)
                limit[i] = float.PositiveInfinity;
            for (var y = 0; y < rows; y++)
            {
                // -1 to 1 across the terrain, so 1 is the edge.
                var ny = context.Normalized(y) * 2f - 1f;
                for (var x = 0; x < columns; x++)
                {
                    var nx = context.Normalized(x) * 2f - 1f;
                    // -0.5 to 0.5; each island scales it by its own radius, so a small island can't be bent out of existence.
                    var wobble = coastNoise > 0f
                        ? (noise.Sample(context.WorldX(x) * inverseScale, context.WorldZ(y) * inverseScale) - 0.5f) * coastNoise
                        : 0f;

                    // The strongest island wins where they overlap (they don't, but the coast noise can bring them close).
                    var best = 0f;
                    var bestIsland = -1;
                    for (var i = 0; i < islands.Count; i++)
                    {
                        var island = islands[i];
                        var dx = nx - island.Center.x;
                        var dy = ny - island.Center.y;
                        var distance = Mathf.Sqrt(dx * dx + dy * dy) + wobble * island.Radius;
                        var slope = island.Radius * falloff;
                        var here = profile == IslandProfile.Cone
                            ? Mathf.Pow(Mathf.Clamp01(1f - distance / island.Radius), coneCurve)
                            : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(island.Radius - slope, island.Radius, distance));
                        if (here > best)
                        {
                            best = here;
                            bestIsland = i;
                        }
                    }

                    land[y, x] = best;
                    owner[y, x] = bestIsland;
                    if (bestIsland >= 0 && heights[y, x] > 1e-6f)
                    {
                        // A point ends up at baseHeight * (1 - land) + h * scale * land. The scale that brings it exactly to
                        // the island's peak is below; the island's highest point (which may be on its slope, not inland)
                        // is the one with the smallest scale, so that is the scale that makes the island's peak land on it.
                        var peak = Mathf.Max(islands[bestIsland].Peak, baseHeight);
                        var fit = (peak - baseHeight * (1f - best)) / (heights[y, x] * best);
                        limit[bestIsland] = Mathf.Min(limit[bestIsland], fit);
                    }
                }
            }

            // Each island is rescaled so its highest point, after the slope down to the sea, lands on its own peak. An
            // island the layers below left completely flat has nothing to scale, so it stays as it is.
            var scale = new float[islands.Count];
            for (var i = 0; i < islands.Count; i++)
                scale[i] = float.IsInfinity(limit[i]) ? 1f : Mathf.Lerp(1f, limit[i], strength);

            // Second pass: scale the islands, then fade everything else down to the base height.
            for (var y = 0; y < rows; y++)
            {
                for (var x = 0; x < columns; x++)
                {
                    var h = heights[y, x];
                    if (owner[y, x] >= 0)
                        h = Mathf.Clamp01(h * scale[owner[y, x]]);

                    var keep = Mathf.Lerp(1f, land[y, x], strength);
                    heights[y, x] = Mathf.Lerp(Mathf.Min(baseHeight, h), h, keep);
                }
            }
        }
    }
}
