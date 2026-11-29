using System;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Areas
{
    /// <summary>
    /// Limits a terrain layer to part of the terrain, like a layer mask: the layer only has effect inside its
    /// <see cref="Area"/> (or, with <see cref="Invert"/>, outside it), fading in and out across the area's feather. A layer
    /// without a limit (the default) acts on the whole terrain, exactly as before. The area is in meters from the center
    /// of the terrain, like the blocked areas.
    /// </summary>
    [Serializable]
    public sealed class AreaOfEffect
    {
        [SerializeField]
        [Tooltip("Limit the layer to an area. Off: the layer acts on the whole terrain.")]
        private bool limit;

        [SerializeField]
        private Area area = Area.Circle(Vector2.zero, 200f, 80f);

        [SerializeField]
        [Tooltip("Apply the layer everywhere except inside the area.")]
        private bool invert;

        /// <summary>Whether the layer is limited to <see cref="Area"/>. Off: it acts on the whole terrain.</summary>
        public bool Limit
        {
            get => limit;
            set => limit = value;
        }

        /// <summary>Where the layer has effect: inside the shape, fading out over its feather.</summary>
        public Area Area
        {
            get => area;
            set => area = value ?? new Area();
        }

        /// <summary>Whether the layer acts outside the area instead of inside it.</summary>
        public bool Invert
        {
            get => invert;
            set => invert = value;
        }

        /// <summary>
        /// Whether the layer is limited to the inside of the area (not inverted): the case where the layers that choose where
        /// things go (islands, river sources, erosion droplets) can plan inside it.
        /// </summary>
        internal bool LimitsToInside => limit && !invert;

        /// <summary>The area's shape (without its feather) as a box in meters from the center of the terrain.</summary>
        internal void ShapeBounds(out Vector2 min, out Vector2 max)
        {
            var half = area.Shape == AreaShape.Circle ? new Vector2(area.Radius, area.Radius) : area.Size * 0.5f;
            min = area.Center - half;
            max = area.Center + half;
        }

        /// <summary>
        /// Whether this layer and <paramref name="other"/> can have effect in the same place (a conservative test with boxes,
        /// the feather included): true when either acts on the whole terrain or is inverted. Used to warn about layers that
        /// have nothing to work on.
        /// </summary>
        /// <param name="other">The other area of effect.</param>
        /// <returns>True when the two can overlap.</returns>
        public bool Overlaps(AreaOfEffect other)
        {
            if (!LimitsToInside || !other.LimitsToInside)
                return true;

            ShapeBounds(out var minA, out var maxA);
            other.ShapeBounds(out var minB, out var maxB);
            return minA.x - area.Feather <= maxB.x + other.area.Feather && maxA.x + area.Feather >= minB.x - other.area.Feather
                   && minA.y - area.Feather <= maxB.y + other.area.Feather && maxA.y + area.Feather >= minB.y - other.area.Feather;
        }

        /// <summary>
        /// Whether a disc of <paramref name="reach"/> meters around <paramref name="offset"/> (meters from the terrain's center)
        /// lies entirely where the layer has full effect: within the shape, or with Invert beyond the feather. Always true when
        /// the layer isn't limited. The layers that plan islands use it to keep them whole.
        /// </summary>
        /// <param name="offset">Center of the disc, in meters from the center of the terrain.</param>
        /// <param name="reach">Radius of the disc, in meters.</param>
        /// <returns>True when the whole disc gets the layer's full effect.</returns>
        public bool FullyCovers(Vector2 offset, float reach)
        {
            if (!limit)
                return true;

            var distance = area.SignedDistance(offset);
            return invert ? distance - reach >= area.Feather : distance + reach <= 0f;
        }

        /// <summary>
        /// Which heightmap samples have at least <paramref name="threshold"/> of the layer's effect, <c>[y * Resolution + x]</c>,
        /// or null when the layer isn't limited. Used to keep river sources inside the area.
        /// </summary>
        internal bool[] CellsWithWeightAtLeast(HeightContext context, float threshold)
        {
            var weights = WeightMap(context);
            if (weights == null)
                return null;

            var cells = new bool[weights.Length];
            for (var i = 0; i < weights.Length; i++)
                cells[i] = weights[i] >= threshold;
            return cells;
        }

        /// <summary>A copy sharing nothing with this one.</summary>
        /// <returns>The copy.</returns>
        public AreaOfEffect Clone() => new AreaOfEffect { limit = limit, area = area.Clone(), invert = invert };

        /// <summary>
        /// How much of the layer applies at <paramref name="offset"/> (meters from the center of the terrain), from 0 to 1:
        /// 1 everywhere when the layer isn't limited, otherwise the area's influence (or one minus it when inverted).
        /// </summary>
        /// <param name="offset">A position in meters from the center of the terrain.</param>
        /// <returns>The weight, from 0 to 1.</returns>
        public float Weight(Vector2 offset)
        {
            if (!limit)
                return 1f;

            var influence = area.Influence(offset);
            return invert ? 1f - influence : influence;
        }

        /// <summary>The Burst job that computes <see cref="WeightMap"/> into <paramref name="weights"/> (it doesn't run it).</summary>
        internal Terrains.Jobs.AreaWeightJob WeightJob(HeightContext context, Unity.Collections.NativeArray<float> weights)
        {
            return new Terrains.Jobs.AreaWeightJob
            {
                Weights = weights,
                Resolution = context.Resolution,
                TerrainSize = new Unity.Mathematics.float2(context.Size.x, context.Size.z),
                Circle = area.Shape == AreaShape.Circle,
                Center = new Unity.Mathematics.float2(area.Center.x, area.Center.y),
                RectangleSize = new Unity.Mathematics.float2(area.Size.x, area.Size.y),
                Radius = area.Radius,
                Feather = area.Feather,
                Invert = invert,
            };
        }

        /// <summary>
        /// The weight of every heightmap sample, <c>[y * Resolution + x]</c>, or null when the layer isn't limited. Only the
        /// samples within the shape and its feather are visited when the layer acts inside the area.
        /// </summary>
        internal float[] WeightMap(HeightContext context)
        {
            if (!limit)
                return null;

            var resolution = context.Resolution;
            var weights = new float[resolution * resolution];
            if (invert)
            {
                for (var i = 0; i < weights.Length; i++)
                    weights[i] = 1f;
            }

            context.CellBounds(area, area.Feather, out var minX, out var maxX, out var minY, out var maxY);
            for (var y = minY; y <= maxY; y++)
            for (var x = minX; x <= maxX; x++)
            {
                var influence = area.Influence(context.OffsetFromCenter(x, y));
                weights[y * resolution + x] = invert ? 1f - influence : influence;
            }

            return weights;
        }
    }
}
