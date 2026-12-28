using UnityEditor;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Editor
{
    /// <summary>
    /// Gives GameObjects hosting a LevelDesignerEngine the package icon, so they stand out in the Hierarchy.
    /// </summary>
    [InitializeOnLoad]
    internal static class LevelDesignerEngineIcon
    {
        static LevelDesignerEngineIcon()
        {
            LevelDesignerEngine.EditorReset = Apply;
        }

        public static void Apply(LevelDesignerEngine engine)
        {
            if (EditorGUIUtility.GetIconForObject(engine.gameObject) != null)
                return;

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(PackagePaths.Icons + "LevelDesignerEngine.png");
            if (icon == null)
                return;

            // SetIconForObject doesn't mark the object dirty, so the icon would not be saved with the scene.
            EditorGUIUtility.SetIconForObject(engine.gameObject, icon);
            EditorUtility.SetDirty(engine.gameObject);
        }
    }
}
