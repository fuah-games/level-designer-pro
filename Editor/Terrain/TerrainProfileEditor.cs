using FuahGames.LevelDesignerPro.Terrains;
using UnityEditor;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Terrains
{
    /// <summary>Inspector of a terrain profile asset: the same profile view as the engine's.</summary>
    [CustomEditor(typeof(TerrainProfile))]
    internal sealed class TerrainProfileEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var view = new TerrainProfileView();
            view.SetProfile((TerrainProfile)target);
            return view;
        }
    }
}
