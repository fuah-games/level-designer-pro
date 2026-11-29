using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// The last step of terrain generation: flattens the ground inside the engine's blocked areas to each area's height, with
    /// the area's soft edge. It runs once on the finished heights, so it is the same in the managed and the Burst mode, and
    /// it draws no random numbers.
    /// </summary>
    internal static class BlockedAreaFlattening
    {
        public static void Apply(float[,] heights, HeightContext context)
        {
            foreach (var blocked in context.BlockedAreas)
            {
                if (blocked == null || !blocked.Enabled || !blocked.FlattensTerrain)
                    continue;

                var area = blocked.Area;
                var target = blocked.Height;

                // Only the cells within the shape and its feather can change: skip the rest of the map.
                context.CellBounds(area, area.Feather, out var minX, out var maxX, out var minY, out var maxY);

                for (var y = minY; y <= maxY; y++)
                for (var x = minX; x <= maxX; x++)
                {
                    var influence = area.Influence(context.OffsetFromCenter(x, y));
                    if (influence > 0f)
                        heights[y, x] = Mathf.Lerp(heights[y, x], target, influence);
                }
            }
        }
    }
}
