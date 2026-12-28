using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FuahGames.LevelDesignerPro.Editor.Areas;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
#if UNITY_6000_6_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace FuahGames.LevelDesignerPro.Editor.Terrains
{
    /// <summary>
    /// Terrain profile editor shared by the engine's Inspector and the profile asset's Inspector: a template menu, the
    /// layer stack (enable toggles, reorder, add, remove), the selected layer's fields in a box, and the water settings.
    /// </summary>
    internal sealed class TerrainProfileView : VisualElement
    {
        internal const string TemplateButtonName = "terrain-template";
        internal const string LayerListName = "terrain-layers";
        internal const string LayerRowClass = "terrain-layer-row";
        internal const string AddButtonName = "terrain-layer-add";
        internal const string RemoveButtonName = "terrain-layer-remove";
        internal const string DuplicateButtonName = "terrain-layer-duplicate";
        internal const string MoveUpButtonName = "terrain-layer-up";
        internal const string MoveDownButtonName = "terrain-layer-down";
        internal const string ListCardName = "terrain-layer-list-card";
        internal const string DetailsName = "terrain-layer-details";
        internal const string DetailsTitleName = "terrain-layer-details-title";
        internal const string SeaLevelFieldName = "terrain-sea-level";
        internal const string SeaLevelMetersName = "terrain-sea-level-meters";
        internal const string LayerWarningName = "terrain-layer-warning";
        internal const string LayerInfoName = "terrain-layer-info";
        internal const string LayerAboutName = "terrain-layer-about";
        internal const string LayerAboutTextName = "terrain-layer-about-text";
        internal const string LayerNameFieldName = "terrain-layer-name";
        internal const string RowNameName = "terrain-layer-row-name";
        internal const string RowSummaryName = "terrain-layer-row-summary";
        internal const string RowAreaName = "terrain-layer-row-area";
        internal const string RowWarningName = "terrain-layer-row-warning";
        internal const string WaterCardName = "terrain-water-card";
        internal const string GroupNamePrefix = "terrain-layer-group-";
        // Remembers whether "About this layer" is open, across layer changes and domain reloads.
        internal const string AboutOpenKey = "FuahGames.LevelDesignerPro.TerrainLayerAboutOpen";

        private const float IndentWidth = 15f;

        private readonly VisualElement layerList;
        private readonly Button removeButton;
        private readonly Button duplicateButton;
        private readonly Button upButton;
        private readonly Button downButton;
        private readonly VisualElement details;
        private readonly Label detailsTitle;
        private readonly VisualElement detailsFields;
        private AreaOfEffectFields areaFields;
        private readonly HelpBox detailsWarning;
        private readonly Label detailsInfo;
        private readonly Foldout detailsAbout;
        private readonly Label detailsAboutText;
        private readonly PropertyField seaLevelField;
        private readonly Label seaLevelMeters;
        private float terrainBaseY;
        private float terrainHeight;
        private int terrainResolution;
        private readonly VisualElement content;

        private TerrainProfile profile;
        private SerializedObject profileObject;
        private VisualElement tracker;
        private int selectedIndex;
        private int detailsIndex = -1;
        private Type detailsType;

        /// <summary>
        /// Decides what to do when a template is applied to a profile that already has layers: given the dialog's title and
        /// message, returns the mode to use, or null to cancel. Defaults to a Replace / Add to existing / Cancel dialog;
        /// tests replace it.
        /// </summary>
        internal Func<string, string, TemplateMode?> ChooseMode { get; set; } = AskWithDialog;

        /// <summary>Raised after the profile changes (edits, template, add/remove/reorder, Undo).</summary>
        public event Action ProfileChanged;

        /// <summary>Raised when another layer is selected, so the Scene view can show its area of effect.</summary>
        public event Action SelectionChanged;

        public TerrainProfileView()
        {
            LdpStyle.Apply(this);
            content = new VisualElement();
            Add(content);

            // Templates are an action, not a setting: a menu button, so nothing looks like a "current template".
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            var title = new Label("Layers");
            title.AddToClassList(LdpStyle.CardTitle);
            title.AddToClassList(LdpStyle.CardHeading);
            // The heading keeps its own width, so its underline stays short; the template button goes to the far side.
            header.style.justifyContent = Justify.SpaceBetween;
            header.Add(title);
            header.Add(new Button(ShowTemplateMenu)
            {
                name = TemplateButtonName,
                text = "Start from template \u25BE",
                tooltip = "Fill this profile from a template or from another profile. A template is only a starting point: " +
                          "afterwards this profile is just its own layers, and changing it doesn't change the template.",
            });
            var listCard = new VisualElement { name = ListCardName };
            listCard.AddToClassList(LdpStyle.Card);
            content.Add(listCard);
            listCard.Add(header);

            layerList = new VisualElement { name = LayerListName };
            layerList.style.marginTop = 2;
            listCard.Add(layerList);

            var buttons = new VisualElement();
            buttons.AddToClassList(LdpStyle.ListButtons);
            upButton = new Button(() => MoveSelected(-1)) { name = MoveUpButtonName, text = "▲", tooltip = "Move the selected layer up (applied earlier)" };
            downButton = new Button(() => MoveSelected(1)) { name = MoveDownButtonName, text = "▼", tooltip = "Move the selected layer down (applied later)" };
            removeButton = new Button(RemoveSelected) { name = RemoveButtonName, text = "-", tooltip = "Remove the selected layer" };
            buttons.Add(upButton);
            buttons.Add(downButton);
            buttons.Add(new Button(ShowAddMenu) { name = AddButtonName, text = "+", tooltip = "Add a layer" });
            duplicateButton = new Button(() => DuplicateSelected())
            {
                name = DuplicateButtonName,
                text = "Duplicate",
                tooltip = "Copy the selected layer, with all its settings and its area of effect, right below it. Handy to repeat a layer (an Archipelago Mask, say) and only change its area.",
            };
            buttons.Add(duplicateButton);
            buttons.Add(removeButton);
            listCard.Add(buttons);

            details = new VisualElement { name = DetailsName };
            details.AddToClassList(LdpStyle.Card);

            detailsTitle = new Label { name = DetailsTitleName };
            detailsTitle.AddToClassList(LdpStyle.CardTitle);
            details.Add(detailsTitle);
            // What the layer is for. Collapsed by default; open or closed stays as the user left it.
            detailsAbout = new Foldout { name = LayerAboutName, text = "About this layer", value = SessionState.GetBool(AboutOpenKey, false) };
            detailsAbout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == detailsAbout)
                    SessionState.SetBool(AboutOpenKey, evt.newValue);
            });
            detailsAboutText = new Label { name = LayerAboutTextName };
            detailsAboutText.style.whiteSpace = WhiteSpace.Normal;
            detailsAboutText.style.opacity = 0.8f;
            detailsAboutText.style.marginBottom = 4;
            detailsAbout.Add(detailsAboutText);
            details.Add(detailsAbout);

            detailsFields = new VisualElement();
            details.Add(detailsFields);

            // A line of extra information from the layer (how many droplets erosion drops, for example).
            detailsInfo = new Label { name = LayerInfoName };
            detailsInfo.style.opacity = 0.8f;
            detailsInfo.style.marginTop = 2;
            details.Add(detailsInfo);

            // Not part of the bound fields, so it survives their rebuilds; shown when the layer reports a warning.
            detailsWarning = new HelpBox(string.Empty, HelpBoxMessageType.Warning) { name = LayerWarningName };
            detailsWarning.style.marginTop = 4;
            details.Add(detailsWarning);
            content.Add(details);

            // The field is a fraction of the terrain's height, so next to it we say where that is, in meters.
            var seaLevelRow = new VisualElement();
            seaLevelRow.style.flexDirection = FlexDirection.Row;
            seaLevelRow.style.alignItems = Align.Center;
            seaLevelField = new PropertyField { name = SeaLevelFieldName, label = "Sea Level" };
            seaLevelField.style.flexGrow = 1;
            seaLevelRow.Add(seaLevelField);
            seaLevelMeters = new Label { name = SeaLevelMetersName, tooltip = "Where the sea is: its share of the terrain's height, and its height in meters (world Y). In the Scene view, a blue plane shows it while the engine is selected." };
            seaLevelMeters.style.marginLeft = 6;
            seaLevelMeters.style.minWidth = 90;
            seaLevelMeters.style.opacity = 0.8f;
            seaLevelRow.Add(seaLevelMeters);
            var waterCard = new VisualElement { name = WaterCardName };
            waterCard.AddToClassList(LdpStyle.Card);
            var waterTitle = new Label("Water");
            waterTitle.AddToClassList(LdpStyle.CardTitle);
            waterTitle.AddToClassList(LdpStyle.CardHeading);
            waterCard.Add(waterTitle);
            waterCard.Add(seaLevelRow);
            content.Add(waterCard);
        }

        public TerrainProfile Profile => profile;

        /// <summary>
        /// Tells the view the terrain the profile is used on (its base height and its size, in meters), so it can show the
        /// Sea Level in meters. With a height of 0 (no terrain, as in a profile asset's own Inspector) nothing is shown.
        /// </summary>
        internal void SetTerrain(float baseY, float height, int heightmapResolution = 0)
        {
            terrainBaseY = baseY;
            terrainHeight = height;
            terrainResolution = heightmapResolution;
            UpdateSeaLevelMeters();
            if (profile != null)
                RebuildDetails();
        }

        private void UpdateSeaLevelMeters()
        {
            if (profile == null || terrainHeight <= 0f)
            {
                seaLevelMeters.style.display = DisplayStyle.None;
                return;
            }

            seaLevelMeters.style.display = DisplayStyle.Flex;
            seaLevelMeters.text = $"{profile.SeaLevel * 100f:0.#}% = {terrainBaseY + profile.SeaLevel * terrainHeight:0.#} m";
        }

        public int SelectedIndex
        {
            get => selectedIndex;
            set
            {
                selectedIndex = Mathf.Max(0, value);
                Rebuild();
                SelectionChanged?.Invoke();
            }
        }

        public void SetProfile(TerrainProfile value)
        {
            if (profile == value && profileObject != null)
                return;

            profile = value;
            profileObject = profile != null ? new SerializedObject(profile) : null;
            detailsIndex = -1;

            // Rebuilds when the asset changes from anywhere: this view, another Inspector, or Undo.
            tracker?.RemoveFromHierarchy();
            tracker = null;
            seaLevelField.Unbind();
            if (profileObject != null)
            {
                tracker = new VisualElement();
                Add(tracker);
                tracker.TrackSerializedObjectValue(profileObject, _ => OnProfileChanged());
                seaLevelField.BindProperty(profileObject.FindProperty("seaLevel"));
            }

            Rebuild();
        }

        private int Count => profile != null ? profile.Layers.Count : 0;

        private void OnProfileChanged()
        {
            Rebuild();
            ProfileChanged?.Invoke();
            // The sea level plane is drawn in the Scene view: redraw it now, so it follows the slider as you drag.
            SceneView.RepaintAll();
        }

        private void Rebuild()
        {
            content.style.display = profile != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (profile == null)
                return;

            profileObject.Update();
            UpdateSeaLevelMeters();
            selectedIndex = Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, Count - 1));

            RebuildList();
            removeButton.SetEnabled(selectedIndex < Count);
            duplicateButton.SetEnabled(selectedIndex < Count && profile.Layers[selectedIndex] != null);
            upButton.SetEnabled(selectedIndex > 0 && selectedIndex < Count);
            downButton.SetEnabled(selectedIndex < Count - 1);
            RebuildDetails();
        }

        private void RebuildList()
        {
            layerList.Clear();
            for (var i = 0; i < Count; i++)
            {
                var layer = profile.Layers[i];
                var row = new VisualElement();
                row.AddToClassList(LayerRowClass);
                row.AddToClassList(LdpStyle.Row);
                LdpStyle.SetRowSelected(row, i == selectedIndex);

                var index = i;
                var toggle = new Toggle { value = layer != null && layer.Enabled, tooltip = "Enabled" };
                toggle.RegisterValueChangedCallback(evt => SetEnabled(index, evt.newValue));
                row.Add(toggle);

                FillRow(row, layer, i);

                row.RegisterCallback<ClickEvent>(_ => Select(index));
                layerList.Add(row);
            }
        }

        // After the toggle: the number and name, then what tells similar layers apart (main settings, limited area, warning).
        private void FillRow(VisualElement row, HeightLayer layer, int index)
        {
            var name = new Label($"{index + 1}  {(layer != null ? Title(layer) : "(missing)")}") { name = RowNameName };
            name.AddToClassList(LdpStyle.RowName);
            row.Add(name);
            if (layer == null)
                return;

            row.tooltip = layer.DisplayName;

            var summary = layer.SettingsSummary;
            if (layer.Strength < 1f)
            {
                var strength = $"{Mathf.RoundToInt(layer.Strength * 100f)}%";
                summary = string.IsNullOrEmpty(summary) ? strength : $"{summary}, {strength}";
            }

            if (!string.IsNullOrEmpty(summary))
            {
                var label = new Label(summary) { name = RowSummaryName };
                label.AddToClassList(LdpStyle.RowSummary);
                row.Add(label);
            }

            if (layer.AreaOfEffect.Limit)
            {
                var area = new Label("area")
                {
                    name = RowAreaName,
                    tooltip = layer.AreaOfEffect.Invert ? "Limited to outside an area" : "Limited to an area",
                };
                area.AddToClassList(LdpStyle.Badge);
                row.Add(area);
            }

            var warning = layer.GetWarning(profile.Layers, index);
            if (!string.IsNullOrEmpty(warning))
            {
                var icon = new Image
                {
                    name = RowWarningName,
                    image = EditorGUIUtility.IconContent("console.warnicon.sml").image,
                    tooltip = warning,
                };
                icon.AddToClassList(LdpStyle.RowIcon);
                row.Add(icon);
            }
        }

        // "East islands (Archipelago Mask)" for a named layer, so its type is never hidden; the list and the box title share it.
        private static string Title(HeightLayer layer)
        {
            return string.IsNullOrWhiteSpace(layer.CustomName) ? layer.DisplayName : $"{layer.CustomName} ({layer.DisplayName})";
        }

        // The layer's name first, then its settings under the headings of LayerFieldLayout, then any field no group names.
        private void AddLayerFields(HeightLayer layer, SerializedProperty property)
        {
            detailsFields.Add(new PropertyField(property.FindPropertyRelative("customName"), "Name") { name = LayerNameFieldName });

            // The layer's own fields, in declaration order. Not among them: Enabled (the toggle in the list), the name
            // (above) and the area of effect (declared by every layer: it goes last, in its own foldout).
            var remaining = new List<string>();
            var end = property.GetEndProperty();
            var child = property.Copy();
            var enterChildren = true;
            while (child.NextVisible(enterChildren) && !SerializedProperty.EqualContents(child, end))
            {
                enterChildren = false;
                if (child.name != "enabled" && child.name != "customName" && child.name != "areaOfEffect")
                    remaining.Add(child.name);
            }

            foreach (var group in LayerFieldLayout.For(layer))
            {
                // Not every layer of a family has every field (only Ridged Noise has Sharpness).
                var fields = new List<string>();
                foreach (var field in group.Fields)
                {
                    if (remaining.Remove(field))
                        fields.Add(field);
                }

                if (fields.Count == 0)
                    continue;

                var groupName = GroupNamePrefix + group.Title.ToLowerInvariant();
                VisualElement container;
                if (group.Foldout)
                {
                    container = LdpStyle.CreateGroup(group.Title, groupName, false);
                    container.AddToClassList(LdpStyle.SpacedGroup);
                }
                else
                {
                    container = new VisualElement { name = groupName };
                    var title = new Label(group.Title.ToUpperInvariant());
                    title.AddToClassList(LdpStyle.Subheading);
                    container.Add(title);
                }

                foreach (var field in fields)
                    container.Add(new PropertyField(property.FindPropertyRelative(field)));
                detailsFields.Add(container);
            }

            if (remaining.Count == 0)
                return;

            var other = new VisualElement { name = GroupNamePrefix + "other" };
            var otherTitle = new Label("SETTINGS");
            otherTitle.AddToClassList(LdpStyle.Subheading);
            other.Add(otherTitle);
            foreach (var field in remaining)
                other.Add(new PropertyField(property.FindPropertyRelative(field)));
            detailsFields.Add(other);
        }

        private void SetEnabled(int index, bool enabled)
        {
            Undo.RecordObject(profile, "Toggle Terrain Layer");
            profile.Layers[index].Enabled = enabled;
            EditorUtility.SetDirty(profile);
            OnProfileChanged();
        }

        private void Select(int index)
        {
            if (index == selectedIndex)
                return;

            selectedIndex = index;
            Rebuild();
            SelectionChanged?.Invoke();
        }

        private void RebuildDetails()
        {
            if (selectedIndex >= Count || profile.Layers[selectedIndex] == null)
            {
                detailsFields.Unbind();
                detailsFields.Clear();
                details.style.display = DisplayStyle.None;
                detailsIndex = -1;
                return;
            }

            details.style.display = DisplayStyle.Flex;
            var layer = profile.Layers[selectedIndex];

            // Keep the bound fields while editing the same layer, so typing doesn't lose focus.
            if (detailsIndex != selectedIndex || detailsType != layer.GetType() || detailsFields.childCount == 0)
            {
                detailsIndex = selectedIndex;
                detailsType = layer.GetType();
                detailsFields.Unbind();
                detailsFields.Clear();

                var property = profileObject.FindProperty("layers").GetArrayElementAtIndex(selectedIndex);
                AddLayerFields(layer, property);

                areaFields = new AreaOfEffectFields(property.FindPropertyRelative("areaOfEffect"));
                detailsFields.Add(areaFields);
                detailsFields.Bind(profileObject);
            }

            areaFields?.Refresh(profileObject);
            detailsTitle.text = $"Selected Layer: {Title(layer)}";

            var description = layer.Description;
            detailsAboutText.text = description;
            detailsAbout.style.display = string.IsNullOrEmpty(description) ? DisplayStyle.None : DisplayStyle.Flex;

            var info = terrainResolution > 1 ? layer.GetInfo(terrainResolution) : null;
            detailsInfo.text = info;
            detailsInfo.style.display = string.IsNullOrEmpty(info) ? DisplayStyle.None : DisplayStyle.Flex;

            var warning = layer.GetWarning(profile.Layers, selectedIndex);
            detailsWarning.text = warning;
            detailsWarning.style.display = string.IsNullOrEmpty(warning) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void ShowTemplateMenu()
        {
            var menu = new GenericMenu();
            foreach (TerrainTemplate template in Enum.GetValues(typeof(TerrainTemplate)))
            {
                var chosen = template;
                menu.AddItem(new GUIContent(ObjectNames.NicifyVariableName(template.ToString())), false, () => StartFromTemplate(chosen));
            }

            menu.AddSeparator(string.Empty);
            var guids = AssetDatabase.FindAssets("t:TerrainProfile");
            if (guids.Length == 0)
            {
                menu.AddDisabledItem(new GUIContent("From Profile/(no profiles in the project)"));
            }
            else
            {
                foreach (var guid in guids)
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var source = AssetDatabase.LoadAssetAtPath<TerrainProfile>(path);
                    if (source == null || source == profile)
                        continue;

                    menu.AddItem(new GUIContent("From Profile/" + source.name), false, () => StartFromProfile(source));
                }
            }

            menu.ShowAsContext();
        }

        internal bool StartFromTemplate(TerrainTemplate template)
        {
            var name = ObjectNames.NicifyVariableName(template.ToString());
            return StartFrom($"Start from '{name}'?", mode =>
            {
                Undo.RecordObject(profile, "Start Terrain Profile from Template");
                profile.ApplyTemplate(template, mode);
            });
        }

        internal bool StartFromProfile(TerrainProfile source)
        {
            return StartFrom($"Start from '{source.name}'?", mode =>
            {
                Undo.RecordObject(profile, "Start Terrain Profile from Profile");
                profile.ApplyTemplate(source, mode);
            });
        }

        // An empty profile is just filled. Otherwise the user decides between replacing the layers and adding to them,
        // so a template never throws their work away without asking. Returns whether anything was applied.
        private bool StartFrom(string title, Action<TemplateMode> apply)
        {
            var mode = TemplateMode.Replace;
            if (Count > 0)
            {
                var message = $"This profile already has {Count} layer{(Count == 1 ? string.Empty : "s")}.\n\n" +
                              "Replace them (and the sea level), or add the new layers after the existing ones?";
                var chosen = ChooseMode(title, message);
                if (chosen == null)
                    return false;
                mode = chosen.Value;
            }

            apply(mode);
            EditorUtility.SetDirty(profile);
            selectedIndex = mode == TemplateMode.Replace ? 0 : Mathf.Max(0, Count - 1);
            detailsIndex = -1;
            OnProfileChanged();
            return true;
        }

        private static TemplateMode? AskWithDialog(string title, string message)
        {
            switch (EditorUtility.DisplayDialogComplex(title, message, "Replace layers", "Cancel", "Add to existing"))
            {
                case 0:
                    return TemplateMode.Replace;
                case 2:
                    return TemplateMode.Append;
                default:
                    return null;
            }
        }

        internal const string CustomGroupTitle = "Custom";

        [NoAutoStaticsCleanup]
        private static readonly (string Title, Type[] Members)[] BuiltInGroups =
        {
            ("Shape", new[] { typeof(NoiseLayer), typeof(RidgedNoiseLayer), typeof(TerraceLayer), typeof(CraterLayer) }),
            ("Masks", new[] { typeof(IslandMaskLayer), typeof(ArchipelagoMaskLayer) }),
            ("Erosion and Water", new[] { typeof(HydraulicErosionLayer), typeof(ThermalErosionLayer), typeof(RiverLayer) }),
        };

        private void ShowAddMenu()
        {
            var menu = new GenericMenu();
            foreach (var group in AddMenuGroups(AddableLayerTypes()))
            {
                if (menu.GetItemCount() > 0)
                    menu.AddSeparator(string.Empty);

                menu.AddDisabledItem(new GUIContent(group.Title));
                foreach (var (label, type) in group.Items)
                    menu.AddItem(new GUIContent("    " + label), false, () => AddLayer(type));
            }

            menu.ShowAsContext();
        }

        // The "+" menu's groups, in the order layers usually go in a stack, each sorted by name. Built-in layers are listed
        // by exact type, so everything else (a project's own layers, subclasses of ours included) ends up under Custom.
        // Groups with nothing to offer are left out.
        internal static List<(string Title, List<(string Label, Type Type)> Items)> AddMenuGroups(IEnumerable<Type> types)
        {
            var remaining = types.ToList();
            var groups = new List<(string Title, List<(string Label, Type Type)> Items)>();
            foreach (var (title, members) in BuiltInGroups)
                AddGroup(title, remaining.Where(members.Contains).ToList());

            AddGroup(CustomGroupTitle, remaining.Where(t => !BuiltInGroups.Any(g => g.Members.Contains(t))).ToList());
            return groups;

            void AddGroup(string title, List<Type> members)
            {
                if (members.Count == 0)
                    return;

                var items = members
                    .Select(t => (Label: MenuLabel((HeightLayer)Activator.CreateInstance(t)), Type: t))
                    .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                groups.Add((title, items));
            }
        }

        // Every layer type the "+" menu offers: the built-in ones and the project's own, but not the helpers that
        // test assemblies declare (they're compiled when a project lists a package under "testables").
        internal static IEnumerable<Type> AddableLayerTypes()
        {
            return TypeCache.GetTypesDerivedFrom<HeightLayer>()
                .Where(t => !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null && !IsTestAssembly(t.Assembly));
        }

        private static bool IsTestAssembly(Assembly assembly)
        {
            return assembly.GetReferencedAssemblies().Any(reference => reference.Name == "nunit.framework");
        }

        // The layer's name and, when it has one, a few words on what it is for.
        internal static string MenuLabel(HeightLayer layer)
        {
            return string.IsNullOrEmpty(layer.Summary) ? layer.DisplayName : $"{layer.DisplayName} - {layer.Summary}";
        }

        internal HeightLayer AddLayer(Type type)
        {
            Undo.RecordObject(profile, "Add Terrain Layer");
            var layer = (HeightLayer)Activator.CreateInstance(type);
            profile.Layers.Add(layer);
            EditorUtility.SetDirty(profile);
            selectedIndex = Count - 1;
            OnProfileChanged();
            return layer;
        }

        /// <summary>
        /// Copies the selected layer, with all its settings (its area of effect included), right below it, and selects the copy.
        /// The copy shares nothing with the original. Returns it, or null when no layer is selected.
        /// </summary>
        internal HeightLayer DuplicateSelected()
        {
            if (selectedIndex >= Count || profile.Layers[selectedIndex] == null)
                return null;

            Undo.RecordObject(profile, "Duplicate Terrain Layer");
            var copy = profile.Layers[selectedIndex].Clone();
            profile.Layers.Insert(selectedIndex + 1, copy);
            EditorUtility.SetDirty(profile);
            selectedIndex++;
            detailsIndex = -1;
            OnProfileChanged();
            return copy;
        }

        internal void RemoveSelected()
        {
            if (selectedIndex >= Count)
                return;

            Undo.RecordObject(profile, "Remove Terrain Layer");
            profile.Layers.RemoveAt(selectedIndex);
            EditorUtility.SetDirty(profile);
            detailsIndex = -1;
            OnProfileChanged();
        }

        internal void MoveSelected(int direction)
        {
            var target = selectedIndex + direction;
            if (selectedIndex >= Count || target < 0 || target >= Count)
                return;

            Undo.RecordObject(profile, "Move Terrain Layer");
            var layers = profile.Layers;
            (layers[selectedIndex], layers[target]) = (layers[target], layers[selectedIndex]);
            EditorUtility.SetDirty(profile);
            selectedIndex = target;
            detailsIndex = -1;
            OnProfileChanged();
        }
    }
}
