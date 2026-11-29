using FuahGames.LevelDesignerPro.Areas;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Areas
{
    /// <summary>
    /// The fields of an <see cref="Area"/> (shape, center, radius or size, feather), shared by the blocked areas list and the
    /// layers' areas of effect. The radius shows for a circle and the size for a rectangle.
    /// </summary>
    internal sealed class AreaFields
    {
        private readonly PropertyField radius;
        private readonly PropertyField size;

        public AreaFields(SerializedProperty area, VisualElement parent, string radiusName, string sizeName)
        {
            parent.Add(new PropertyField(area.FindPropertyRelative("shape"), "Shape"));
            parent.Add(new PropertyField(area.FindPropertyRelative("center"), "Center"));
            radius = new PropertyField(area.FindPropertyRelative("radius"), "Radius") { name = radiusName };
            size = new PropertyField(area.FindPropertyRelative("size"), "Size (W x D)") { name = sizeName };
            parent.Add(radius);
            parent.Add(size);
            parent.Add(new PropertyField(area.FindPropertyRelative("feather"), "Feather"));
        }

        /// <summary>Shows the radius for a circle and the size for a rectangle, from the area's current shape.</summary>
        public void Refresh(SerializedProperty area)
        {
            var circle = area.FindPropertyRelative("shape").enumValueIndex == (int)AreaShape.Circle;
            radius.style.display = circle ? DisplayStyle.Flex : DisplayStyle.None;
            size.style.display = circle ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
