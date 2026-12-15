using System;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Terrains
{
    /// <summary>
    /// Texture profile editor shared by the engine's Inspector and the profile asset's Inspector: the base layer, the rule
    /// stack (enable toggles, reorder, add, remove) and the selected rule's fields in a box.
    /// </summary>
    internal sealed class TextureProfileView : VisualElement
    {
        internal const string BaseLayerFieldName = "texture-base-layer";
        internal const string RuleListName = "texture-rules";
        internal const string RuleRowClass = "texture-rule-row";
        internal const string AddButtonName = "texture-rule-add";
        internal const string RemoveButtonName = "texture-rule-remove";
        internal const string MoveUpButtonName = "texture-rule-up";
        internal const string MoveDownButtonName = "texture-rule-down";
        internal const string ListCardName = "texture-rule-list-card";
        internal const string RiverOptionsName = "texture-rule-river-options";
        internal const string DetailsName = "texture-rule-details";
        internal const string DetailsTitleName = "texture-rule-details-title";
        internal const string RuleWarningName = "texture-rule-warning";
        internal const string SettingsCardName = "texture-settings-card";
        internal const string DuplicateButtonName = "texture-rule-duplicate";
        internal const string RuleNameFieldName = "texture-rule-name";
        internal const string NoiseOptionsName = "texture-rule-noise-options";
        internal const string GroupNamePrefix = "texture-rule-group-";
        internal const string RowNameName = "texture-rule-row-name";
        internal const string RowSwatchName = "texture-rule-row-swatch";
        internal const string RowSummaryName = "texture-rule-row-summary";
        internal const string RowNoiseName = "texture-rule-row-noise";
        internal const string RowRiversName = "texture-rule-row-rivers";
        internal const string RowWarningName = "texture-rule-row-warning";

        private readonly VisualElement content;
        private readonly PropertyField baseLayerField;
        private readonly VisualElement ruleList;
        private readonly Button removeButton;
        private readonly Button duplicateButton;
        private readonly Button upButton;
        private readonly Button downButton;
        private readonly VisualElement details;
        private readonly Label detailsTitle;
        private readonly VisualElement detailsFields;
        private readonly HelpBox detailsWarning;

        private VisualElement riverOptions;
        private VisualElement noiseOptions;
        private TextureProfile profile;
        private SerializedObject profileObject;
        private VisualElement tracker;
        private int selectedIndex;
        private int detailsIndex = -1;

        /// <summary>Raised after the profile changes (edits, add/remove/reorder, Undo).</summary>
        public event Action ProfileChanged;

        /// <param name="profileRow">The engine Inspector's profile field, shown first in the settings card; none in the asset's own Inspector.</param>
        public TextureProfileView(VisualElement profileRow = null)
        {
            LdpStyle.Apply(this);

            // The profile row must show even without a profile, so this card sits outside the content that needs one.
            var settingsCard = new VisualElement { name = SettingsCardName };
            settingsCard.AddToClassList(LdpStyle.Card);
            var settingsTitle = new Label("Texturing");
            settingsTitle.AddToClassList(LdpStyle.CardTitle);
            settingsTitle.AddToClassList(LdpStyle.CardHeading);
            settingsCard.Add(settingsTitle);
            if (profileRow != null)
                settingsCard.Add(profileRow);
            baseLayerField = new PropertyField { name = BaseLayerFieldName, label = "Base Layer" };
            settingsCard.Add(baseLayerField);
            Add(settingsCard);

            content = new VisualElement();
            Add(content);

            var title = new Label("Rules");
            title.AddToClassList(LdpStyle.CardTitle);
            title.AddToClassList(LdpStyle.CardHeading);
            var listCard = new VisualElement { name = ListCardName };
            listCard.AddToClassList(LdpStyle.Card);
            content.Add(listCard);
            listCard.Add(title);

            ruleList = new VisualElement { name = RuleListName };
            ruleList.style.marginTop = 2;
            listCard.Add(ruleList);

            var buttons = new VisualElement();
            buttons.AddToClassList(LdpStyle.ListButtons);
            upButton = new Button(() => MoveSelected(-1)) { name = MoveUpButtonName, text = "▲", tooltip = "Move the selected rule up (painted earlier, so later rules paint over it)" };
            downButton = new Button(() => MoveSelected(1)) { name = MoveDownButtonName, text = "▼", tooltip = "Move the selected rule down (painted later, over the ones above)" };
            removeButton = new Button(RemoveSelected) { name = RemoveButtonName, text = "-", tooltip = "Remove the selected rule" };
            buttons.Add(upButton);
            buttons.Add(downButton);
            buttons.Add(new Button(() => AddRule()) { name = AddButtonName, text = "+", tooltip = "Add a rule" });
            duplicateButton = new Button(() => DuplicateSelected())
            {
                name = DuplicateButtonName,
                text = "Duplicate",
                tooltip = "Copy the selected rule, with all its settings, right below it",
            };
            buttons.Add(duplicateButton);
            buttons.Add(removeButton);
            listCard.Add(buttons);

            details = new VisualElement { name = DetailsName };
            details.AddToClassList(LdpStyle.Card);

            detailsTitle = new Label { name = DetailsTitleName };
            detailsTitle.AddToClassList(LdpStyle.CardTitle);
            details.Add(detailsTitle);

            detailsFields = new VisualElement();
            details.Add(detailsFields);

            detailsWarning = new HelpBox(string.Empty, HelpBoxMessageType.Warning) { name = RuleWarningName };
            detailsWarning.style.marginTop = 4;
            details.Add(detailsWarning);
            content.Add(details);
        }

        public TextureProfile Profile => profile;

        public int SelectedIndex
        {
            get => selectedIndex;
            set
            {
                selectedIndex = Mathf.Max(0, value);
                Rebuild();
            }
        }

        public void SetProfile(TextureProfile value)
        {
            if (profile == value && profileObject != null)
                return;

            profile = value;
            profileObject = profile != null ? new SerializedObject(profile) : null;
            detailsIndex = -1;

            // Rebuilds when the asset changes from anywhere: this view, another Inspector, or Undo.
            tracker?.RemoveFromHierarchy();
            tracker = null;
            baseLayerField.Unbind();
            if (profileObject != null)
            {
                tracker = new VisualElement();
                Add(tracker);
                tracker.TrackSerializedObjectValue(profileObject, _ => OnProfileChanged());
                baseLayerField.BindProperty(profileObject.FindProperty("baseLayer"));
            }

            Rebuild();
        }

        private int Count => profile != null ? profile.Rules.Count : 0;

        private void OnProfileChanged()
        {
            Rebuild();
            ProfileChanged?.Invoke();
        }

        private void Rebuild()
        {
            content.style.display = profile != null ? DisplayStyle.Flex : DisplayStyle.None;
            baseLayerField.style.display = content.style.display;
            if (profile == null)
                return;

            profileObject.Update();
            selectedIndex = Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, Count - 1));

            ruleList.Clear();
            for (var i = 0; i < Count; i++)
                ruleList.Add(CreateRow(i));

            removeButton.SetEnabled(selectedIndex < Count);
            duplicateButton.SetEnabled(selectedIndex < Count && profile.Rules[selectedIndex] != null);
            upButton.SetEnabled(selectedIndex > 0 && selectedIndex < Count);
            downButton.SetEnabled(selectedIndex < Count - 1);
            RebuildDetails();
        }

        private VisualElement CreateRow(int index)
        {
            var rule = profile.Rules[index];
            var row = new VisualElement();
            row.AddToClassList(RuleRowClass);
            row.AddToClassList(LdpStyle.Row);
            LdpStyle.SetRowSelected(row, index == selectedIndex);

            var toggle = new Toggle { value = rule != null && rule.Enabled, tooltip = "Enabled" };
            toggle.RegisterValueChangedCallback(evt => SetEnabled(index, evt.newValue));
            row.Add(toggle);

            FillRow(row, rule, index);

            row.RegisterCallback<ClickEvent>(_ => Select(index));
            return row;
        }

        // After the toggle: the texture, the number and name, then where the rule paints and its marks.
        private static void FillRow(VisualElement row, TextureRule rule, int index)
        {
            var layer = rule != null ? rule.Layer : null;
            var swatch = new Image
            {
                name = RowSwatchName,
                image = layer != null ? layer.diffuseTexture : null,
                scaleMode = ScaleMode.ScaleAndCrop,
            };
            swatch.AddToClassList(LdpStyle.RowSwatch);
            row.Add(swatch);

            var name = new Label($"{index + 1}  {(rule != null ? Title(rule) : "(missing)")}") { name = RowNameName };
            name.AddToClassList(LdpStyle.RowName);
            row.Add(name);
            if (rule == null)
                return;

            row.tooltip = rule.DisplayName;

            var summary = new Label(rule.SettingsSummary) { name = RowSummaryName };
            summary.AddToClassList(LdpStyle.RowSummary);
            row.Add(summary);

            if (rule.NoiseAmount > 0f)
                row.Add(Badge(RowNoiseName, "noise", "Broken up by noise"));
            if (rule.NearRivers)
                row.Add(Badge(RowRiversName, "river", "Paints only near rivers"));

            var warning = Warning(rule);
            if (warning != null)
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

        // "Cliffs (Rock)" for a named rule, so its texture is never hidden; the list and the box title share it.
        private static string Title(TextureRule rule)
        {
            return string.IsNullOrWhiteSpace(rule.CustomName) ? rule.DisplayName : $"{rule.CustomName} ({rule.DisplayName})";
        }

        private static Label Badge(string name, string text, string tooltip)
        {
            var badge = new Label(text) { name = name, tooltip = tooltip };
            badge.AddToClassList(LdpStyle.Badge);
            return badge;
        }

        // The rule's name, then its settings under headings. A new TextureRule field needs a line here.
        private void AddRuleFields(SerializedProperty rule)
        {
            detailsFields.Add(new PropertyField(rule.FindPropertyRelative("customName"), "Name") { name = RuleNameFieldName });

            var paint = AddGroup("paint", "PAINT");
            paint.Add(Field(rule, "layer"));
            paint.Add(Field(rule, "strength"));

            var height = AddGroup("height", "HEIGHT (METERS)");
            height.Add(Field(rule, "heightReference", "Measured From"));
            height.Add(Field(rule, "minHeight"));
            height.Add(Field(rule, "maxHeight"));
            height.Add(Field(rule, "heightBlend", "Blend"));

            var slope = AddGroup("slope", "SLOPE (DEGREES)");
            slope.Add(Field(rule, "minSlope"));
            slope.Add(Field(rule, "maxSlope"));
            slope.Add(Field(rule, "slopeBlend", "Blend"));

            var curvature = AddGroup("curvature", "CURVATURE (METERS)");
            curvature.Add(Field(rule, "minCurvature"));
            curvature.Add(Field(rule, "maxCurvature"));
            curvature.Add(Field(rule, "curvatureRadius", "Radius"));
            curvature.Add(Field(rule, "curvatureBlend", "Blend"));

            // Each option's dependent fields sit right under it, indented.
            var variation = AddGroup("variation", "VARIATION");
            variation.Add(Field(rule, "noiseAmount"));
            noiseOptions = Indented(NoiseOptionsName, Field(rule, "noiseScale"));
            variation.Add(noiseOptions);
            variation.Add(Field(rule, "nearRivers"));
            riverOptions = Indented(RiverOptionsName, Field(rule, "riverDistance"), Field(rule, "riverBlend"));
            variation.Add(riverOptions);
        }

        private VisualElement AddGroup(string name, string title)
        {
            var group = new VisualElement { name = GroupNamePrefix + name };
            var label = new Label(title);
            label.AddToClassList(LdpStyle.Subheading);
            group.Add(label);
            detailsFields.Add(group);
            return group;
        }

        private static PropertyField Field(SerializedProperty rule, string name, string label = null)
        {
            var property = rule.FindPropertyRelative(name);
            return label == null ? new PropertyField(property) : new PropertyField(property, label);
        }

        private static VisualElement Indented(string name, params VisualElement[] children)
        {
            var container = new VisualElement { name = name };
            container.style.marginLeft = 15f;
            foreach (var child in children)
                container.Add(child);
            return container;
        }

        private void SetEnabled(int index, bool enabled)
        {
            Undo.RecordObject(profile, "Toggle Texture Rule");
            profile.Rules[index].Enabled = enabled;
            EditorUtility.SetDirty(profile);
            OnProfileChanged();
        }

        private void Select(int index)
        {
            if (index == selectedIndex)
                return;

            selectedIndex = index;
            Rebuild();
        }

        private void RebuildDetails()
        {
            if (selectedIndex >= Count || profile.Rules[selectedIndex] == null)
            {
                detailsFields.Unbind();
                detailsFields.Clear();
                details.style.display = DisplayStyle.None;
                detailsIndex = -1;
                return;
            }

            details.style.display = DisplayStyle.Flex;
            var rule = profile.Rules[selectedIndex];

            // Keep the bound fields while editing the same rule, so typing doesn't lose focus.
            if (detailsIndex != selectedIndex || detailsFields.childCount == 0)
            {
                detailsIndex = selectedIndex;
                detailsFields.Unbind();
                detailsFields.Clear();

                AddRuleFields(profileObject.FindProperty("rules").GetArrayElementAtIndex(selectedIndex));

                detailsFields.Bind(profileObject);
            }

            detailsTitle.text = $"Selected Rule: {Title(rule)}";
            noiseOptions.style.display = rule.NoiseAmount > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            riverOptions.style.display = rule.NearRivers ? DisplayStyle.Flex : DisplayStyle.None;

            var warning = Warning(rule);
            detailsWarning.text = warning;
            detailsWarning.style.display = string.IsNullOrEmpty(warning) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // A rule that paints nothing, and why.
        internal static string Warning(TextureRule rule)
        {
            if (rule.Layer == null)
                return "This rule has no Layer, so it paints nothing.";
            if (rule.Strength <= 0f)
                return "Strength is 0, so this rule paints nothing.";
            return null;
        }

        internal TextureRule AddRule()
        {
            Undo.RecordObject(profile, "Add Texture Rule");
            var rule = new TextureRule();
            profile.Rules.Add(rule);
            EditorUtility.SetDirty(profile);
            selectedIndex = Count - 1;
            OnProfileChanged();
            return rule;
        }

        /// <summary>
        /// Copies the selected rule, with all its settings, right below it, and selects the copy. Returns it, or null when no
        /// rule is selected.
        /// </summary>
        internal TextureRule DuplicateSelected()
        {
            if (selectedIndex >= Count || profile.Rules[selectedIndex] == null)
                return null;

            Undo.RecordObject(profile, "Duplicate Texture Rule");
            var copy = profile.Rules[selectedIndex].Clone();
            profile.Rules.Insert(selectedIndex + 1, copy);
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

            Undo.RecordObject(profile, "Remove Texture Rule");
            profile.Rules.RemoveAt(selectedIndex);
            EditorUtility.SetDirty(profile);
            detailsIndex = -1;
            OnProfileChanged();
        }

        internal void MoveSelected(int direction)
        {
            var target = selectedIndex + direction;
            if (selectedIndex >= Count || target < 0 || target >= Count)
                return;

            Undo.RecordObject(profile, "Move Texture Rule");
            var rules = profile.Rules;
            (rules[selectedIndex], rules[target]) = (rules[target], rules[selectedIndex]);
            EditorUtility.SetDirty(profile);
            selectedIndex = target;
            detailsIndex = -1;
            OnProfileChanged();
        }
    }
}
