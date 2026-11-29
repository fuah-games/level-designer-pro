using FuahGames.LevelDesignerPro.Placement;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEditor;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Editor
{
    internal static class LevelDesignerEngineMenu
    {
        [MenuItem("GameObject/FUAH Level Designer Pro/Level Designer Engine", false, 10)]
        private static void CreateEngine(MenuCommand command)
        {
            var engine = LevelDesignerEngine.Create();
            GameObjectUtility.SetParentAndAlign(engine.gameObject, command.context as GameObject);
            GameObjectUtility.EnsureUniqueNameForSibling(engine.gameObject);
            Undo.RegisterCreatedObjectUndo(engine.gameObject, "Create Level Designer Engine");
            Selection.activeObject = engine.gameObject;
        }

        internal const string ClearPlacedMenuPath = "CONTEXT/LevelDesignerEngine/Clear Placed Objects";

        // Shown in the component's context menu (the ⋮ button or right-click on its Inspector header).
        [MenuItem(ClearPlacedMenuPath, false, 1000)]
        internal static void ClearPlaced(MenuCommand command)
        {
            ObjectPlacement.ClearPlaced((LevelDesignerEngine)command.context);
        }

        [MenuItem(ClearPlacedMenuPath, true)]
        internal static bool CanClearPlaced(MenuCommand command)
        {
            return command.context is LevelDesignerEngine engine && engine.transform.childCount > 0;
        }

        internal const string ResetTerrainMenuPath = "CONTEXT/LevelDesignerEngine/Reset Terrain";

        // Flattens the engine's terrain back to height 0, for starting a test over.
        [MenuItem(ResetTerrainMenuPath, false, 1001)]
        internal static void ResetTerrain(MenuCommand command)
        {
            TerrainGeneration.ResetTerrain((LevelDesignerEngine)command.context);
        }

        [MenuItem(ResetTerrainMenuPath, true)]
        internal static bool CanResetTerrain(MenuCommand command)
        {
            return command.context is LevelDesignerEngine engine && TerrainGeneration.CanReset(engine, out _);
        }
    }
}
