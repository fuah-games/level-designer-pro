using FuahGames.LevelDesignerPro.Areas;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Areas
{
    /// <summary>
    /// The "Area of Effect" foldout in a terrain layer's box: a Limit switch and, while it is on, the area's fields and Invert.
    /// The title says at a glance whether the layer is limited. Which layer's area it edits is chosen by the property it is built from.
    /// </summary>
    internal sealed class AreaOfEffectFields : VisualElement
    {
        internal const string FoldoutName = "layer-area-of-effect";
        internal const string LimitFieldName = "layer-area-limit";
        internal const string BodyName = "layer-area-body";
        internal const string RadiusFieldName = "layer-area-radius";
        internal const string SizeFieldName = "layer-area-size";
        internal const string InvertFieldName = "layer-area-invert";
        internal const string RemoveButtonName = "layer-area-remove";
        // Remembers whether the foldout is open, across layer changes and domain reloads.
        internal const string OpenKey = "FuahGames.LevelDesignerPro.AreaOfEffectOpen";

        private readonly Foldout foldout;
        private readonly VisualElement body;
        private readonly AreaFields areaFields;
        private readonly string propertyPath;
        private readonly SerializedObject serializedObject;

        public AreaOfEffectFields(SerializedProperty areaOfEffect)
        {
            propertyPath = areaOfEffect.propertyPath;
            serializedObject = areaOfEffect.serializedObject;
            foldout = new Foldout { name = FoldoutName, text = "Area of Effect", value = SessionState.GetBool(OpenKey, false) };
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == foldout)
                    SessionState.SetBool(OpenKey, evt.newValue);
            });
            foldout.AddToClassList(LdpStyle.Group);
            foldout.tooltip = "Limit this layer to part of the terrain, like a layer mask: it only has effect inside the area (or outside it, with Invert), fading in and out over the feather. Positions are in meters from the center of the terrain; the area is drawn in the Scene view while the layer is selected.";

            foldout.Add(new PropertyField(areaOfEffect.FindPropertyRelative("limit"), "Limit to an Area") { name = LimitFieldName });

            // The area's fields sit right under the switch, indented, so they read as part of it.
            body = new VisualElement { name = BodyName };
            body.style.marginLeft = 15f;
            areaFields = new AreaFields(areaOfEffect.FindPropertyRelative("area"), body, RadiusFieldName, SizeFieldName);
            body.Add(new PropertyField(areaOfEffect.FindPropertyRelative("invert"), "Invert") { name = InvertFieldName });
            body.Add(new Button(Remove)
            {
                name = RemoveButtonName,
                text = "Remove Area of Effect",
                tooltip = "Take the area off this layer, so it acts on the whole terrain again, and put its settings back to the defaults. (Unticking Limit to an Area also turns it off, but keeps the settings.)",
            });
            foldout.Add(body);
            Add(foldout);
            style.marginTop = 4;
        }

        // Back to "no area": not limited, not inverted, and the defaults of a new area, so the layer acts on the whole terrain.
        internal void Remove()
        {
            serializedObject.Update();
            var areaOfEffect = serializedObject.FindProperty(propertyPath);
            if (areaOfEffect == null)
                return;

            var defaults = new AreaOfEffect();
            areaOfEffect.FindPropertyRelative("limit").boolValue = defaults.Limit;
            areaOfEffect.FindPropertyRelative("invert").boolValue = defaults.Invert;
            var area = areaOfEffect.FindPropertyRelative("area");
            area.FindPropertyRelative("shape").enumValueIndex = (int)defaults.Area.Shape;
            area.FindPropertyRelative("center").vector2Value = defaults.Area.Center;
            area.FindPropertyRelative("radius").floatValue = defaults.Area.Radius;
            area.FindPropertyRelative("size").vector2Value = defaults.Area.Size;
            area.FindPropertyRelative("feather").floatValue = defaults.Area.Feather;
            serializedObject.ApplyModifiedProperties();

            // Show the result right away; the view also rebuilds on the next editor tick, when it notices the change.
            Refresh(serializedObject);
        }

        /// <summary>Shows or hides the area's fields (and the radius or size) from the layer's current settings.</summary>
        public void Refresh(SerializedObject serialized)
        {
            var areaOfEffect = serialized.FindProperty(propertyPath);
            if (areaOfEffect == null)
                return;

            var limited = areaOfEffect.FindPropertyRelative("limit").boolValue;
            body.style.display = limited ? DisplayStyle.Flex : DisplayStyle.None;
            foldout.text = limited ? "Area of Effect (limited)" : "Area of Effect";
            areaFields.Refresh(areaOfEffect.FindPropertyRelative("area"));
        }
    }
}
