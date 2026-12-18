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
    /// Carves rivers into the ground below it: sources are picked at random on the high ground, each river follows the
    /// steepest way down until it reaches the <see cref="RiverMouthHeight"/>, the edge of the terrain or another river, or
    /// ends in a lake where it runs into a basin with no way out. The channel is cut with a smooth cross-section and its
    /// bed never rises downstream. After a generation, <see cref="LastRivers"/> and <see cref="LastLakes"/> say where
    /// everything ended up, for texture rules and for placing things along the water.
    /// </summary>
    [Serializable]
    public sealed class RiverLayer : HeightLayer
    {
        [SerializeField]
        [Min(0)]
        [Tooltip("How many rivers the layer tries to make. Rivers that come out shorter than Min Length are dropped and another source is tried, so a terrain with little high ground can end up with fewer.")]
        private int count = 3;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Where sources can be: a fraction of the way from the River Mouth Height up to the highest point of the terrain. 0 allows sources anywhere above the mouth; 1 only at the very top.")]
        private float sourceMinHeight = 0.6f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("The height (a fraction of the terrain's height) where rivers stop, and where the source range starts. Set it near your Sea Level so rivers end at the coast. It is the layer's own setting: the Sea Level never changes the terrain, so it isn't used here.")]
        private float riverMouthHeight = 0.15f;

        [SerializeField]
        [Tooltip("Extends every river uphill from its source to the top of its hill: the peak, or the rim of a crater, so lava or water seems to pour from the summit. The source range still decides which hills get rivers.")]
        private bool startAtTop;

        [SerializeField]
        [Min(1f)]
        [Tooltip("Width of the channel, in meters. It starts a little narrower and widens towards the end.")]
        private float width = 12f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("How deep the channel is cut below the ground, in meters. It starts a little shallower and deepens towards the end.")]
        private float depth = 4f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much the river winds from side to side. 0 follows the steepest path exactly.")]
        private float meander = 0.3f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Rivers shorter than this, in meters, are dropped.")]
        private float minLength = 150f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("A basin shallower than this, in meters, is just a dent the river crosses. A deeper one stops the river and becomes a lake.")]
        private float minLakeDepth = 3f;

        [SerializeField]
        [Tooltip("Draws a surface along every river with this material (water, lava, mud): Generate Terrain puts one mesh under the terrain, following the final ground. Use a water or river shader. Empty: no surface.")]
        private Material surfaceMaterial;

        [SerializeField]
        [Range(0.1f, 1.5f)]
        [Tooltip("Width of the surface as a fraction of the channel's width. The banks hide its edges, so a little under 1 fills the channel.")]
        private float surfaceWidth = 0.8f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("How far above the ground the surface lies, in meters.")]
        private float surfaceHeight = 0.3f;

        [SerializeField]
        [Tooltip("Off: the surface is level across, like water filling the channel, and high banks can hide it. On: it follows the ground across too, over the channel's walls and tilted with the hillside, for lava or mud flowing down a slope.")]
        private bool surfaceFollowGround;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How much of each half of the surface fades out towards its edges, through the green vertex color (Stylized Water: Vertex color transparency). 0: hard edges.")]
        private float surfaceEdgeSoftness;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("How uneven the surface's edges are: they wander in and out by up to this fraction of half the width, and the fade varies along the river.")]
        private float surfaceEdgeNoise;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("Length of the edges' bends along the river, in meters.")]
        private float surfaceEdgeNoiseScale = 3f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("Foam along the surface's edges, through the alpha vertex color (Stylized Water: Vertex color painting): banks of foam on water, a cooled crust on lava.")]
        private float surfaceEdgeFoam;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Meters before a river's end over which its surface fades out and gathers foam, so it melts into the sea or lake. 0: it ends in a straight cut.")]
        private float surfaceEndFade;

        // State of the last Apply on this instance (not serialized), like ArchipelagoMaskLayer.LastIslands.
        private List<River> lastRivers = new List<River>();
        private List<Lake> lastLakes = new List<Lake>();

        /// <summary>How many rivers the layer tries to make (0 or more).</summary>
        public int Count
        {
            get => count;
            set => count = Mathf.Max(0, value);
        }

        /// <summary>Where sources can be: a fraction of the way from the River Mouth Height to the highest point
        /// (0-1).</summary>
        public float SourceMinHeight
        {
            get => sourceMinHeight;
            set => sourceMinHeight = Mathf.Clamp01(value);
        }

        /// <summary>The height (0-1 of the terrain's height) where rivers stop. Independent of the profile's Sea Level.</summary>
        public float RiverMouthHeight
        {
            get => riverMouthHeight;
            set => riverMouthHeight = Mathf.Clamp01(value);
        }

        /// <summary>Whether every river is extended uphill from its source to the top of its hill (a peak or a crater rim).</summary>
        public bool StartAtTop
        {
            get => startAtTop;
            set => startAtTop = value;
        }

        /// <summary>Width of the channel in meters (at least 1).</summary>
        public float Width
        {
            get => width;
            set => width = Mathf.Max(1f, value);
        }

        /// <summary>Depth of the channel in meters (0 or more).</summary>
        public float Depth
        {
            get => depth;
            set => depth = Mathf.Max(0f, value);
        }

        /// <summary>How much the river winds from side to side (0-1).</summary>
        public float Meander
        {
            get => meander;
            set => meander = Mathf.Clamp01(value);
        }

        /// <summary>Rivers shorter than this, in meters, are dropped.</summary>
        public float MinLength
        {
            get => minLength;
            set => minLength = Mathf.Max(0f, value);
        }

        /// <summary>A basin deeper than this, in meters, ends the river in a lake; a shallower one is
        /// crossed.</summary>
        public float MinLakeDepth
        {
            get => minLakeDepth;
            set => minLakeDepth = Mathf.Max(0f, value);
        }

        /// <summary>Material for a surface along the rivers, or null for none. See <see cref="RiverSurface"/>.</summary>
        public Material SurfaceMaterial
        {
            get => surfaceMaterial;
            set => surfaceMaterial = value;
        }

        /// <summary>Width of the surface as a fraction of the channel's width (0.1-1.5).</summary>
        public float SurfaceWidth
        {
            get => surfaceWidth;
            set => surfaceWidth = Mathf.Clamp(value, 0.1f, 1.5f);
        }

        /// <summary>How far above the ground the surface lies, in meters (0 or more).</summary>
        public float SurfaceHeight
        {
            get => surfaceHeight;
            set => surfaceHeight = Mathf.Max(0f, value);
        }

        /// <summary>Whether the surface follows the ground across the channel. See <see cref="RiverSurfaceSettings.FollowGround"/>.</summary>
        public bool SurfaceFollowGround
        {
            get => surfaceFollowGround;
            set => surfaceFollowGround = value;
        }

        /// <summary>How much of each half of the surface fades out towards its edges (0-1). See <see cref="RiverSurfaceSettings.EdgeSoftness"/>.</summary>
        public float SurfaceEdgeSoftness
        {
            get => surfaceEdgeSoftness;
            set => surfaceEdgeSoftness = Mathf.Clamp01(value);
        }

        /// <summary>How uneven the surface's edges are (0-1). See <see cref="RiverSurfaceSettings.EdgeNoise"/>.</summary>
        public float SurfaceEdgeNoise
        {
            get => surfaceEdgeNoise;
            set => surfaceEdgeNoise = Mathf.Clamp01(value);
        }

        /// <summary>Length of the edges' bends along the river, in meters (0.1 or more).</summary>
        public float SurfaceEdgeNoiseScale
        {
            get => surfaceEdgeNoiseScale;
            set => surfaceEdgeNoiseScale = Mathf.Max(0.1f, value);
        }

        /// <summary>Foam along the surface's edges (0-1). See <see cref="RiverSurfaceSettings.EdgeFoam"/>.</summary>
        public float SurfaceEdgeFoam
        {
            get => surfaceEdgeFoam;
            set => surfaceEdgeFoam = Mathf.Clamp01(value);
        }

        /// <summary>Meters before a river's end over which its surface fades out (0 or more). See <see cref="RiverSurfaceSettings.EndFade"/>.</summary>
        public float SurfaceEndFade
        {
            get => surfaceEndFade;
            set => surfaceEndFade = Mathf.Max(0f, value);
        }

        /// <summary>The <see cref="RiverSurface"/> settings this layer's surface is built with.</summary>
        public RiverSurfaceSettings SurfaceSettings
        {
            get
            {
                var settings = RiverSurfaceSettings.Default;
                settings.WidthScale = surfaceWidth;
                settings.HeightAboveGround = surfaceHeight;
                settings.FollowGround = surfaceFollowGround;
                settings.EdgeSoftness = surfaceEdgeSoftness;
                settings.EdgeNoise = surfaceEdgeNoise;
                settings.EdgeNoiseScale = surfaceEdgeNoiseScale;
                settings.EdgeFoam = surfaceEdgeFoam;
                settings.EndFade = surfaceEndFade;
                return settings;
            }
        }

        /// <summary>The rivers of the last <see cref="Apply"/> (empty before the first one), in terrain-local meters.</summary>
        public IReadOnlyList<River> LastRivers => lastRivers;

        /// <summary>The lakes where rivers of the last <see cref="Apply"/> ended, in terrain-local meters.</summary>
        public IReadOnlyList<Lake> LastLakes => lastLakes;

        /// <inheritdoc/>
        public override string DisplayName => "Rivers";

        /// <inheritdoc/>
        public override string SettingsSummary => count == 1 ? "1 river" : $"{count} rivers";

        /// <inheritdoc/>
        public override string Summary => "rivers and lakes";

        /// <inheritdoc/>
        public override string Description =>
            "Carves rivers from the high ground down to the coast: each river starts at a random point above Source Min Height, follows the steepest way down, " +
            "and stops at the River Mouth Height, at the edge of the terrain, where it joins another river, or in a lake when it runs into a basin it can't leave. " +
            "Put it after the layers that make the ground and the masks, so the rivers cut the final shape. Set River Mouth Height near your Sea Level so rivers end at the coast " +
            "(the Sea Level itself never changes the terrain, so rivers don't read it). Width and Depth are in meters, Meander bends the rivers, and short rivers are dropped. " +
            "Limited to an area (Area of Effect), the sources are picked inside it, and the rivers only cut the ground there.";

        /// <inheritdoc/>
        public override string GetInfo(int resolution)
        {
            if (lastRivers.Count == 0 && lastLakes.Count == 0)
                return null;
            return $"Last generation: {lastRivers.Count} river{(lastRivers.Count == 1 ? string.Empty : "s")}, {lastLakes.Count} lake{(lastLakes.Count == 1 ? string.Empty : "s")}";
        }

        /// <inheritdoc/>
        public override string GetWarning(IReadOnlyList<HeightLayer> stack, int index)
        {
            var warning = base.GetWarning(stack, index);
            if (warning != null || !Enabled)
                return warning;

            if (count <= 0)
                return "Count is 0, so this layer makes no rivers.";

            if (HasGroundAbove(stack, index))
                return null;

            return AreaOfEffect.Limit
                ? "There is nothing to carve inside this layer's area: no enabled layer above adds height there, and the terrain starts flat at 0."
                : "There is nothing to carve: no enabled layer above this one adds height, and the terrain starts flat at 0.";
        }

        private static bool KeepsRiversOut(Areas.BlockedArea area) => area.BlocksRivers;

        private RiverPlanner.Settings PlannerSettings() =>
            new RiverPlanner.Settings(count, sourceMinHeight, riverMouthHeight, width, depth, meander, minLength, minLakeDepth, startAtTop);

        /// <summary>
        /// Plans the rivers and lakes for some heights without changing them: where the sources are, where each river goes
        /// and where it ends. The same seed gives the same plan <see cref="Apply"/> carves.
        /// </summary>
        /// <param name="heights">The heightmap, <c>[row, column]</c> from 0 to 1. It isn't changed.</param>
        /// <param name="context">Resolution, size and blocked areas of the terrain.</param>
        /// <param name="random">Source of randomness.</param>
        /// <returns>The rivers and the lakes.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="heights"/> or <paramref name="context"/> or
        /// <paramref name="random"/> is null.</exception>
        public (IReadOnlyList<River> Rivers, IReadOnlyList<Lake> Lakes) PlanRivers(float[,] heights, HeightContext context, SeededRandom random)
        {
            if (heights == null)
                throw new ArgumentNullException(nameof(heights));
            if (context == null)
                throw new ArgumentNullException(nameof(context));
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            var plan = RiverPlanner.Build(Flatten(heights, context.Resolution), context.Resolution, context.Size, PlannerSettings(), random, context.BlockedMask(KeepsRiversOut), AreaOfEffect.CellsWithWeightAtLeast(context, 0.5f));
            return (plan.Rivers, plan.Lakes);
        }

        private static float[] Flatten(float[,] heights, int resolution)
        {
            var flat = new float[resolution * resolution];
            for (var y = 0; y < resolution; y++)
            for (var x = 0; x < resolution; x++)
                flat[y * resolution + x] = heights[y, x];
            return flat;
        }

        /// <inheritdoc/>
        public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
        {
            var resolution = context.Resolution;
            var original = Flatten(heights, resolution);
            var plan = RiverPlanner.Build(original, resolution, context.Size, PlannerSettings(), random, context.BlockedMask(KeepsRiversOut), AreaOfEffect.CellsWithWeightAtLeast(context, 0.5f));
            Record(plan);
            if (plan.SegmentsA.Count == 0)
                return;

            var cell = context.Size.x / (resolution - 1f);
            var carved = (float[])original.Clone();
            for (var i = 0; i < plan.SegmentsA.Count; i++)
                Stamp(carved, resolution, cell, context.Size.y, plan.SegmentsA[i], plan.SegmentsB[i]);

            var strength = Strength;
            for (var y = 0; y < resolution; y++)
            for (var x = 0; x < resolution; x++)
                heights[y, x] = Mathf.Lerp(original[y * resolution + x], Mathf.Clamp01(carved[y * resolution + x]), strength);
        }

        private void Record(RiverPlanner.Plan plan)
        {
            lastRivers = plan.Rivers;
            lastLakes = plan.Lakes;
        }

        // Lowers the ground around one channel segment towards its bed, with a smoothstep cross-section: the full depth
        // along the middle, fading out to the banks. Every segment only ever lowers a cell, so the order doesn't matter.
        private static void Stamp(float[] carved, int resolution, float cell, float sizeY, float4 a, float4 b)
        {
            var p = new float2(a.x, a.y);
            var q = new float2(a.z, a.w);
            var reach = Mathf.Max(b.z, b.w);
            var minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(p.x, q.x) - reach) / cell));
            var maxX = Mathf.Min(resolution - 1, Mathf.CeilToInt((Mathf.Max(p.x, q.x) + reach) / cell));
            var minY = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(p.y, q.y) - reach) / cell));
            var maxY = Mathf.Min(resolution - 1, Mathf.CeilToInt((Mathf.Max(p.y, q.y) + reach) / cell));
            var along = q - p;
            var lengthSquared = along.x * along.x + along.y * along.y;

            for (var y = minY; y <= maxY; y++)
            for (var x = minX; x <= maxX; x++)
            {
                var c = new float2(x * cell, y * cell);
                var s = lengthSquared > 0f ? Mathf.Clamp01(((c.x - p.x) * along.x + (c.y - p.y) * along.y) / lengthSquared) : 0f;
                var dx = c.x - (p.x + along.x * s);
                var dy = c.y - (p.y + along.y * s);
                var distance = Mathf.Sqrt(dx * dx + dy * dy);
                var half = Mathf.Lerp(b.z, b.w, s);
                if (distance >= half)
                    continue;

                var weight = 1f - Mathf.SmoothStep(0f, 1f, distance / half);
                var bed = Mathf.Lerp(b.x, b.y, s);
                var index = y * resolution + x;
                var meters = carved[index] * sizeY;
                if (meters <= bed)
                    continue;

                var lowered = (meters + (bed - meters) * weight) / sizeY;
                if (lowered < carved[index])
                    carved[index] = lowered;
            }
        }

        internal override bool TryApplyBurst(NativeArray<float> heights, HeightContext context, SeededRandom random)
        {
            var resolution = context.Resolution;
            var flat = heights.ToArray();
            var plan = RiverPlanner.Build(flat, resolution, context.Size, PlannerSettings(), random, context.BlockedMask(KeepsRiversOut), AreaOfEffect.CellsWithWeightAtLeast(context, 0.5f));
            Record(plan);
            if (plan.SegmentsA.Count == 0)
                return true;

            var segmentsA = new NativeArray<float4>(plan.SegmentsA.ToArray(), Allocator.TempJob);
            var segmentsB = new NativeArray<float4>(plan.SegmentsB.ToArray(), Allocator.TempJob);
            var carved = new NativeArray<float>(heights, Allocator.TempJob);
            try
            {
                new RiverCarveJob
                {
                    Heights = heights,
                    Carved = carved,
                    SegmentsA = segmentsA,
                    SegmentsB = segmentsB,
                    Resolution = resolution,
                    Cell = context.Size.x / (resolution - 1f),
                    SizeY = context.Size.y,
                    Strength = Strength,
                }.Schedule().Complete();
            }
            finally
            {
                segmentsA.Dispose();
                segmentsB.Dispose();
                carved.Dispose();
            }

            return true;
        }
    }
}
