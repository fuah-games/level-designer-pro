using System;
using System.Collections.Generic;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>How a river ended.</summary>
    public enum RiverEnd
    {
        /// <summary>It came down to the layer's River Mouth Height (the coast).</summary>
        Mouth,

        /// <summary>It ran off the edge of the terrain.</summary>
        Edge,

        /// <summary>It flowed into another river.</summary>
        Joined,

        /// <summary>It ran into a basin with no way out and ended in a <see cref="Lake"/>.</summary>
        Lake,

        /// <summary>It stopped at a blocked area: the only way down led into one.</summary>
        Blocked,
    }

    /// <summary>
    /// A river after a <see cref="RiverLayer"/> generation. Positions are local to the terrain: X and Z in meters from its
    /// corner, Y in meters above the bottom of the terrain, along the bed of the channel (heights never rise downstream).
    /// </summary>
    public readonly struct River
    {
        /// <summary>Creates a river description.</summary>
        /// <param name="points">Bed of the channel from source to end, in terrain-local meters.</param>
        /// <param name="width">Width in meters.</param>
        /// <param name="end">How the river ended.</param>
        /// <param name="length">Length in meters.</param>
        /// <exception cref="ArgumentNullException"><paramref name="points"/> is null.</exception>
        public River(Vector3[] points, float width, RiverEnd end, float length)
        {
            Points = points ?? throw new ArgumentNullException(nameof(points));
            Width = width;
            End = end;
            Length = length;
        }

        /// <summary>The bed of the channel from the source to the end, in terrain-local meters.</summary>
        public IReadOnlyList<Vector3> Points { get; }

        /// <summary>Width of the channel in meters.</summary>
        public float Width { get; }

        /// <summary>How the river ended.</summary>
        public RiverEnd End { get; }

        /// <summary>Length in meters, measured along the cells the river flowed through.</summary>
        public float Length { get; }

        /// <summary>World position of point <paramref name="index"/>: the terrain's position plus the local point.</summary>
        /// <param name="terrain">The terrain the river was generated on.</param>
        /// <param name="index">Index in <see cref="Points"/>.</param>
        /// <returns>The position in world space.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="terrain"/> is null.</exception>
        public Vector3 WorldPoint(Terrain terrain, int index)
        {
            if (terrain == null)
                throw new ArgumentNullException(nameof(terrain));
            return terrain.transform.position + Points[index];
        }
    }

    /// <summary>A basin where a river ended: a place for water, reeds or a water plane. Positions are terrain-local meters.</summary>
    public readonly struct Lake
    {
        /// <summary>Creates a lake description.</summary>
        /// <param name="center">Center in meters from the terrain's corner (X, Z).</param>
        /// <param name="level">Water height in meters above the bottom of the terrain.</param>
        /// <param name="area">Surface in square meters.</param>
        public Lake(Vector2 center, float level, float area)
        {
            Center = center;
            Level = level;
            Area = area;
        }

        /// <summary>Center of the basin: X and Z in meters from the terrain's corner.</summary>
        public Vector2 Center { get; }

        /// <summary>Height of the water surface in meters above the bottom of the terrain (where the basin would spill).</summary>
        public float Level { get; }

        /// <summary>Surface of the basin in square meters.</summary>
        public float Area { get; }

        /// <summary>Radius of a circle with the lake's area, in meters.</summary>
        public float Radius => Mathf.Sqrt(Area / Mathf.PI);

        /// <summary>World position of the middle of the water surface.</summary>
        /// <param name="terrain">The terrain the lake was generated on.</param>
        /// <returns>The position in world space.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="terrain"/> is null.</exception>
        public Vector3 WorldCenter(Terrain terrain)
        {
            if (terrain == null)
                throw new ArgumentNullException(nameof(terrain));
            var origin = terrain.transform.position;
            return new Vector3(origin.x + Center.x, origin.y + Level, origin.z + Center.y);
        }
    }
}
