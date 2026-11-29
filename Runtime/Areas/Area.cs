using System;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Areas
{
    /// <summary>The shape of an <see cref="Area"/>.</summary>
    public enum AreaShape
    {
        /// <summary>A disc of a given <see cref="Area.Radius"/>.</summary>
        Circle,

        /// <summary>An axis-aligned rectangle of a given <see cref="Area.Size"/> (width along X, depth along Z).</summary>
        Rectangle,
    }

    /// <summary>
    /// A circle or a rectangle on the ground, with a soft edge. Positions are in meters from the center of the terrain
    /// (X, then Z), so (0, 0) is the middle of the terrain. Blocked areas and layers' areas of effect are built on it.
    /// </summary>
    [Serializable]
    public sealed class Area
    {
        [SerializeField]
        [Tooltip("The shape of the area.")]
        private AreaShape shape = AreaShape.Circle;

        [SerializeField]
        [Tooltip("The center of the area, in meters from the center of the terrain (X, then Z).")]
        private Vector2 center;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Radius of the circle, in meters.")]
        private float radius = 50f;

        [SerializeField]
        [Tooltip("Width (X) and depth (Z) of the rectangle, in meters.")]
        private Vector2 size = new Vector2(100f, 100f);

        [SerializeField]
        [Min(0f)]
        [Tooltip("Meters beyond the edge over which the area fades out. 0 gives a hard edge.")]
        private float feather = 20f;

        /// <summary>Circle or rectangle.</summary>
        public AreaShape Shape
        {
            get => shape;
            set => shape = value;
        }

        /// <summary>Center in meters from the center of the terrain (X, then Z).</summary>
        public Vector2 Center
        {
            get => center;
            set => center = value;
        }

        /// <summary>Radius of a <see cref="AreaShape.Circle"/>, in meters.</summary>
        public float Radius
        {
            get => radius;
            set => radius = Mathf.Max(0f, value);
        }

        /// <summary>Width (X) and depth (Z) of a <see cref="AreaShape.Rectangle"/>, in meters.</summary>
        public Vector2 Size
        {
            get => size;
            set => size = new Vector2(Mathf.Max(0f, value.x), Mathf.Max(0f, value.y));
        }

        /// <summary>Meters beyond the edge over which the area fades out (0 = hard edge).</summary>
        public float Feather
        {
            get => feather;
            set => feather = Mathf.Max(0f, value);
        }

        /// <summary>A circle of <paramref name="radius"/> meters at <paramref name="center"/>.</summary>
        /// <param name="center">Meters from the center of the terrain (X, then Z).</param>
        /// <param name="radius">Radius in meters.</param>
        /// <param name="feather">Meters beyond the edge over which the area fades out.</param>
        /// <returns>The new area.</returns>
        public static Area Circle(Vector2 center, float radius, float feather = 0f)
        {
            return new Area { Shape = AreaShape.Circle, Center = center, Radius = radius, Feather = feather };
        }

        /// <summary>A rectangle of <paramref name="size"/> meters (width, depth) at <paramref name="center"/>.</summary>
        /// <param name="center">Meters from the center of the terrain (X, then Z).</param>
        /// <param name="size">Width along X and depth along Z, in meters.</param>
        /// <param name="feather">Meters beyond the edge over which the area fades out.</param>
        /// <returns>The new area.</returns>
        public static Area Rectangle(Vector2 center, Vector2 size, float feather = 0f)
        {
            return new Area { Shape = AreaShape.Rectangle, Center = center, Size = size, Feather = feather };
        }

        /// <summary>A copy of this area, sharing nothing with it.</summary>
        /// <returns>The copy.</returns>
        public Area Clone() => (Area)MemberwiseClone();

        /// <summary>
        /// Distance in meters from <paramref name="offset"/> (from the center of the terrain) to the edge of the shape:
        /// negative inside, zero on the edge, positive outside. The feather isn't included.
        /// </summary>
        /// <param name="offset">A position in meters from the center of the terrain.</param>
        /// <returns>The distance in meters.</returns>
        public float SignedDistance(Vector2 offset)
        {
            var p = offset - center;
            if (shape == AreaShape.Circle)
                return p.magnitude - radius;

            var q = new Vector2(Mathf.Abs(p.x) - size.x * 0.5f, Mathf.Abs(p.y) - size.y * 0.5f);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        }

        /// <summary>Whether <paramref name="offset"/> is inside the shape (the feather isn't included).</summary>
        /// <param name="offset">A position in meters from the center of the terrain.</param>
        /// <returns>True when it is inside the shape.</returns>
        public bool Contains(Vector2 offset) => SignedDistance(offset) <= 0f;

        /// <summary>
        /// How much the area covers <paramref name="offset"/>, from 0 to 1: 1 inside the shape, fading smoothly to 0 over
        /// <see cref="Feather"/> meters outside it. The feather lies outside, so the radius or size you set is fully covered.
        /// </summary>
        /// <param name="offset">A position in meters from the center of the terrain.</param>
        /// <returns>The coverage, from 0 to 1.</returns>
        public float Influence(Vector2 offset)
        {
            var distance = SignedDistance(offset);
            if (distance <= 0f)
                return 1f;
            if (feather <= 0f)
                return 0f;
            return 1f - Mathf.SmoothStep(0f, 1f, distance / feather);
        }
    }

    /// <summary>
    /// A part of the level that must stay clear: the terrain inside is flattened to <see cref="Height"/> (with the area's soft
    /// edge), and no islands, river paths or prefabs are placed there. Each of those four effects can be switched off per area
    /// (<see cref="FlattensTerrain"/>, <see cref="BlocksIslands"/>, <see cref="BlocksRivers"/>, <see cref="BlocksPlacement"/>). For example the middle of a pirate map, where the
    /// player's boat appears.
    /// </summary>
    [Serializable]
    public sealed class BlockedArea
    {
        [SerializeField]
        [Tooltip("A name to tell the areas apart in the Inspector and in the Scene view.")]
        private string name = "Blocked Area";

        [SerializeField]
        [Tooltip("Whether the area takes part. Off keeps its settings but it blocks and flattens nothing.")]
        private bool enabled = true;

        [SerializeField]
        private Area area = new Area();

        [SerializeField]
        [Tooltip("Flatten the terrain inside the area to its Height, once all the layers have run.")]
        private bool flattensTerrain = true;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("The height the terrain is flattened to inside the area, as a fraction of the terrain's height. Below your Sea Level it is open water; above it, flat ground.")]
        private float height;

        [SerializeField]
        [Tooltip("Keep islands out: the Archipelago Mask plans its islands clear of the area and its feather.")]
        private bool blocksIslands = true;

        [SerializeField]
        [Tooltip("Keep rivers out: river sources are never inside the area, and rivers don't run through it.")]
        private bool blocksRivers = true;

        [SerializeField]
        [Tooltip("Don't place prefabs inside the area.")]
        private bool blocksPlacement = true;

        /// <summary>A name to tell the areas apart in the Inspector and the Scene view. Never null.</summary>
        public string Name
        {
            get => name;
            set => name = value ?? string.Empty;
        }

        /// <summary>Whether the area takes part (on by default). A disabled area flattens and blocks nothing.</summary>
        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }

        /// <summary>Where the area is and how big (and how soft its edge is).</summary>
        public Area Area
        {
            get => area;
            set => area = value ?? new Area();
        }

        /// <summary>Whether generating the terrain flattens the ground inside the area to <see cref="Height"/>.</summary>
        public bool FlattensTerrain
        {
            get => flattensTerrain;
            set => flattensTerrain = value;
        }

        /// <summary>The height the terrain is flattened to inside the area, 0-1 of the terrain's height.</summary>
        public float Height
        {
            get => height;
            set => height = Mathf.Clamp01(value);
        }

        /// <summary>Whether the Archipelago Mask plans its islands clear of the area.</summary>
        public bool BlocksIslands
        {
            get => blocksIslands;
            set => blocksIslands = value;
        }

        /// <summary>Whether river sources and paths keep out of the area.</summary>
        public bool BlocksRivers
        {
            get => blocksRivers;
            set => blocksRivers = value;
        }

        /// <summary>Whether prefab placement skips the area.</summary>
        public bool BlocksPlacement
        {
            get => blocksPlacement;
            set => blocksPlacement = value;
        }

        /// <summary>Creates an area with the default shape, at the center of the terrain.</summary>
        public BlockedArea()
        {
        }

        /// <summary>Creates an area with every effect switched on.</summary>
        /// <param name="name">Name shown in the Inspector.</param>
        /// <param name="area">Where it is. Null gives the default area.</param>
        /// <param name="height">Height to flatten to, from 0 to 1 of the terrain's height.</param>
        public BlockedArea(string name, Area area, float height = 0f)
        {
            Name = name;
            Area = area;
            Height = height;
        }

        /// <summary>A copy of this blocked area, sharing nothing with it.</summary>
        /// <returns>The copy.</returns>
        public BlockedArea Clone() => new BlockedArea(name, area.Clone(), height)
        {
            Enabled = enabled,
            FlattensTerrain = flattensTerrain,
            BlocksIslands = blocksIslands,
            BlocksRivers = blocksRivers,
            BlocksPlacement = blocksPlacement,
        };
    }
}
