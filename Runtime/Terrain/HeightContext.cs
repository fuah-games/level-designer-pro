using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Areas;
using UnityEngine;
#if UNITY_6000_6_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// What a <see cref="HeightLayer"/> needs to know about the terrain it is shaping: the heightmap resolution, the
    /// terrain's world size and the profile's sea level.
    /// </summary>
    public sealed class HeightContext
    {
        [NoAutoStaticsCleanup]
        private static readonly BlockedArea[] NoAreas = new BlockedArea[0];

        /// <summary>Creates a context without blocked areas.</summary>
        /// <param name="resolution">Heightmap samples per side (at least 2).</param>
        /// <param name="size">World size of the terrain in meters.</param>
        /// <param name="seaLevel">Water line, from 0 to 1.</param>
        public HeightContext(int resolution, Vector3 size, float seaLevel)
            : this(resolution, size, seaLevel, null)
        {
        }

        /// <summary>Creates a context.</summary>
        /// <param name="resolution">Heightmap samples per side (at least 2).</param>
        /// <param name="size">World size of the terrain in meters.</param>
        /// <param name="seaLevel">Water line, from 0 to 1.</param>
        /// <param name="blockedAreas">Areas to keep clear, or null.</param>
        public HeightContext(int resolution, Vector3 size, float seaLevel, IReadOnlyList<BlockedArea> blockedAreas)
        {
            Resolution = Mathf.Max(2, resolution);
            Size = size;
            SeaLevel = Mathf.Clamp01(seaLevel);
            BlockedAreas = blockedAreas ?? NoAreas;
        }

        /// <summary>
        /// The engine's blocked areas (never null). Layers that choose where things go (islands, river sources and paths)
        /// keep clear of them, and <see cref="TerrainGeneration"/> flattens the terrain inside them once all the layers have run.
        /// </summary>
        public IReadOnlyList<BlockedArea> BlockedAreas { get; }

        /// <summary>
        /// Offset in meters of heightmap sample (<paramref name="x"/>, <paramref name="y"/>) from the center of the terrain,
        /// the space <see cref="Area"/> works in.
        /// </summary>
        /// <param name="x">Column of the sample.</param>
        /// <param name="y">Row of the sample.</param>
        /// <returns>Meters from the center of the terrain (X, Z).</returns>
        public Vector2 OffsetFromCenter(int x, int y) => new Vector2(WorldX(x) - Size.x * 0.5f, WorldZ(y) - Size.z * 0.5f);

        /// <summary>
        /// The range of heightmap samples a blocked area can touch: its shape grown by <paramref name="extra"/> meters
        /// (its feather, for example), so loops can skip the rest of the map.
        /// </summary>
        internal void CellBounds(Area area, float extra, out int minX, out int maxX, out int minY, out int maxY)
        {
            var reachX = (area.Shape == AreaShape.Circle ? area.Radius : area.Size.x * 0.5f) + extra;
            var reachZ = (area.Shape == AreaShape.Circle ? area.Radius : area.Size.y * 0.5f) + extra;
            var cellX = Size.x / (Resolution - 1f);
            var cellZ = Size.z / (Resolution - 1f);
            minX = Mathf.Max(0, Mathf.FloorToInt((area.Center.x - reachX + Size.x * 0.5f) / cellX));
            maxX = Mathf.Min(Resolution - 1, Mathf.CeilToInt((area.Center.x + reachX + Size.x * 0.5f) / cellX));
            minY = Mathf.Max(0, Mathf.FloorToInt((area.Center.y - reachZ + Size.z * 0.5f) / cellZ));
            maxY = Mathf.Min(Resolution - 1, Mathf.CeilToInt((area.Center.y + reachZ + Size.z * 0.5f) / cellZ));
        }

        /// <summary>
        /// Which heightmap samples are inside a blocked area's shape, <c>[y * Resolution + x]</c>, or null when there are no
        /// blocked areas (so nothing changes without them).
        /// </summary>
        /// <param name="filter">Only the areas it accepts count (for example the ones that keep rivers out). Null: every area.</param>
        /// <returns>One flag per sample, or null.</returns>
        public bool[] BlockedMask(System.Func<BlockedArea, bool> filter = null)
        {
            if (BlockedAreas.Count == 0)
                return null;

            var mask = new bool[Resolution * Resolution];
            foreach (var blocked in BlockedAreas)
            {
                if (blocked == null || !blocked.Enabled || (filter != null && !filter(blocked)))
                    continue;

                CellBounds(blocked.Area, 0f, out var minX, out var maxX, out var minY, out var maxY);
                for (var y = minY; y <= maxY; y++)
                for (var x = minX; x <= maxX; x++)
                {
                    if (blocked.Area.Contains(OffsetFromCenter(x, y)))
                        mask[y * Resolution + x] = true;
                }
            }

            return mask;
        }

        /// <summary>Whether heightmap sample (<paramref name="x"/>, <paramref name="y"/>) is inside any blocked area's shape.</summary>
        /// <param name="x">Column of the sample.</param>
        /// <param name="y">Row of the sample.</param>
        /// <returns>True when a blocked area covers it.</returns>
        public bool IsBlocked(int x, int y)
        {
            if (BlockedAreas.Count == 0)
                return false;

            var offset = OffsetFromCenter(x, y);
            foreach (var blocked in BlockedAreas)
            {
                if (blocked != null && blocked.Enabled && blocked.Area.Contains(offset))
                    return true;
            }

            return false;
        }

        /// <summary>Samples per side of the heightmap.</summary>
        public int Resolution { get; }

        /// <summary>World size of the terrain, in meters (X and Z are the ground, Y is the maximum height).</summary>
        public Vector3 Size { get; }

        /// <summary>
        /// Sea level as a fraction of the terrain's height (0-1). It is the water line, for layers that decide something
        /// by what is above or below water (where rivers end, for example). Layers must not derive the terrain's heights
        /// from it: changing the sea level must never move the terrain.
        /// </summary>
        public float SeaLevel { get; }

        /// <summary>Position of heightmap sample <paramref name="index"/> across the terrain, from 0 to 1.</summary>
        /// <param name="index">A column or row.</param>
        /// <returns>The position, from 0 to 1.</returns>
        public float Normalized(int index) => index / (float)(Resolution - 1);

        /// <summary>World distance (meters) along X from the terrain's corner to heightmap column <paramref name="x"/>.</summary>
        /// <param name="x">A column.</param>
        /// <returns>Meters along X.</returns>
        public float WorldX(int x) => Normalized(x) * Size.x;

        /// <summary>World distance (meters) along Z from the terrain's corner to heightmap row <paramref name="y"/>.</summary>
        /// <param name="y">A row.</param>
        /// <returns>Meters along Z.</returns>
        public float WorldZ(int y) => Normalized(y) * Size.z;
    }
}
