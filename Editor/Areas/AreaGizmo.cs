using FuahGames.LevelDesignerPro.Areas;
using FuahGames.LevelDesignerPro.Editor.Placement;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Editor.Areas
{
    /// <summary>
    /// Draws the engine's blocked areas in the Scene view (a translucent shape at the height the ground is flattened to, with
    /// its soft edge and a name) and lets you drag the selected one: its center, and its radius or width and depth. Called from
    /// the engine Inspector's <c>OnSceneGUI</c>, so it shows while the engine is selected. The maths is in plain helpers.
    /// </summary>
    internal static class AreaGizmo
    {
        /// <summary>The colors an area is drawn with.</summary>
        internal readonly struct Palette
        {
            public readonly Color Fill, SelectedFill, Outline, FeatherLine;

            public Palette(Color outline)
            {
                Outline = outline;
                Fill = new Color(outline.r, outline.g, outline.b, 0.18f);
                SelectedFill = new Color(outline.r, outline.g, outline.b, 0.3f);
                FeatherLine = new Color(outline.r, outline.g, outline.b, 0.45f);
            }
        }

        // Blocked areas are red-orange; layers' areas of effect are blue, so the two are never mixed up.
        internal static readonly Palette BlockedPalette = new Palette(new Color(1f, 0.4f, 0.3f, 1f));
        internal static readonly Palette DisabledPalette = new Palette(new Color(0.65f, 0.65f, 0.65f, 0.7f));
        internal static readonly Palette LayerPalette = new Palette(new Color(0.3f, 0.7f, 1f, 1f));

        /// <summary>World position of the middle of the terrain, the origin areas are measured from. False without a terrain.</summary>
        internal static bool TryGetOrigin(LevelDesignerEngine engine, out Vector3 origin, out Vector3 size)
        {
            origin = default;
            size = default;
            if (engine == null || engine.Terrain == null || engine.Terrain.terrainData == null)
                return false;

            size = engine.Terrain.terrainData.size;
            origin = engine.Terrain.transform.position + size * 0.5f;
            return true;
        }

        /// <summary>
        /// World Y of the plane the area is drawn at: the height the terrain is flattened to, or, for an area that doesn't
        /// flatten, the height of the terrain at its center.
        /// </summary>
        internal static float PlaneY(LevelDesignerEngine engine, BlockedArea blocked)
        {
            var terrain = engine.Terrain;
            if (blocked.FlattensTerrain)
                return terrain.transform.position.y + blocked.Height * terrain.terrainData.size.y;

            var middle = terrain.transform.position + terrain.terrainData.size * 0.5f;
            return terrain.transform.position.y + terrain.SampleHeight(new Vector3(middle.x + blocked.Area.Center.x, 0f, middle.z + blocked.Area.Center.y));
        }

        /// <summary>The box around an area and its feather on its plane, for framing it in the Scene view. False without a terrain.</summary>
        internal static bool TryGetBounds(LevelDesignerEngine engine, BlockedArea blocked, out Bounds bounds)
        {
            bounds = default;
            if (blocked == null || !TryGetOrigin(engine, out var origin, out _))
                return false;

            var area = blocked.Area;
            var half = area.Shape == AreaShape.Circle ? new Vector2(area.Radius, area.Radius) : area.Size * 0.5f;
            half += new Vector2(area.Feather, area.Feather);
            bounds = new Bounds(ToWorld(origin, PlaneY(engine, blocked), area.Center), new Vector3(half.x * 2f, 1f, half.y * 2f));
            return true;
        }

        /// <summary>World position of a point of the area given as an offset in meters from the terrain's center.</summary>
        internal static Vector3 ToWorld(Vector3 origin, float y, Vector2 offset) => new Vector3(origin.x + offset.x, y, origin.z + offset.y);

        /// <summary>The offset in meters from the terrain's center of a world position.</summary>
        internal static Vector2 ToOffset(Vector3 origin, Vector3 world) => new Vector2(world.x - origin.x, world.z - origin.z);

        /// <summary>Corners of a rectangle area on the XZ plane at height <paramref name="y"/>, optionally grown by <paramref name="grow"/> meters.</summary>
        internal static Vector3[] Corners(Vector3 origin, float y, Area area, float grow = 0f)
        {
            var half = area.Size * 0.5f + new Vector2(grow, grow);
            var c = area.Center;
            return new[]
            {
                ToWorld(origin, y, c + new Vector2(-half.x, -half.y)),
                ToWorld(origin, y, c + new Vector2(-half.x, half.y)),
                ToWorld(origin, y, c + new Vector2(half.x, half.y)),
                ToWorld(origin, y, c + new Vector2(half.x, -half.y)),
            };
        }

        internal static bool HandlesVisible => ToolManager.activeToolType != typeof(PlacementTool);

        /// <summary>
        /// Draws every blocked area of <paramref name="engine"/>, and handles for the one at <paramref name="selectedIndex"/>
        /// when <paramref name="editable"/> (and the placement tool, which grabs clicks, isn't active).
        /// </summary>
        public static void Draw(LevelDesignerEngine engine, int selectedIndex, bool editable)
        {
            if (!TryGetOrigin(engine, out var origin, out _))
                return;

            var previousColor = Handles.color;
            var previousZTest = Handles.zTest;
            try
            {
                Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
                for (var i = 0; i < engine.BlockedAreas.Count; i++)
                {
                    var blocked = engine.BlockedAreas[i];
                    if (blocked == null)
                        continue;

                    var selected = i == selectedIndex;
                    DrawShape(engine, origin, blocked, selected);
                    if (selected && editable && HandlesVisible)
                        DrawHandles(engine, origin, i, blocked);
                }
            }
            finally
            {
                Handles.color = previousColor;
                Handles.zTest = previousZTest;
            }
        }

        private static void DrawShape(LevelDesignerEngine engine, Vector3 origin, BlockedArea blocked, bool selected)
        {
            var label = !blocked.Enabled ? $"{blocked.Name}  (off)"
                : blocked.FlattensTerrain ? $"{blocked.Name}  ({blocked.Height * engine.Terrain.terrainData.size.y:0.#} m)"
                : $"{blocked.Name}  (not flattened)";
            var palette = blocked.Enabled ? BlockedPalette : DisabledPalette;
            DrawArea(blocked.Area, origin, PlaneY(engine, blocked), palette, label, selected);
        }

        /// <summary>
        /// Draws an area as a translucent shape on the plane at height <paramref name="y"/>, with its feather outline and a label.
        /// Used for blocked areas and for layers' areas of effect.
        /// </summary>
        internal static void DrawArea(Area area, Vector3 origin, float y, Palette palette, string label, bool selected)
        {
            var previousColor = Handles.color;
            var previousZTest = Handles.zTest;
            try
            {
                Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
                var center = ToWorld(origin, y, area.Center);
                var fill = selected ? palette.SelectedFill : palette.Fill;

                if (area.Shape == AreaShape.Circle)
                {
                    Handles.color = fill;
                    Handles.DrawSolidDisc(center, Vector3.up, area.Radius);
                    Handles.color = palette.Outline;
                    Handles.DrawWireDisc(center, Vector3.up, area.Radius, selected ? 3f : 2f);
                    if (area.Feather > 0f)
                    {
                        Handles.color = palette.FeatherLine;
                        Handles.DrawWireDisc(center, Vector3.up, area.Radius + area.Feather, 1f);
                    }
                }
                else
                {
                    Handles.DrawSolidRectangleWithOutline(Corners(origin, y, area), fill, palette.Outline);
                    if (area.Feather > 0f)
                    {
                        Handles.color = palette.FeatherLine;
                        var grown = Corners(origin, y, area, area.Feather);
                        for (var i = 0; i < 4; i++)
                            Handles.DrawLine(grown[i], grown[(i + 1) % 4]);
                    }
                }

                Handles.color = Color.white;
                Handles.Label(center, label, new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = Color.white }, alignment = TextAnchor.MiddleCenter });
            }
            finally
            {
                Handles.color = previousColor;
                Handles.zTest = previousZTest;
            }
        }

        private static void DrawHandles(LevelDesignerEngine engine, Vector3 origin, int index, BlockedArea blocked)
        {
            DrawAreaHandles(blocked.Area, origin, PlaneY(engine, blocked), engine, "Blocked Area");
        }

        /// <summary>
        /// Handles to drag an area: its center on the ground plane, and its radius (circle) or width and depth (rectangle).
        /// Every change is recorded for Undo on <paramref name="undoTarget"/> (the object that owns the area).
        /// </summary>
        internal static void DrawAreaHandles(Area area, Vector3 origin, float y, Object undoTarget, string undoName)
        {
            var previousColor = Handles.color;
            var previousZTest = Handles.zTest;
            try
            {
                Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
                var center = ToWorld(origin, y, area.Center);
                var handleSize = HandleUtility.GetHandleSize(center) * 0.12f;
                Handles.color = Color.white;

                // Center: drag it on the ground plane.
                EditorGUI.BeginChangeCheck();
                var moved = Handles.Slider2D(center, Vector3.up, Vector3.right, Vector3.forward, handleSize, Handles.CircleHandleCap, Vector2.zero);
                if (EditorGUI.EndChangeCheck())
                    ChangeCenter(undoTarget, area, ToOffset(origin, moved), "Move " + undoName);

                if (area.Shape == AreaShape.Circle)
                {
                    var edge = center + Vector3.right * area.Radius;
                    EditorGUI.BeginChangeCheck();
                    var dragged = Handles.Slider(edge, Vector3.right, HandleUtility.GetHandleSize(edge) * 0.1f, Handles.CubeHandleCap, 0f);
                    if (EditorGUI.EndChangeCheck())
                        ChangeRadius(undoTarget, area, dragged.x - center.x, "Resize " + undoName);
                }
                else
                {
                    var halfX = center + Vector3.right * (area.Size.x * 0.5f);
                    var halfZ = center + Vector3.forward * (area.Size.y * 0.5f);
                    EditorGUI.BeginChangeCheck();
                    var draggedX = Handles.Slider(halfX, Vector3.right, HandleUtility.GetHandleSize(halfX) * 0.1f, Handles.CubeHandleCap, 0f);
                    var draggedZ = Handles.Slider(halfZ, Vector3.forward, HandleUtility.GetHandleSize(halfZ) * 0.1f, Handles.CubeHandleCap, 0f);
                    if (EditorGUI.EndChangeCheck())
                        ChangeSize(undoTarget, area, new Vector2((draggedX.x - center.x) * 2f, (draggedZ.z - center.z) * 2f), "Resize " + undoName);
                }
            }
            finally
            {
                Handles.color = previousColor;
                Handles.zTest = previousZTest;
            }
        }

        internal static void SetCenter(LevelDesignerEngine engine, int index, Vector2 offset) =>
            ChangeCenter(engine, engine.BlockedAreas[index].Area, offset, "Move Blocked Area");

        internal static void SetRadius(LevelDesignerEngine engine, int index, float radius) =>
            ChangeRadius(engine, engine.BlockedAreas[index].Area, radius, "Resize Blocked Area");

        internal static void SetSize(LevelDesignerEngine engine, int index, Vector2 size) =>
            ChangeSize(engine, engine.BlockedAreas[index].Area, size, "Resize Blocked Area");

        // The changes skip no-ops, so a handle that didn't move records nothing.
        internal static void ChangeCenter(Object owner, Area area, Vector2 offset, string undoName)
        {
            if (area.Center == offset)
                return;
            Undo.RecordObject(owner, undoName);
            area.Center = offset;
            EditorUtility.SetDirty(owner);
        }

        internal static void ChangeRadius(Object owner, Area area, float radius, string undoName)
        {
            if (Mathf.Approximately(area.Radius, Mathf.Max(0f, radius)))
                return;
            Undo.RecordObject(owner, undoName);
            area.Radius = radius;
            EditorUtility.SetDirty(owner);
        }

        internal static void ChangeSize(Object owner, Area area, Vector2 size, string undoName)
        {
            if (area.Size == new Vector2(Mathf.Max(0f, size.x), Mathf.Max(0f, size.y)))
                return;
            Undo.RecordObject(owner, undoName);
            area.Size = size;
            EditorUtility.SetDirty(owner);
        }
    }
}
