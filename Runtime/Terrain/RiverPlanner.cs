using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// The sequential part of <see cref="RiverLayer"/>: choosing sources, tracing each river downhill, ending rivers in
    /// lakes, and turning the paths into smooth channel segments. It is plain C# shared by the managed and the Burst paths
    /// (tracing is cheap and inherently sequential), so both draw the same random numbers and carve the same rivers.
    /// </summary>
    internal static class RiverPlanner
    {
        // A basin bigger than this many cells is not searched any further: it simply becomes a lake.
        internal const int MaxLakeCells = 60000;

        // How many random candidates compete for each source (the highest wins).
        internal const int SourceCandidates = 4;

        internal readonly struct Settings
        {
            public readonly int Count;
            public readonly float SourceMinHeight, MouthHeight, Width, Depth, Meander, MinLength, MinLakeDepth;
            public readonly bool StartAtTop;

            public Settings(int count, float sourceMinHeight, float mouthHeight, float width, float depth, float meander, float minLength, float minLakeDepth, bool startAtTop = false)
            {
                StartAtTop = startAtTop;
                Count = count;
                SourceMinHeight = sourceMinHeight;
                MouthHeight = mouthHeight;
                Width = width;
                Depth = depth;
                Meander = meander;
                MinLength = minLength;
                MinLakeDepth = minLakeDepth;
            }
        }

        internal sealed class Plan
        {
            public readonly List<River> Rivers = new List<River>();
            public readonly List<Lake> Lakes = new List<Lake>();
            // One entry per channel segment: (start x, start z, end x, end z) and (bed level at start, bed level at end,
            // half width at start, half width at end), all in meters.
            public readonly List<float4> SegmentsA = new List<float4>();
            public readonly List<float4> SegmentsB = new List<float4>();
        }

        // A basin a river ran into. It becomes a lake only when that river is kept (a river that is dropped for being too
        // short leaves nothing behind).
        private sealed class PendingLake
        {
            public Lake Lake;
            public List<int> Cells;
        }

        /// <param name="map">Normalized heights, flat, row after row.</param>
        /// <param name="blocked">Cells inside a blocked area (or null): they hold no sources and rivers don't run through them.</param>
        /// <param name="sourceCells">Cells where a source may be (or null: anywhere). A layer limited to an area keeps its sources inside it.</param>
        public static Plan Build(float[] map, int resolution, Vector3 size, Settings settings, SeededRandom random, bool[] blocked = null, bool[] sourceCells = null)
        {
            var plan = new Plan();
            if (settings.Count <= 0)
                return plan;

            var cell = size.x / (resolution - 1f);
            var sizeY = size.y;

            var highest = 0f;
            foreach (var h in map)
                highest = Mathf.Max(highest, h);
            if (highest <= settings.MouthHeight)
                return plan;

            // Sources: cells above the line that runs from the mouth up to the highest point.
            var line = settings.MouthHeight + settings.SourceMinHeight * (highest - settings.MouthHeight);
            var eligible = new List<int>();
            for (var y = 1; y < resolution - 1; y++)
            for (var x = 1; x < resolution - 1; x++)
            {
                if (map[y * resolution + x] >= line && (blocked == null || !blocked[y * resolution + x]) && (sourceCells == null || sourceCells[y * resolution + x]))
                    eligible.Add(y * resolution + x);
            }

            if (eligible.Count == 0)
                return plan;

            var riverOf = new int[map.Length];
            var lakeOf = new int[map.Length];
            for (var i = 0; i < map.Length; i++)
            {
                riverOf[i] = -1;
                lakeOf[i] = -1;
            }

            // Every attempt draws one number; rivers that come out too short are dropped and another source is tried.
            var paths = new List<List<int>>();
            var ends = new List<RiverEnd>();
            var attempts = settings.Count * 10 + 10;
            for (var attempt = 0; attempt < attempts && paths.Count < settings.Count; attempt++)
            {
                // The highest of a few random candidates: most of the ground above the line is low, so a uniform pick
                // would start most rivers near the coast, where they are short.
                var source = eligible[(int)(random.NextUInt() % (uint)eligible.Count)];
                for (var candidate = 1; candidate < SourceCandidates; candidate++)
                {
                    var other = eligible[(int)(random.NextUInt() % (uint)eligible.Count)];
                    if (map[other] > map[source])
                        source = other;
                }

                if (riverOf[source] >= 0 || lakeOf[source] >= 0)
                    continue;

                if (!Trace(map, resolution, size, settings, source, riverOf, lakeOf, blocked, out var path, out var end, out var pending))
                    continue;

                if (settings.StartAtTop)
                    path.InsertRange(0, ClimbToTop(map, resolution, source, riverOf, lakeOf, blocked, path));

                var length = PathLength(path, resolution) * cell;
                if (length < settings.MinLength)
                    continue;

                var id = paths.Count;
                foreach (var index in path)
                    riverOf[index] = id;
                if (pending != null)
                {
                    foreach (var c in pending.Cells)
                        lakeOf[c] = plan.Lakes.Count;
                    plan.Lakes.Add(pending.Lake);
                }

                paths.Add(path);
                ends.Add(end);
            }

            // Channels: smooth the paths, bend them, and work out the bed.
            var noise = new GradientNoise(random);
            for (var id = 0; id < paths.Count; id++)
                AddRiver(plan, map, resolution, size, settings, paths[id], ends[id], id, noise);

            return plan;
        }

        private static float PathLength(List<int> path, int resolution)
        {
            var length = 0f;
            for (var i = 1; i < path.Count; i++)
            {
                var dx = path[i] % resolution - path[i - 1] % resolution;
                var dy = path[i] / resolution - path[i - 1] / resolution;
                length += Mathf.Sqrt(dx * dx + dy * dy);
            }

            return length;
        }

        // Follows the steepest way down from the source. Returns false when the river can't be traced.
        private static bool Trace(float[] map, int resolution, Vector3 size, Settings settings, int source, int[] riverOf, int[] lakeOf, bool[] blocked, out List<int> path, out RiverEnd end, out PendingLake pending)
        {
            path = new List<int>();
            pending = null;
            end = RiverEnd.Mouth;
            var visited = new HashSet<int>();
            var current = source;
            var maxSteps = resolution * resolution;

            for (var step = 0; step < maxSteps; step++)
            {
                path.Add(current);
                visited.Add(current);
                var x = current % resolution;
                var y = current / resolution;

                if (step > 0 && riverOf[current] >= 0)
                {
                    end = RiverEnd.Joined;
                    return true;
                }

                if (lakeOf[current] >= 0)
                {
                    end = RiverEnd.Lake;
                    return true;
                }

                if (map[current] <= settings.MouthHeight)
                {
                    end = RiverEnd.Mouth;
                    return true;
                }

                if (x == 0 || y == 0 || x == resolution - 1 || y == resolution - 1)
                {
                    end = RiverEnd.Edge;
                    return true;
                }

                // The steepest way down over the eight neighbours.
                var best = -1;
                var bestSlope = 0f;
                var downhillIsBlocked = false;
                for (var d = 0; d < 8; d++)
                {
                    ThermalErosionLayer.Direction(d, out var dx, out var dy, out var distance);
                    var neighbour = (y + dy) * resolution + x + dx;
                    var slope = (map[current] - map[neighbour]) / distance;
                    if (slope <= 0f)
                        continue;

                    // Rivers don't run into a blocked area: they take the next best way down.
                    if (blocked != null && blocked[neighbour])
                    {
                        downhillIsBlocked = true;
                        continue;
                    }

                    if (slope > bestSlope)
                    {
                        bestSlope = slope;
                        best = neighbour;
                    }
                }

                if (best >= 0)
                {
                    current = best;
                    continue;
                }

                // Every way down leads into a blocked area: the river stops here.
                if (downhillIsBlocked)
                {
                    end = RiverEnd.Blocked;
                    return true;
                }

                // A pit: no way down. Fill it up to where it spills.
                var spill = FindSpill(map, resolution, current, blocked, out var level, out var inside, out var parents);
                var depthMeters = (level - map[current]) * size.y;
                if (spill >= 0 && depthMeters < settings.MinLakeDepth)
                {
                    // Shallow: a dent in the ground, not a lake. The river crosses it.
                    var crossing = new List<int>();
                    for (var c = spill; c != current; c = parents[c])
                        crossing.Add(c);
                    crossing.Reverse();
                    var loops = false;
                    foreach (var c in crossing)
                        loops |= visited.Contains(c);
                    if (loops)
                        return false;

                    for (var i = 0; i < crossing.Count - 1; i++)
                    {
                        path.Add(crossing[i]);
                        visited.Add(crossing[i]);
                    }

                    current = spill;
                    continue;
                }

                // Deep (or too big to search): the river ends in a lake.
                float sumX = 0f, sumZ = 0f;
                var cell = size.x / (resolution - 1f);
                foreach (var c in inside)
                {
                    sumX += c % resolution;
                    sumZ += c / resolution;
                }

                pending = new PendingLake
                {
                    Lake = new Lake(new Vector2(sumX / inside.Count * cell, sumZ / inside.Count * cell), level * size.y, inside.Count * cell * cell),
                    Cells = new List<int>(inside),
                };
                end = RiverEnd.Lake;
                return true;
            }

            return false;
        }

        // The way up from a source to the top of its hill (a peak, or the rim of a crater): the steepest way up until no
        // neighbour is higher, without crossing another river, a lake, a blocked area or the river's own path. Returned
        // from the top down to the cell before the source.
        private static List<int> ClimbToTop(float[] map, int resolution, int source, int[] riverOf, int[] lakeOf, bool[] blocked, List<int> path)
        {
            var taken = new HashSet<int>(path);
            var climb = new List<int>();
            var current = source;
            while (true)
            {
                var x = current % resolution;
                var y = current / resolution;
                if (x == 0 || y == 0 || x == resolution - 1 || y == resolution - 1)
                    break;

                var best = -1;
                var bestSlope = 0f;
                for (var d = 0; d < 8; d++)
                {
                    ThermalErosionLayer.Direction(d, out var dx, out var dy, out var distance);
                    var neighbour = (y + dy) * resolution + x + dx;
                    var slope = (map[neighbour] - map[current]) / distance;
                    if (slope <= bestSlope || taken.Contains(neighbour) || riverOf[neighbour] >= 0 || lakeOf[neighbour] >= 0 || (blocked != null && blocked[neighbour]))
                        continue;
                    bestSlope = slope;
                    best = neighbour;
                }

                if (best < 0)
                    break;

                climb.Add(best);
                taken.Add(best);
                current = best;
            }

            climb.Reverse();
            return climb;
        }

        // Floods the basin around a pit until the water finds a way out. Returns the first cell lower than the water (or an
        // edge cell), or -1 when the basin grew past MaxLakeCells. `parents` links every cell reached back towards the pit.
        private static int FindSpill(float[] map, int resolution, int pit, bool[] blocked, out float level, out HashSet<int> inside, out Dictionary<int, int> parents)
        {
            level = map[pit];
            var basin = new HashSet<int> { pit };
            var from = new Dictionary<int, int>();
            inside = basin;
            parents = from;
            var water = level;
            var heap = new MinHeap();

            void Push(int cellFrom)
            {
                var x = cellFrom % resolution;
                var y = cellFrom / resolution;
                for (var d = 0; d < 8; d++)
                {
                    ThermalErosionLayer.Direction(d, out var dx, out var dy, out _);
                    var nx = x + dx;
                    var ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= resolution || ny >= resolution)
                        continue;

                    var n = ny * resolution + nx;
                    if (basin.Contains(n) || from.ContainsKey(n) || (blocked != null && blocked[n]))
                        continue;
                    from[n] = cellFrom;
                    heap.Push(map[n], n);
                }
            }

            Push(pit);
            while (heap.Count > 0 && basin.Count < MaxLakeCells)
            {
                var f = heap.Pop(out var height);
                if (height > water)
                    water = height;

                // The water surface is at `level`: anything lower than it next to the basin is a way out.
                if (height < water)
                {
                    level = water;
                    return f;
                }

                basin.Add(f);
                var fx = f % resolution;
                var fy = f / resolution;
                if (fx == 0 || fy == 0 || fx == resolution - 1 || fy == resolution - 1)
                {
                    level = water;
                    return f;
                }
                Push(f);
            }

            level = water;
            return -1;
        }

        // Turns a cell path into a smooth, slightly bent channel with a bed that never rises downstream.
        private static void AddRiver(Plan plan, float[] map, int resolution, Vector3 size, Settings settings, List<int> path, RiverEnd end, int id, GradientNoise noise)
        {
            var cell = size.x / (resolution - 1f);

            var points = new List<Vector2>(path.Count);
            foreach (var index in path)
                points.Add(new Vector2(index % resolution * cell, index / resolution * cell));

            // Chaikin corner cutting (twice) removes the staircase of the grid and keeps the ends where they are.
            for (var pass = 0; pass < 2 && points.Count > 2; pass++)
            {
                var cut = new List<Vector2>(points.Count * 2) { points[0] };
                for (var i = 0; i < points.Count - 1; i++)
                {
                    cut.Add(0.75f * points[i] + 0.25f * points[i + 1]);
                    cut.Add(0.25f * points[i] + 0.75f * points[i + 1]);
                }

                cut.Add(points[points.Count - 1]);
                points = cut;
            }

            // Arc length along the smoothed path.
            var arc = new float[points.Count];
            for (var i = 1; i < points.Count; i++)
                arc[i] = arc[i - 1] + Vector2.Distance(points[i], points[i - 1]);
            var total = arc[points.Count - 1];

            // Meander: a slow sideways wave, fading out at both ends so the river still starts and ends where it was traced.
            if (settings.Meander > 0f && points.Count > 2 && total > 0f)
            {
                var amplitude = settings.Meander * 3f * settings.Width;
                var wavelength = Mathf.Max(1f, 12f * settings.Width);
                var taper = Mathf.Max(1f, Mathf.Min(total * 0.5f, 4f * settings.Width));
                var bent = new Vector2[points.Count];
                for (var i = 0; i < points.Count; i++)
                {
                    var before = points[Mathf.Max(0, i - 1)];
                    var after = points[Mathf.Min(points.Count - 1, i + 1)];
                    var direction = (after - before).normalized;
                    var side = new Vector2(-direction.y, direction.x);
                    var wave = (noise.Sample(arc[i] / wavelength, id * 3.7f + 0.5f) - 0.5f) * 2f;
                    var fade = Mathf.SmoothStep(0f, 1f, Mathf.Min(arc[i], total - arc[i]) / taper);
                    bent[i] = points[i] + side * (wave * amplitude * fade);
                }

                for (var i = 0; i < points.Count; i++)
                    points[i] = bent[i];
            }

            // The bed: the lowest the ground has been so far along the river (so it never rises downstream), cut deeper
            // the further downstream, and a channel that widens a little towards the end.
            var world = new Vector3[points.Count];
            var level = new float[points.Count];
            var halfWidth = new float[points.Count];
            var bedTop = float.PositiveInfinity;
            for (var i = 0; i < points.Count; i++)
            {
                var t = total > 0f ? arc[i] / total : 0f;
                var ground = Sample(map, resolution, points[i].x / cell, points[i].y / cell) * size.y;
                bedTop = Mathf.Min(bedTop, ground);
                level[i] = bedTop - settings.Depth * Mathf.Lerp(0.6f, 1f, t);
                halfWidth[i] = 0.5f * settings.Width * Mathf.Lerp(0.7f, 1f, t);
                world[i] = new Vector3(points[i].x, level[i], points[i].y);
            }

            for (var i = 0; i < points.Count - 1; i++)
            {
                plan.SegmentsA.Add(new float4(points[i].x, points[i].y, points[i + 1].x, points[i + 1].y));
                plan.SegmentsB.Add(new float4(level[i], level[i + 1], halfWidth[i], halfWidth[i + 1]));
            }

            plan.Rivers.Add(new River(world, settings.Width, end, PathLength(path, resolution) * cell));
        }

        // Bilinear height at a position in cell coordinates.
        private static float Sample(float[] map, int resolution, float x, float y)
        {
            x = Mathf.Clamp(x, 0f, resolution - 1f);
            y = Mathf.Clamp(y, 0f, resolution - 1f);
            var x0 = Mathf.Min((int)x, resolution - 2);
            var y0 = Mathf.Min((int)y, resolution - 2);
            var fx = x - x0;
            var fy = y - y0;
            var bottom = Mathf.Lerp(map[y0 * resolution + x0], map[y0 * resolution + x0 + 1], fx);
            var top = Mathf.Lerp(map[(y0 + 1) * resolution + x0], map[(y0 + 1) * resolution + x0 + 1], fx);
            return Mathf.Lerp(bottom, top, fy);
        }

        // Smallest height first; ties by cell index, so the order never depends on insertion luck.
        private sealed class MinHeap
        {
            private readonly List<(float height, int cell)> items = new List<(float, int)>();

            public int Count => items.Count;

            public void Push(float height, int cell)
            {
                items.Add((height, cell));
                var i = items.Count - 1;
                while (i > 0)
                {
                    var parent = (i - 1) / 2;
                    if (!Less(items[i], items[parent]))
                        break;
                    (items[i], items[parent]) = (items[parent], items[i]);
                    i = parent;
                }
            }

            public int Pop(out float height)
            {
                var top = items[0];
                var last = items[items.Count - 1];
                items.RemoveAt(items.Count - 1);
                if (items.Count > 0)
                {
                    items[0] = last;
                    var i = 0;
                    while (true)
                    {
                        var left = 2 * i + 1;
                        var right = left + 1;
                        var smallest = i;
                        if (left < items.Count && Less(items[left], items[smallest]))
                            smallest = left;
                        if (right < items.Count && Less(items[right], items[smallest]))
                            smallest = right;
                        if (smallest == i)
                            break;
                        (items[i], items[smallest]) = (items[smallest], items[i]);
                        i = smallest;
                    }
                }

                height = top.height;
                return top.cell;
            }

            private static bool Less((float height, int cell) a, (float height, int cell) b) =>
                a.height < b.height || (a.height == b.height && a.cell < b.cell);
        }
    }
}
