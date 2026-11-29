using System;
using System.Collections.Generic;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Placement
{
    /// <summary>
    /// Poisson disc sampling: random points that are never closer than a minimum distance to each other,
    /// so they look evenly spread without forming a grid or clumping.
    /// </summary>
    /// <remarks>
    /// Uses Bridson's algorithm ("Fast Poisson Disk Sampling in Arbitrary Dimensions", 2007): a background grid
    /// with cells of <c>minDistance / sqrt(2)</c> holds at most one point each, so checking a candidate only
    /// looks at nearby cells, and the whole fill runs in O(N) for N points.
    /// </remarks>
    public static class PoissonDisc
    {
        /// <summary>Candidates tried around each active point before it's retired; Bridson's recommended value.</summary>
        public const int CandidatesPerPoint = 30;

        /// <summary>Upper bound on the points of one fill, so extreme radius/distance ratios can't stall the Editor.</summary>
        public const int MaxPoints = 100000;

        /// <summary>
        /// Fills a disc of <paramref name="radius"/> centred on the origin with points at least
        /// <paramref name="minDistance"/> apart. The result depends only on the inputs and <paramref name="random"/>'s seed.
        /// </summary>
        /// <param name="radius">Radius of the disc, greater than 0.</param>
        /// <param name="minDistance">Smallest distance between two points, greater than 0.</param>
        /// <param name="random">Source of randomness.</param>
        /// <returns>The points, relative to the center of the disc.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> or <paramref name="minDistance"/> is
        /// 0 or less.</exception>
        public static List<Vector2> SampleDisc(float radius, float minDistance, SeededRandom random)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));
            if (radius <= 0f)
                throw new ArgumentOutOfRangeException(nameof(radius), "The radius must be greater than 0.");
            if (minDistance <= 0f)
                throw new ArgumentOutOfRangeException(nameof(minDistance), "The minimum distance must be greater than 0.");

            var cellSize = minDistance / Mathf.Sqrt(2f);
            var gridWidth = Mathf.Max(1, Mathf.CeilToInt(2f * radius / cellSize));
            var grid = new int[gridWidth * gridWidth];
            for (var i = 0; i < grid.Length; i++)
                grid[i] = -1;

            var points = new List<Vector2>();
            var active = new List<int>();
            var minDistanceSquared = minDistance * minDistance;

            int Cell(float coordinate) => Mathf.Clamp((int)((coordinate + radius) / cellSize), 0, gridWidth - 1);

            bool IsFarEnough(Vector2 candidate)
            {
                var cx = Cell(candidate.x);
                var cy = Cell(candidate.y);
                // A point closer than minDistance can be at most two cells away.
                for (var y = Mathf.Max(0, cy - 2); y <= Mathf.Min(gridWidth - 1, cy + 2); y++)
                {
                    for (var x = Mathf.Max(0, cx - 2); x <= Mathf.Min(gridWidth - 1, cx + 2); x++)
                    {
                        var index = grid[y * gridWidth + x];
                        if (index >= 0 && (points[index] - candidate).sqrMagnitude < minDistanceSquared)
                            return false;
                    }
                }

                return true;
            }

            void Add(Vector2 point)
            {
                grid[Cell(point.y) * gridWidth + Cell(point.x)] = points.Count;
                active.Add(points.Count);
                points.Add(point);
            }

            Add(random.InsideUnitCircle() * radius);

            while (active.Count > 0 && points.Count < MaxPoints)
            {
                var activeIndex = (int)(random.NextFloat() * active.Count);
                var origin = points[active[activeIndex]];
                var found = false;

                for (var attempt = 0; attempt < CandidatesPerPoint; attempt++)
                {
                    // A random point in the annulus between minDistance and twice minDistance around the active point.
                    var angle = random.NextFloat() * 2f * Mathf.PI;
                    var distance = minDistance * (1f + random.NextFloat());
                    var candidate = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;

                    if (candidate.sqrMagnitude > radius * radius || !IsFarEnough(candidate))
                        continue;

                    Add(candidate);
                    found = true;
                    break;
                }

                if (!found)
                {
                    // Retire the point: swap it with the last active one and drop it.
                    active[activeIndex] = active[active.Count - 1];
                    active.RemoveAt(active.Count - 1);
                }
            }

            return points;
        }

        /// <summary>
        /// Shuffles <paramref name="points"/> in place with <paramref name="random"/> (Fisher–Yates), so taking the first
        /// N points gives an evenly spread random subset of the fill.
        /// </summary>
        /// <param name="points">The list to reorder.</param>
        /// <param name="random">Source of randomness.</param>
        /// <exception cref="ArgumentNullException"><paramref name="points"/> or <paramref name="random"/> is
        /// null.</exception>
        public static void Shuffle(List<Vector2> points, SeededRandom random)
        {
            if (points == null)
                throw new ArgumentNullException(nameof(points));
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            for (var i = points.Count - 1; i > 0; i--)
            {
                var j = Mathf.Min(i, (int)(random.NextFloat() * (i + 1)));
                (points[i], points[j]) = (points[j], points[i]);
            }
        }
    }
}
