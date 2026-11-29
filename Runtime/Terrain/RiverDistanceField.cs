using System.Collections.Generic;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// How far every cell of a map is from the nearest river, for texture rules that paint along the water. Plain C#,
    /// shared by the managed and the Burst texture paths so both see the same distances.
    /// </summary>
    internal static class RiverDistanceField
    {
        /// <summary>
        /// Distance in meters from each cell centre to the nearest river centre line, <c>[row * resolution + column]</c>.
        /// Cells further than <paramref name="reach"/> from every river hold <see cref="float.MaxValue"/>.
        /// </summary>
        public static float[] Compute(IReadOnlyList<River> rivers, int resolution, Vector3 size, float reach)
        {
            var field = new float[resolution * resolution];
            for (var i = 0; i < field.Length; i++)
                field[i] = float.MaxValue;
            if (rivers == null)
                return field;

            var cellX = size.x / (resolution - 1f);
            var cellZ = size.z / (resolution - 1f);
            foreach (var river in rivers)
            {
                var points = river.Points;
                for (var i = 0; i < points.Count - 1; i++)
                {
                    var p = new Vector2(points[i].x, points[i].z);
                    var q = new Vector2(points[i + 1].x, points[i + 1].z);
                    var minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(p.x, q.x) - reach) / cellX));
                    var maxX = Mathf.Min(resolution - 1, Mathf.CeilToInt((Mathf.Max(p.x, q.x) + reach) / cellX));
                    var minY = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(p.y, q.y) - reach) / cellZ));
                    var maxY = Mathf.Min(resolution - 1, Mathf.CeilToInt((Mathf.Max(p.y, q.y) + reach) / cellZ));
                    var along = q - p;
                    var lengthSquared = along.sqrMagnitude;

                    for (var y = minY; y <= maxY; y++)
                    for (var x = minX; x <= maxX; x++)
                    {
                        var c = new Vector2(x * cellX, y * cellZ);
                        var s = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(c - p, along) / lengthSquared) : 0f;
                        var distance = (c - (p + along * s)).magnitude;
                        var index = y * resolution + x;
                        if (distance < field[index])
                            field[index] = distance;
                    }
                }
            }

            return field;
        }
    }
}
