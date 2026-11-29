using FuahGames.LevelDesignerPro.Placement;
using UnityEditor;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Placement
{
    /// <summary>
    /// Inspector of a palette asset: the same palette view as the engine's, with a selection local to this Inspector.
    /// </summary>
    [CustomEditor(typeof(PrefabPalette))]
    internal sealed class PrefabPaletteEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var view = new PrefabPaletteView();
            view.SetPalette((PrefabPalette)target);
            return view;
        }
    }
}
