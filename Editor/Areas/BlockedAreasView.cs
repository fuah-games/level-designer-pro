using System;
using System.Collections.Generic;
using System.Globalization;
using FuahGames.LevelDesignerPro.Areas;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Areas
{
    /// <summary>
    /// The engine Inspector's Blocked Areas section: the list of areas (add, remove, reorder), and the selected area's fields
    /// in a box. It works on the engine's serialized properties, so every change is recorded for Undo.
    /// </summary>
    internal sealed class BlockedAreasView : VisualElement
    {
        internal const string ListName = "blocked-areas";
        internal const string RowClass = "blocked-area-row";
        internal const string AddButtonName = "blocked-area-add";
        internal const string RemoveButtonName = "blocked-area-remove";
        internal const string MoveUpButtonName = "blocked-area-up";
        internal const string MoveDownButtonName = "blocked-area-down";
        internal const string ListTitleName = "blocked-area-list-title";
        internal const string ListCardName = "blocked-area-list-card";
        internal const string DetailsName = "blocked-area-details";
        internal const string DetailsTitleName = "blocked-area-details-title";
        internal const string RadiusFieldName = "blocked-area-radius";
        internal const string SizeFieldName = "blocked-area-size";
        internal const string HeightMetersName = "blocked-area-height-meters";
        internal const string HeightOptionsName = "blocked-area-height-options";
        internal const string FlattenFieldName = "blocked-area-flatten";
        internal const string IslandsFieldName = "blocked-area-islands";
        internal const string RiversFieldName = "blocked-area-rivers";
        internal const string PlacementFieldName = "blocked-area-placement";
        internal const string DuplicateButtonName = "blocked-area-duplicate";
        internal const string FrameButtonName = "blocked-area-frame";
        internal const string AboutName = "blocked-area-about";
        internal const string RowNameName = "blocked-area-row-name";
        internal const string RowSummaryName = "blocked-area-row-summary";
        internal const string RowMarkClass = "blocked-area-row-mark";
        internal const string ShapeGroupName = "blocked-area-group-shape";
        internal const string AffectsGroupName = "blocked-area-group-affects";
        // Remembers whether "About blocked areas" is open.
        internal const string AboutOpenKey = "FuahGames.LevelDesignerPro.BlockedAreasAboutOpen";


        private readonly SerializedObject engineObject;
        private readonly SerializedProperty list;
        private readonly VisualElement rows;
        private readonly Button removeButton;
        private readonly Button duplicateButton;
        private readonly Button frameButton;
        private readonly Button upButton;
        private readonly Button downButton;
        private readonly VisualElement details;
        private readonly Label detailsTitle;
        private readonly VisualElement fields;
        private readonly VisualElement tracker;
        private AreaFields areaFields;
        private VisualElement heightOptions;
        private Label heightMeters;
        private float terrainHeight;
        private int selectedIndex;
        private int detailsIndex = -1;

        /// <summary>Raised when the list or the selection changes, so the Scene view can redraw.</summary>
        public event Action Changed;

        public BlockedAreasView(SerializedObject engineObject)
        {
            LdpStyle.Apply(this);
            this.engineObject = engineObject;
            list = engineObject.FindProperty("blockedAreas");

            rows = new VisualElement { name = ListName };
            var listCard = new VisualElement { name = ListCardName };
            listCard.AddToClassList(LdpStyle.Card);
            Add(listCard);
            var listTitle = new Label("Areas") { name = ListTitleName };
            listTitle.AddToClassList(LdpStyle.CardTitle);
            listTitle.AddToClassList(LdpStyle.CardHeading);
            listCard.Add(listTitle);

            var about = new Foldout { name = AboutName, text = "About blocked areas", value = SessionState.GetBool(AboutOpenKey, false) };
            about.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == about)
                    SessionState.SetBool(AboutOpenKey, evt.newValue);
            });
            var aboutText = new Label(
                "Blocked areas keep part of the level clear, for example where the player's boat appears. When you generate the terrain, " +
                "the ground inside is flattened to the area's Height (below the Sea Level it is open water) and islands and rivers keep out; " +
                "prefabs are not placed inside. Positions are in meters from the center of the terrain. Drag the selected area in the Scene view.");
            aboutText.style.whiteSpace = WhiteSpace.Normal;
            aboutText.style.opacity = 0.8f;
            aboutText.style.marginBottom = 4;
            about.Add(aboutText);
            listCard.Add(about);
            listCard.Add(rows);

            var buttons = new VisualElement();
            buttons.AddToClassList(LdpStyle.ListButtons);
            upButton = new Button(() => MoveSelected(-1)) { name = MoveUpButtonName, text = "▲", tooltip = "Move the selected area up (areas lower in the list are flattened later, so they win where they overlap)" };
            downButton = new Button(() => MoveSelected(1)) { name = MoveDownButtonName, text = "▼", tooltip = "Move the selected area down" };
            removeButton = new Button(RemoveSelected) { name = RemoveButtonName, text = "-", tooltip = "Remove the selected area" };
            buttons.Add(upButton);
            buttons.Add(downButton);
            buttons.Add(new Button(() => AddArea()) { name = AddButtonName, text = "+", tooltip = "Add a blocked area at the center of the terrain" });
            duplicateButton = new Button(DuplicateSelected)
            {
                name = DuplicateButtonName,
                text = "Duplicate",
                tooltip = "Copy the selected area, with all its settings, right below it",
            };
            buttons.Add(duplicateButton);
            buttons.Add(removeButton);
            listCard.Add(buttons);

            details = new VisualElement { name = DetailsName };
            details.AddToClassList(LdpStyle.Card);
            detailsTitle = new Label { name = DetailsTitleName };
            detailsTitle.AddToClassList(LdpStyle.CardTitle);
            details.Add(detailsTitle);
            fields = new VisualElement();
            details.Add(fields);
            frameButton = new Button(FrameSelected)
            {
                name = FrameButtonName,
                text = "Frame in Scene",
                tooltip = "Move the Scene view camera to this area (needs a Terrain)",
            };
            frameButton.style.alignSelf = Align.FlexEnd;
            frameButton.style.marginTop = 8;
            details.Add(frameButton);
            Add(details);

            // Rebuilds when the engine changes from anywhere: this view, the Scene handles, another Inspector, or Undo.
            tracker = new VisualElement();
            Add(tracker);
            tracker.TrackSerializedObjectValue(engineObject, _ => OnChanged());
            Rebuild();
        }

        public int SelectedIndex
        {
            get => selectedIndex;
            set
            {
                selectedIndex = Mathf.Max(0, value);
                Rebuild();
                Changed?.Invoke();
            }
        }

        /// <summary>Tells the view the terrain's height in meters, so it can show the Height in meters. 0 hides it.</summary>
        internal void SetTerrainHeight(float height)
        {
            terrainHeight = height;
            Rebuild();
        }

        private int Count => list.arraySize;

        private void OnChanged()
        {
            Rebuild();
            Changed?.Invoke();
        }

        private void Rebuild()
        {
            engineObject.Update();
            selectedIndex = Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, Count - 1));

            rows.Clear();
            for (var i = 0; i < Count; i++)
                rows.Add(CreateRow(i));

            removeButton.SetEnabled(selectedIndex < Count);
            duplicateButton.SetEnabled(selectedIndex < Count);
            frameButton.SetEnabled(selectedIndex < Count && terrainHeight > 0f);
            upButton.SetEnabled(selectedIndex > 0 && selectedIndex < Count);
            downButton.SetEnabled(selectedIndex < Count - 1);
            RebuildDetails();
        }

        private VisualElement CreateRow(int index)
        {
            var element = list.GetArrayElementAtIndex(index);
            var row = new VisualElement();
            row.AddToClassList(RowClass);
            row.AddToClassList(LdpStyle.Row);
            LdpStyle.SetRowSelected(row, index == selectedIndex);

            var toggle = new Toggle { value = element.FindPropertyRelative("enabled").boolValue, tooltip = "Enabled" };
            toggle.RegisterValueChangedCallback(evt => SetEnabled(index, evt.newValue));
            row.Add(toggle);

            var label = new Label($"{index + 1}  {Title(element)}") { name = RowNameName };
            label.AddToClassList(LdpStyle.RowName);
            row.Add(label);
            var summary = new Label(Summary(element)) { name = RowSummaryName };
            summary.AddToClassList(LdpStyle.RowSummary);
            row.Add(summary);
            foreach (var mark in Marks(element))
            {
                var badge = new Label(mark);
                badge.AddToClassList(LdpStyle.Badge);
                badge.AddToClassList(RowMarkClass);
                row.Add(badge);
            }

            row.RegisterCallback<ClickEvent>(_ => Select(index));
            return row;
        }

        private static AreaShape ShapeOf(SerializedProperty element) =>
            (AreaShape)element.FindPropertyRelative("area").FindPropertyRelative("shape").enumValueIndex;

        // "Player Start (Circle)", or just the shape for an area without a name; the list and the box title share it.
        private static string Title(SerializedProperty element)
        {
            var name = element.FindPropertyRelative("name").stringValue;
            var shape = ShapeOf(element).ToString();
            return string.IsNullOrWhiteSpace(name) ? shape : $"{name} ({shape})";
        }

        // The size and, when the area flattens, the height: "r 50 m, flat 0 m" or "100x60 m". In meters once the terrain is known.
        private string Summary(SerializedProperty element)
        {
            var area = element.FindPropertyRelative("area");
            var size = area.FindPropertyRelative("size").vector2Value;
            var summary = ShapeOf(element) == AreaShape.Circle
                ? $"r {Short(area.FindPropertyRelative("radius").floatValue)} m"
                : $"{Short(size.x)}x{Short(size.y)} m";
            if (!element.FindPropertyRelative("flattensTerrain").boolValue)
                return summary;

            var height = element.FindPropertyRelative("height").floatValue;
            return summary + (terrainHeight > 0f ? $", flat {Short(height * terrainHeight)} m" : $", flat {Short(height * 100f)}%");
        }

        // Only an area that doesn't keep everything out says what it does keep out.
        private static List<string> Marks(SerializedProperty element)
        {
            var islands = element.FindPropertyRelative("blocksIslands").boolValue;
            var rivers = element.FindPropertyRelative("blocksRivers").boolValue;
            var prefabs = element.FindPropertyRelative("blocksPlacement").boolValue;
            var marks = new List<string>();
            if (islands && rivers && prefabs)
                return marks;

            if (islands)
                marks.Add("islands");
            if (rivers)
                marks.Add("rivers");
            if (prefabs)
                marks.Add("prefabs");
            if (marks.Count == 0 && !element.FindPropertyRelative("flattensTerrain").boolValue)
                marks.Add("no effect");
            return marks;
        }

        private static string Short(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        private void SetEnabled(int index, bool enabled)
        {
            engineObject.Update();
            list.GetArrayElementAtIndex(index).FindPropertyRelative("enabled").boolValue = enabled;
            engineObject.ApplyModifiedProperties();
            OnChanged();
        }

        internal void FrameSelected()
        {
            var engine = engineObject.targetObject as LevelDesignerEngine;
            var view = SceneView.lastActiveSceneView;
            if (engine == null || view == null || selectedIndex >= Count)
                return;

            if (AreaGizmo.TryGetBounds(engine, engine.BlockedAreas[selectedIndex], out var bounds))
                view.Frame(bounds, false);
        }

        private void Select(int index)
        {
            if (index == selectedIndex)
                return;

            selectedIndex = index;
            Rebuild();
            Changed?.Invoke();
        }

        private void RebuildDetails()
        {
            if (selectedIndex >= Count)
            {
                fields.Unbind();
                fields.Clear();
                details.style.display = DisplayStyle.None;
                detailsIndex = -1;
                return;
            }

            details.style.display = DisplayStyle.Flex;
            var element = list.GetArrayElementAtIndex(selectedIndex);
            var area = element.FindPropertyRelative("area");

            // Keep the bound fields while editing the same area, so typing doesn't lose focus.
            if (detailsIndex != selectedIndex || fields.childCount == 0)
            {
                detailsIndex = selectedIndex;
                fields.Unbind();
                fields.Clear();

                fields.Add(new PropertyField(element.FindPropertyRelative("name"), "Name"));
                var shapeGroup = AddGroup(ShapeGroupName, "SHAPE (METERS)");
                areaFields = new AreaFields(area, shapeGroup, RadiusFieldName, SizeFieldName);

                // What the area does. Height belongs to Flatten Terrain, so it sits right under it, indented.
                var affects = AddGroup(AffectsGroupName, "AFFECTS");
                affects.Add(new PropertyField(element.FindPropertyRelative("flattensTerrain"), "Flatten Terrain") { name = FlattenFieldName });

                heightOptions = new VisualElement { name = HeightOptionsName };
                heightOptions.style.marginLeft = 15f;
                var heightRow = new VisualElement();
                heightRow.style.flexDirection = FlexDirection.Row;
                heightRow.style.alignItems = Align.Center;
                var height = new PropertyField(element.FindPropertyRelative("height"), "Height");
                height.style.flexGrow = 1;
                heightRow.Add(height);
                heightMeters = new Label { name = HeightMetersName };
                heightMeters.style.marginLeft = 6;
                heightMeters.style.minWidth = 60;
                heightMeters.style.opacity = 0.8f;
                heightMeters.tooltip = "The height in meters (above the bottom of the terrain). Compare it with the Sea Level.";
                heightRow.Add(heightMeters);
                heightOptions.Add(heightRow);
                affects.Add(heightOptions);

                affects.Add(new PropertyField(element.FindPropertyRelative("blocksIslands"), "Keep Islands Out") { name = IslandsFieldName });
                affects.Add(new PropertyField(element.FindPropertyRelative("blocksRivers"), "Keep Rivers Out") { name = RiversFieldName });
                affects.Add(new PropertyField(element.FindPropertyRelative("blocksPlacement"), "Block Prefabs") { name = PlacementFieldName });

                fields.Bind(engineObject);
            }

            detailsTitle.text = $"Selected Area: {Title(element)}";
            areaFields.Refresh(area);
            heightOptions.style.display = element.FindPropertyRelative("flattensTerrain").boolValue ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateHeightMeters();
        }

        private VisualElement AddGroup(string name, string title)
        {
            var group = new VisualElement { name = name };
            var label = new Label(title);
            label.AddToClassList(LdpStyle.Subheading);
            group.Add(label);
            fields.Add(group);
            return group;
        }

        private void UpdateHeightMeters()
        {
            if (heightMeters == null || selectedIndex >= Count)
                return;

            if (terrainHeight <= 0f)
            {
                heightMeters.style.display = DisplayStyle.None;
                return;
            }

            heightMeters.style.display = DisplayStyle.Flex;
            heightMeters.text = $"= {list.GetArrayElementAtIndex(selectedIndex).FindPropertyRelative("height").floatValue * terrainHeight:0.#} m";
        }

        internal void AddArea()
        {
            engineObject.Update();
            var index = list.arraySize;
            list.arraySize = index + 1;
            var element = list.GetArrayElementAtIndex(index);

            // A new element copies the last one: put it back to a fresh area at the center of the terrain.
            element.FindPropertyRelative("name").stringValue = $"Blocked Area {index + 1}";
            element.FindPropertyRelative("enabled").boolValue = true;
            element.FindPropertyRelative("height").floatValue = 0f;
            element.FindPropertyRelative("flattensTerrain").boolValue = true;
            element.FindPropertyRelative("blocksIslands").boolValue = true;
            element.FindPropertyRelative("blocksRivers").boolValue = true;
            element.FindPropertyRelative("blocksPlacement").boolValue = true;
            var area = element.FindPropertyRelative("area");
            area.FindPropertyRelative("shape").enumValueIndex = (int)AreaShape.Circle;
            area.FindPropertyRelative("center").vector2Value = Vector2.zero;
            area.FindPropertyRelative("radius").floatValue = 50f;
            area.FindPropertyRelative("size").vector2Value = new Vector2(100f, 100f);
            area.FindPropertyRelative("feather").floatValue = 20f;
            engineObject.ApplyModifiedProperties();

            selectedIndex = index;
            detailsIndex = -1;
            OnChanged();
        }

        internal void DuplicateSelected()
        {
            if (selectedIndex >= Count)
                return;

            // Inserting at an index repeats that element: the copy lands right below the original.
            engineObject.Update();
            list.InsertArrayElementAtIndex(selectedIndex);
            engineObject.ApplyModifiedProperties();
            selectedIndex++;
            detailsIndex = -1;
            OnChanged();
        }

        internal void RemoveSelected()
        {
            if (selectedIndex >= Count)
                return;

            engineObject.Update();
            list.DeleteArrayElementAtIndex(selectedIndex);
            engineObject.ApplyModifiedProperties();
            detailsIndex = -1;
            OnChanged();
        }

        internal void MoveSelected(int direction)
        {
            var target = selectedIndex + direction;
            if (selectedIndex >= Count || target < 0 || target >= Count)
                return;

            engineObject.Update();
            list.MoveArrayElement(selectedIndex, target);
            engineObject.ApplyModifiedProperties();
            selectedIndex = target;
            detailsIndex = -1;
            OnChanged();
        }
    }
}
