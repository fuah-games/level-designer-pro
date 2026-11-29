using FuahGames.LevelDesignerPro.Terrains;
using UnityEditor;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Terrains
{
    /// <summary>Inspector of a texture profile asset: the same profile view as the engine's.</summary>
    [CustomEditor(typeof(TextureProfile))]
    internal sealed class TextureProfileEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var view = new TextureProfileView();
            view.SetProfile((TextureProfile)target);
            return view;
        }
    }
}
