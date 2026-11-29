using FuahGames.LevelDesignerPro.Placement;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Editor.Placement
{
    /// <summary>
    /// Scene view tool, available while a LevelDesignerEngine is selected: shows where the
    /// selected prefab would land and places it on left click.
    /// </summary>
    [EditorTool("Place Prefab", typeof(LevelDesignerEngine))]
    internal sealed class PlacementTool : EditorTool
    {
        private static readonly Color ValidColor = new Color(0.2f, 0.8f, 1f);
        private static readonly Color InvalidColor = new Color(1f, 0.4f, 0.3f);

        private GUIContent icon;

        public override GUIContent toolbarIcon =>
            icon ??= new GUIContent(EditorGUIUtility.IconContent("Prefab Icon").image, "Place Prefab (Level Designer PRO)");

        public override void OnToolGUI(EditorWindow window)
        {
            if (window is not SceneView || target is not LevelDesignerEngine engine)
                return;

            var controlId = GUIUtility.GetControlID(FocusType.Passive);
            var evt = Event.current;

            switch (evt.type)
            {
                case EventType.Layout:
                    HandleUtility.AddDefaultControl(controlId);
                    return;
                case EventType.MouseMove:
                    window.Repaint();
                    return;
            }

            var ray = HandleUtility.GUIPointToWorldRay(evt.mousePosition);
            if (!ObjectPlacement.TryGetSurfacePoint(engine, ray, out var hit))
                return;

            // In Single mode, a click on a spot the slope or height filters reject places nothing, so show it in red. A blocked
            // area is red in both modes: Area mode would place nothing at its center either.
            var canPlace = ObjectPlacement.CanGenerate(engine, out _)
                           && !engine.IsBlockedAt(hit.point)
                           && (engine.PrefabGeneration.Mode == PlacementMode.Area || ObjectPlacement.IsAllowedAt(engine, hit.point, hit.normal));

            if (evt.type == EventType.Repaint)
            {
                var size = HandleUtility.GetHandleSize(hit.point) * 0.5f;
                Handles.color = canPlace ? ValidColor : InvalidColor;
                Handles.DrawWireDisc(hit.point, hit.normal, size, 2f);
                Handles.DrawLine(hit.point, hit.point + hit.normal * size, 2f);

                if (engine.PrefabGeneration.Mode == PlacementMode.Area)
                    Handles.DrawWireDisc(hit.point, hit.normal, engine.PrefabGeneration.AreaRadius, 2f);
            }
            else if (evt.type == EventType.MouseDown && evt.button == 0 && !evt.alt
                     && HandleUtility.nearestControl == controlId && canPlace)
            {
                ObjectPlacement.Generate(engine, hit.point, hit.normal);
                evt.Use();
            }
        }
    }
}
