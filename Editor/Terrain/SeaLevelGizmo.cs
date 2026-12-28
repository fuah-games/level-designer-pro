using FuahGames.LevelDesignerPro.Terrains;
using FuahGames.LevelDesignerPro.Editor.Placement;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_6000_6_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace FuahGames.LevelDesignerPro.Editor.Terrains
{
    /// <summary>
    /// Draws the profile's Sea Level in the Scene view while the engine is selected: a translucent plane at the water height
    /// over the whole terrain, with a label. The Sea Level is a fraction of the terrain's height, which is hard to picture;
    /// this shows where it actually is, and follows the slider as you change it.
    /// </summary>
    internal static class SeaLevelGizmo
    {
        private static readonly Color Face = new Color(0.15f, 0.5f, 0.95f, 0.28f);
        private static readonly Color Outline = new Color(0.4f, 0.75f, 1f, 0.95f);

        /// <summary>
        /// Where the water is for <paramref name="engine"/>: the terrain's corners at the sea's world height, and the label.
        /// False when the engine has no terrain or profile to draw it for.
        /// </summary>
        internal static bool TryGetPlane(LevelDesignerEngine engine, out Vector3 min, out Vector3 max, out string label)
        {
            min = max = default;
            label = null;
            if (engine == null || engine.Terrain == null || engine.Terrain.terrainData == null || engine.TerrainProfile == null)
                return false;

            var size = engine.Terrain.terrainData.size;
            var origin = engine.Terrain.transform.position;
            var y = TerrainGeneration.SeaLevelWorldY(engine);
            min = new Vector3(origin.x, y, origin.z);
            max = new Vector3(origin.x + size.x, y, origin.z + size.z);
            label = Label(engine.TerrainProfile.SeaLevel, y);
            return true;
        }

        internal static string Label(float seaLevel, float worldY)
        {
            return $"Sea level: {worldY:0.#} m ({seaLevel * 100f:0.#}%)";
        }

        // The label sits on the water's edge nearest the camera, so it stays in view while you move around.
        internal static Vector3 LabelPosition(Vector3 min, Vector3 max, Vector3 camera)
        {
            return new Vector3(Mathf.Clamp(camera.x, min.x, max.x), min.y, Mathf.Clamp(camera.z, min.z, max.z));
        }

        [NoAutoStaticsCleanup]
        private static GUIStyle labelStyle;

        /// <summary>
        /// The sea level, as a fraction (0-1) of the terrain's height, that puts the water at world height
        /// <paramref name="worldY"/> on a terrain whose base is at <paramref name="baseY"/> and which is <paramref name="height"/> tall.
        /// </summary>
        internal static float LevelFromWorldY(float worldY, float baseY, float height)
        {
            return height > 0f ? Mathf.Clamp01((worldY - baseY) / height) : 0f;
        }

        /// <summary>Sets the profile's Sea Level so the water sits at <paramref name="worldY"/>. One Undo step per call.</summary>
        internal static void SetFromWorldY(LevelDesignerEngine engine, float worldY)
        {
            var profile = engine.TerrainProfile;
            var level = LevelFromWorldY(worldY, engine.Terrain.transform.position.y, engine.Terrain.terrainData.size.y);
            if (Mathf.Approximately(level, profile.SeaLevel))
                return;

            Undo.RecordObject(profile, "Change Sea Level");
            profile.SeaLevel = level;
            EditorUtility.SetDirty(profile);
        }

        /// <summary>
        /// The draggable arrow on the water, called from the engine's <c>OnSceneGUI</c>: drag it up or down to set the Sea Level
        /// straight from the Scene view. Hidden while the placement tool is active, which uses the same clicks.
        /// </summary>
        internal static void DrawHandle(LevelDesignerEngine engine)
        {
            if (!TryGetPlane(engine, out var min, out var max, out _) || ToolManager.activeToolType == typeof(PlacementTool))
                return;

            var view = SceneView.currentDrawingSceneView;
            var camera = view != null ? view.camera.transform.position : (min + max) * 0.5f;
            var position = LabelPosition(min, max, camera);

            var previousColor = Handles.color;
            try
            {
                Handles.color = Outline;
                EditorGUI.BeginChangeCheck();
                var moved = Handles.Slider(position, Vector3.up, HandleUtility.GetHandleSize(position) * 1.2f, Handles.ArrowHandleCap, 0f);
                if (EditorGUI.EndChangeCheck())
                    SetFromWorldY(engine, moved.y);
            }
            finally
            {
                Handles.color = previousColor;
            }
        }

        // Bold white text, so it reads over the sky, the terrain and the water alike.
        private static GUIStyle LabelStyle()
        {
            if (labelStyle == null)
            {
                // Shifted aside, so the text doesn't sit under the arrow that is drawn at the same spot.
                labelStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, contentOffset = new Vector2(16f, 6f) };
                labelStyle.normal.textColor = Color.white;
            }

            return labelStyle;
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Draw(LevelDesignerEngine engine, GizmoType type)
        {
            if (!TryGetPlane(engine, out var min, out var max, out var label))
                return;

            var corners = new[]
            {
                new Vector3(min.x, min.y, min.z),
                new Vector3(max.x, min.y, min.z),
                new Vector3(max.x, min.y, max.z),
                new Vector3(min.x, min.y, max.z),
            };

            var previousZTest = Handles.zTest;
            var previousColor = Handles.color;
            try
            {
                // Hidden by terrain that rises above the water, visible over the terrain that is under it.
                Handles.zTest = CompareFunction.LessEqual;
                Handles.DrawSolidRectangleWithOutline(corners, Face, Outline);

                var view = SceneView.currentDrawingSceneView;
                var camera = view != null ? view.camera.transform.position : (min + max) * 0.5f;
                Handles.zTest = CompareFunction.Always;
                Handles.Label(LabelPosition(min, max, camera) + Vector3.up * 0.5f, label, LabelStyle());
            }
            finally
            {
                Handles.zTest = previousZTest;
                Handles.color = previousColor;
            }
        }
    }
}
