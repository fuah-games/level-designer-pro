using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FuahGames.LevelDesignerPro.Terrains
{
    /// <summary>
    /// How <see cref="RiverSurface.Build(IReadOnlyList{River}, TerrainData, RiverSurfaceSettings)"/> shapes the strip
    /// along each river.
    /// </summary>
    [Serializable]
    public struct RiverSurfaceSettings
    {
        /// <summary>The settings a new River layer starts with.</summary>
        public static RiverSurfaceSettings Default => new RiverSurfaceSettings
        {
            WidthScale = 0.8f,
            HeightAboveGround = 0.3f,
            Spacing = 1f,
            SourceWidth = 0.4f,
            SourceTaperLength = 4f,
            EdgeNoiseScale = 3f,
        };

        /// <summary>Width of the strip as a fraction of the river's channel width.</summary>
        public float WidthScale;

        /// <summary>How far above the ground the strip lies, in meters.</summary>
        public float HeightAboveGround;

        /// <summary>
        /// Off (the default): the strip is level across, at most the ground in the middle plus the offset, like water
        /// filling a channel. On: every point across sits the offset above its own ground, so the strip lies over the
        /// channel's walls and tilts with a hillside, for lava or mud flowing down a slope, and banks don't hide it.
        /// </summary>
        public bool FollowGround;

        /// <summary>Distance between cross-sections along the river, in meters.</summary>
        public float Spacing;

        /// <summary>Width at the source, as a fraction of the full width: a river starts as a trickle.</summary>
        public float SourceWidth;

        /// <summary>Distance from the source over which the strip widens to its full width, in meters.</summary>
        public float SourceTaperLength;

        /// <summary>
        /// How much of each half of the strip fades out towards its edge (0-1): the green vertex color (Stylized Water's
        /// vertex color transparency) goes from 0 inside to 1 at the edge. 0 keeps a hard edge.
        /// </summary>
        public float EdgeSoftness;

        /// <summary>
        /// How uneven the edges are (0-1): each edge wanders in and out by up to this fraction of half the width, and the
        /// fade varies along the river, so the strip doesn't look like a ribbon with parallel sides.
        /// </summary>
        public float EdgeNoise;

        /// <summary>Length of the edges' bends along the river, in meters.</summary>
        public float EdgeNoiseScale;

        /// <summary>
        /// Foam at the edges (0-1), in the alpha vertex color (Stylized Water's vertex color foam): banks of foam on
        /// water, a cooled crust on lava. It fades to none in the middle of the strip.
        /// </summary>
        public float EdgeFoam;

        /// <summary>
        /// Distance before the river's end over which the strip fades out and gathers foam, in meters, so it melts into
        /// the sea or lake it flows into instead of ending in a straight cut. 0: no fade.
        /// </summary>
        public float EndFade;
    }

    /// <summary>
    /// Builds a surface mesh along rivers (water, lava, mud), to draw with a water or river shader. The strip follows the
    /// river's center line and lies on the final ground, so it fits whatever the layers after the river did. Across the
    /// channel it never rises above the ground at the middle plus the offset, so higher banks hide its edges and lower
    /// ground lets it hang down; with <see cref="RiverSurfaceSettings.FollowGround"/> it follows the ground across too.
    /// </summary>
    /// <remarks>
    /// Vertices are in the terrain's local space (meters from its corner): place the mesh at the terrain's position.
    /// UV0 is in meters: X across the strip (0 to its width), Y along it from the source, and Z the slope there (0 flat
    /// to 1 vertical), the same channel Stylized Water's River Modeler uses for its slope effects. Vertex colors follow
    /// Stylized Water's channels: red and blue are 0, green is transparency (the soft edges and the end fade) and alpha is
    /// foam (the edge foam). With every edge setting at 0 they are all black, which changes nothing in a water shader.
    /// </remarks>
    public static class RiverSurface
    {
        private const int Columns = 5;

        /// <summary>One mesh with a strip along every river, or null when there is nothing to build.</summary>
        /// <param name="rivers">The rivers, for example a <see cref="RiverLayer"/>'s <see cref="RiverLayer.LastRivers"/>.</param>
        /// <param name="terrain">The terrain the rivers were carved into, with its final heights.</param>
        /// <param name="settings">How to shape the strips.</param>
        /// <returns>The mesh in the terrain's local space, or null.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="terrain"/> is null or has no data.</exception>
        public static Mesh Build(IReadOnlyList<River> rivers, Terrain terrain, RiverSurfaceSettings settings)
        {
            if (terrain == null || terrain.terrainData == null)
                throw new ArgumentNullException(nameof(terrain));
            return Build(rivers, terrain.terrainData, settings);
        }

        /// <summary>One mesh with a strip along every river, from the heights of a terrain data, or null when there is
        /// nothing to build.</summary>
        /// <param name="rivers">The rivers, for example a <see cref="RiverLayer"/>'s <see cref="RiverLayer.LastRivers"/>.</param>
        /// <param name="data">The terrain data with the final heights.</param>
        /// <param name="settings">How to shape the strips.</param>
        /// <returns>The mesh in the terrain's local space, or null.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
        public static Mesh Build(IReadOnlyList<River> rivers, TerrainData data, RiverSurfaceSettings settings)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (rivers == null || rivers.Count == 0)
                return null;

            var vertices = new List<Vector3>();
            var uvs = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            foreach (var river in rivers)
                AddStrip(river, data, settings, vertices, uvs, colors, triangles);

            if (triangles.Count == 0)
                return null;

            var mesh = new Mesh { name = "River Surface" };
            if (vertices.Count > ushort.MaxValue)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddStrip(River river, TerrainData data, RiverSurfaceSettings settings, List<Vector3> vertices, List<Vector3> uvs, List<Color> colors, List<int> triangles)
        {
            var path = Resample(river.Points, Mathf.Max(0.1f, settings.Spacing));
            if (path.Count < 2)
                return;

            var fullWidth = river.Width * Mathf.Max(0f, settings.WidthScale);
            if (fullWidth <= 0f)
                return;

            var length = 0f;
            for (var i = 1; i < path.Count; i++)
                length += Vector2.Distance(path[i], path[i - 1]);

            var softness = Mathf.Clamp01(settings.EdgeSoftness);
            var noise = Mathf.Clamp01(settings.EdgeNoise);
            var noiseScale = Mathf.Max(0.1f, settings.EdgeNoiseScale);
            var foam = Mathf.Clamp01(settings.EdgeFoam);
            // Each river gets its own noise, from where it starts, so the same terrain always gives the same strips.
            var noiseOffset = Mathf.Repeat(path[0].x * 0.6173f + path[0].y * 0.3719f, 1000f);

            var first = vertices.Count;
            var distance = 0f;
            for (var i = 0; i < path.Count; i++)
            {
                if (i > 0)
                    distance += Vector2.Distance(path[i], path[i - 1]);

                var forward = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)];
                forward = forward.sqrMagnitude > 0f ? forward.normalized : Vector2.up;
                var side = new Vector2(forward.y, -forward.x);

                var taper = settings.SourceTaperLength > 0f ? Mathf.Clamp01(distance / settings.SourceTaperLength) : 1f;
                var width = fullWidth * Mathf.Lerp(Mathf.Clamp01(settings.SourceWidth), 1f, taper);

                // One noise per edge: how far it wanders out (+) or in (-), and how much of the fade is left inside.
                var along = distance / noiseScale + noiseOffset;
                var leftNoise = Mathf.Clamp01(Mathf.PerlinNoise(along, 3.1f)) * 2f - 1f;
                var rightNoise = Mathf.Clamp01(Mathf.PerlinNoise(along, 7.9f)) * 2f - 1f;
                var leftHalf = width * 0.5f * (1f + noise * leftNoise);
                var rightHalf = width * 0.5f * (1f + noise * rightNoise);
                var leftFade = noise * Mathf.Clamp01(Mathf.PerlinNoise(along, 11.3f)) * 0.5f;
                var rightFade = noise * Mathf.Clamp01(Mathf.PerlinNoise(along, 15.7f)) * 0.5f;

                var toEnd = length - distance;
                var end = settings.EndFade > 0f ? Mathf.Clamp01(1f - toEnd / settings.EndFade) : 0f;

                var middle = Ground(data, path[i]);
                var slope = Slope(data, path, i);
                for (var c = 0; c < Columns; c++)
                {
                    // Columns from the left edge: the edge, where the fade starts, the middle, where it starts, the edge.
                    // With soft edges the second and fourth columns sit where the fade begins, so it is a smooth ramp.
                    var offset = ColumnOffset(c, softness, leftHalf, rightHalf);
                    var point = path[i] + side * offset;
                    var ground = Ground(data, point);
                    var height = (settings.FollowGround ? ground : Mathf.Min(ground, middle)) + settings.HeightAboveGround;
                    vertices.Add(new Vector3(point.x, height, point.y));
                    uvs.Add(new Vector3(offset + leftHalf, distance, slope));

                    var edge = c == 0 || c == Columns - 1;
                    var inner = c == 1 || c == Columns - 2;
                    var transparency = softness <= 0f ? 0f : edge ? 1f : inner ? (c == 1 ? leftFade : rightFade) : 0f;
                    var edgeFoam = edge ? foam : inner ? foam * 0.5f : 0f;
                    colors.Add(new Color(0f, Mathf.Max(transparency, end), 0f, Mathf.Clamp01(Mathf.Max(edgeFoam, foam * end))));
                }

                if (i == 0)
                    continue;

                var previous = first + (i - 1) * Columns;
                var current = first + i * Columns;
                for (var c = 0; c < Columns - 1; c++)
                {
                    triangles.Add(previous + c);
                    triangles.Add(current + c);
                    triangles.Add(previous + c + 1);
                    triangles.Add(previous + c + 1);
                    triangles.Add(current + c);
                    triangles.Add(current + c + 1);
                }
            }
        }

        // Signed distance of a column from the center line: negative to the left. Evenly spaced without soft edges.
        private static float ColumnOffset(int column, float softness, float leftHalf, float rightHalf)
        {
            var inner = softness > 0f ? Mathf.Max(0.05f, 1f - softness) : 0.5f;
            switch (column)
            {
                case 0: return -leftHalf;
                case 1: return -leftHalf * inner;
                case 2: return 0f;
                case 3: return rightHalf * inner;
                default: return rightHalf;
            }
        }

        // The center line in XZ, one point every spacing meters, keeping both ends.
        private static List<Vector2> Resample(IReadOnlyList<Vector3> points, float spacing)
        {
            var result = new List<Vector2>();
            if (points == null || points.Count == 0)
                return result;

            result.Add(new Vector2(points[0].x, points[0].z));
            var carried = 0f;
            for (var i = 1; i < points.Count; i++)
            {
                var a = new Vector2(points[i - 1].x, points[i - 1].z);
                var b = new Vector2(points[i].x, points[i].z);
                var length = Vector2.Distance(a, b);
                var at = spacing - carried;
                while (at <= length)
                {
                    result.Add(Vector2.Lerp(a, b, at / length));
                    at += spacing;
                }

                carried = length - (at - spacing);
            }

            var last = points[points.Count - 1];
            var end = new Vector2(last.x, last.z);
            if (Vector2.Distance(result[result.Count - 1], end) > spacing * 0.25f)
                result.Add(end);
            return result;
        }

        private static float Ground(TerrainData data, Vector2 local)
        {
            var size = data.size;
            return data.GetInterpolatedHeight(Mathf.Clamp01(local.x / size.x), Mathf.Clamp01(local.y / size.z));
        }

        // How steep the river runs at a point: 0 flat, 1 vertical.
        private static float Slope(TerrainData data, List<Vector2> path, int i)
        {
            var a = path[Mathf.Max(i - 1, 0)];
            var b = path[Mathf.Min(i + 1, path.Count - 1)];
            var run = Vector2.Distance(a, b);
            if (run <= 0f)
                return 0f;
            var drop = Mathf.Abs(Ground(data, a) - Ground(data, b));
            return Mathf.Atan2(drop, run) / (Mathf.PI * 0.5f);
        }
    }
}
