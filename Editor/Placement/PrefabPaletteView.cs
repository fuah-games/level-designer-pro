using System;
using System.Globalization;
using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Placement
{
    /// <summary>
    /// Palette editor shared by the engine's Inspector and the palette asset's Inspector: a grid of prefab
    /// thumbnails to select an entry, Add/Remove buttons, and the selected entry's fields below.
    /// </summary>
    internal sealed class PrefabPaletteView : VisualElement
    {
        internal const string GridName = "palette-grid";
        internal const string TileClass = "palette-tile";
        internal const string AddButtonName = "palette-add";
        internal const string RemoveButtonName = "palette-remove";
        internal const string DetailsName = "palette-details";
        internal const string DetailsTitleName = "palette-details-title";
        internal const string RotationRangeName = "palette-rotation-range";
        internal const string ScaleRangeName = "palette-scale-range";
        internal const string SlopeRangeName = "palette-slope-range";
        internal const string HeightRangeName = "palette-height-range";
        internal const string NoiseRangeName = "palette-noise-range";
        internal const string CountRangeName = "palette-count-range";
        internal const string TiltOverrideName = "palette-tilt-override";
        internal const string TiltRangeName = "palette-tilt-range";
        internal const string TiltFadeName = "palette-tilt-fade";
        internal const string SinkRangeName = "palette-sink-range";

        internal const string ListCardName = "palette-list-card";
        internal const string OverridesTitleName = "palette-overrides-title";
        internal const string OrientationGroupName = "palette-group-orientation";
        internal const string SurfaceFiltersGroupName = "palette-group-surface-filters";
        internal const string NoiseGroupName = "palette-group-noise";
        internal const string RotationDefaultName = "palette-rotation-default";
        internal const string ScaleDefaultName = "palette-scale-default";
        internal const string SlopeDefaultName = "palette-slope-default";
        internal const string HeightDefaultName = "palette-height-default";
        internal const string NoiseDefaultName = "palette-noise-default";
        internal const string AlignmentDefaultName = "palette-alignment-default";
        internal const string TiltDefaultName = "palette-tilt-default";
        internal const string SinkDefaultName = "palette-sink-default";

        private const float TileSize = 64f;
        private const float IndentWidth = 15f;

        private readonly VisualElement grid;
        private readonly Button removeButton;
        private readonly VisualElement details;
        private readonly Label detailsTitle;
        private readonly VisualElement detailsFields;

        private PrefabPalette palette;
        private SerializedObject paletteObject;
        private VisualElement tracker;
        private int selectedIndex;
        private int detailsIndex = -1;
        private VisualElement rotationRange;
        private VisualElement scaleRange;
        private VisualElement slopeRange;
        private VisualElement heightRange;
        private VisualElement noiseRange;
        private VisualElement countRange;
        private VisualElement tiltOverride;
        private VisualElement tiltRange;
        private VisualElement tiltFade;
        private VisualElement sinkRange;
        private VisualElement alignmentRow;
        private VisualElement uniformScale;
        private VisualElement axisScale;
        private Foldout orientationGroup;
        private Foldout surfaceGroup;
        private Foldout noiseGroup;
        private Label rotationDefault;
        private Label scaleDefault;
        private Label slopeDefault;
        private Label heightDefault;
        private Label noiseDefault;
        private Label alignmentDefault;
        private Label tiltDefault;
        private Label sinkDefault;
        private PrefabGenerationSettings defaults;

        /// <summary>Raised when the user selects another entry, with its index.</summary>
        public event Action<int> SelectionChanged;

        /// <summary>Raised after the palette's entries change (edits, Add/Remove, Undo).</summary>
        public event Action PaletteChanged;

        public PrefabPaletteView()
        {
            LdpStyle.Apply(this);
            grid = new VisualElement { name = GridName };
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            var listCard = new VisualElement { name = ListCardName };
            listCard.AddToClassList(LdpStyle.Card);
            listCard.Add(grid);
            Add(listCard);

            var buttons = new VisualElement();
            buttons.AddToClassList(LdpStyle.ListButtons);
            buttons.Add(new Button(AddEntry) { name = AddButtonName, text = "+", tooltip = "Add an entry" });
            removeButton = new Button(RemoveSelectedEntry) { name = RemoveButtonName, text = "-", tooltip = "Remove the selected entry" };
            buttons.Add(removeButton);
            listCard.Add(buttons);

            // The selected entry's fields sit in their own box, apart from the thumbnails.
            details = new VisualElement { name = DetailsName };
            details.AddToClassList(LdpStyle.Card);
            details.AddToClassList(LdpStyle.Divided);

            detailsTitle = new Label { name = DetailsTitleName };
            detailsTitle.AddToClassList(LdpStyle.CardTitle);
            details.Add(detailsTitle);

            detailsFields = new VisualElement();
            details.Add(detailsFields);
            Add(details);
        }

        public PrefabPalette Palette => palette;

        public int SelectedIndex
        {
            get => selectedIndex;
            set
            {
                selectedIndex = Mathf.Max(0, value);
                Rebuild();
            }
        }

        /// <summary>
        /// The engine's rules, shown next to each override that is off so you see what applies. Null (a palette asset's
        /// own Inspector, which belongs to no engine) hides them.
        /// </summary>
        internal void SetDefaults(PrefabGenerationSettings value)
        {
            defaults = value;
            if (selectedIndex < Count && detailsFields.childCount > 0)
                RefreshEntryState(palette.Entries[selectedIndex]);
        }

        public void SetPalette(PrefabPalette value)
        {
            if (palette == value && paletteObject != null)
                return;

            palette = value;
            paletteObject = palette != null ? new SerializedObject(palette) : null;
            detailsIndex = -1;

            // Rebuilds when the asset changes from anywhere: this view, another Inspector, or Undo.
            // Each palette gets its own tracker element, so switching palettes drops the old tracking.
            tracker?.RemoveFromHierarchy();
            tracker = null;
            if (paletteObject != null)
            {
                tracker = new VisualElement();
                Add(tracker);
                tracker.TrackSerializedObjectValue(paletteObject, _ => OnPaletteChanged());
            }

            Rebuild();
        }

        private int Count => palette != null ? palette.Entries.Count : 0;

        private void OnPaletteChanged()
        {
            Rebuild();
            PaletteChanged?.Invoke();
        }

        private void Rebuild()
        {
            style.display = palette != null ? DisplayStyle.Flex : DisplayStyle.None;
            paletteObject?.Update();

            RebuildGrid();
            removeButton.SetEnabled(selectedIndex < Count);
            RebuildDetails();
        }

        private void RebuildGrid()
        {
            grid.Clear();
            var loading = false;

            for (var i = 0; i < Count; i++)
            {
                var entry = palette.Entries[i];
                var tile = CreateTile(entry, i == selectedIndex, out var tileLoading);
                var index = i;
                tile.RegisterCallback<ClickEvent>(_ => Select(index));
                grid.Add(tile);
                loading |= tileLoading;
            }

            // Asset previews render asynchronously; check again until they are ready.
            if (loading)
                schedule.Execute(RebuildGrid).StartingIn(100);
        }

        private static VisualElement CreateTile(PaletteEntry entry, bool selected, out bool loading)
        {
            var prefab = entry?.Prefab;
            var tile = new VisualElement { tooltip = prefab != null ? prefab.name : "No prefab" };
            tile.AddToClassList(TileClass);
            tile.style.width = TileSize + 8;
            tile.style.marginRight = 4;
            tile.style.marginBottom = 4;
            tile.style.paddingTop = 2;
            tile.style.paddingBottom = 2;
            tile.style.alignItems = Align.Center;
            tile.AddToClassList(LdpStyle.Tile);
            tile.EnableInClassList(LdpStyle.TileSelected, selected);
            if (entry == null || !entry.Enabled)
                tile.style.opacity = 0.4f;

            Texture preview = null;
            loading = false;
            if (prefab != null)
            {
                preview = AssetPreview.GetAssetPreview(prefab);
                // The per-object overload changed from int to EntityId across Unity 6 versions; this one works in all.
                loading = preview == null && AssetPreview.IsLoadingAssetPreviews();
                if (preview == null)
                    preview = AssetPreview.GetMiniThumbnail(prefab);
            }

            var image = new Image { image = preview, scaleMode = ScaleMode.ScaleToFit };
            image.style.width = TileSize;
            image.style.height = TileSize;
            tile.Add(image);

            var label = new Label(prefab != null ? prefab.name : "None");
            label.style.fontSize = 10;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.maxWidth = TileSize + 4;
            tile.Add(label);

            return tile;
        }

        private void Select(int index)
        {
            if (index == selectedIndex)
                return;

            selectedIndex = index;
            Rebuild();
            SelectionChanged?.Invoke(index);
        }

        internal void AddEntry()
        {
            Undo.RecordObject(palette, "Add Palette Entry");
            palette.Add(null);
            EditorUtility.SetDirty(palette);

            // Report the new selection first: listeners refreshing on PaletteChanged read it back.
            selectedIndex = Count - 1;
            SelectionChanged?.Invoke(selectedIndex);
            OnPaletteChanged();
        }

        internal void RemoveSelectedEntry()
        {
            if (selectedIndex >= Count)
                return;

            Undo.RecordObject(palette, "Remove Palette Entry");
            palette.Entries.RemoveAt(selectedIndex);
            EditorUtility.SetDirty(palette);

            var previous = selectedIndex;
            selectedIndex = Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, Count - 1));
            if (selectedIndex != previous)
                SelectionChanged?.Invoke(selectedIndex);
            OnPaletteChanged();
        }

        private void RebuildDetails()
        {
            if (selectedIndex >= Count)
            {
                detailsFields.Unbind();
                detailsFields.Clear();
                details.style.display = DisplayStyle.None;
                detailsIndex = -1;
                return;
            }

            details.style.display = DisplayStyle.Flex;

            // Keep the bound fields while editing the same entry, so typing doesn't lose focus.
            if (detailsIndex != selectedIndex || detailsFields.childCount == 0)
            {
                detailsIndex = selectedIndex;
                detailsFields.Unbind();
                detailsFields.Clear();

                var entry = paletteObject.FindProperty("entries").GetArrayElementAtIndex(selectedIndex);
                detailsFields.Add(Field(entry, "prefab", "Prefab", typeof(GameObject)));
                detailsFields.Add(Field(entry, "enabled", "Enabled"));
                detailsFields.Add(Field(entry, "weight", "Weight"));
                detailsFields.Add(Field(entry, "placeAsTerrainTree", "Place as Terrain Tree"));

                detailsFields.Add(Field(entry, "limitCount", "Limit Count"));
                countRange = Indented(Field(entry, "minCount", "Min Count"), Field(entry, "maxCount", "Max Count"));
                countRange.name = CountRangeName;
                detailsFields.Add(countRange);

                AddOverrides(entry);

                detailsFields.Bind(paletteObject);
            }

            var selected = palette.Entries[selectedIndex];
            detailsTitle.text = $"Selected Entry: {(selected.Prefab != null ? selected.Prefab.name : "None")}";
            RefreshEntryState(selected);
        }

        // The entry's exceptions to the engine's rules, grouped and named like them.
        private void AddOverrides(SerializedProperty entry)
        {
            var title = new Label("Overrides") { name = OverridesTitleName };
            title.AddToClassList(LdpStyle.CardTitle);
            title.style.marginTop = 6;
            detailsFields.Add(title);

            orientationGroup = LdpStyle.CreateGroup("Orientation", OrientationGroupName, false);
            surfaceGroup = LdpStyle.CreateGroup("Surface Filters", SurfaceFiltersGroupName, false);
            noiseGroup = LdpStyle.CreateGroup("Noise", NoiseGroupName, false);

            alignmentDefault = DefaultLabel(AlignmentDefaultName);
            alignmentDefault.style.marginLeft = IndentWidth;
            alignmentRow = new VisualElement();
            alignmentRow.Add(Field(entry, "alignment", "Alignment"));
            alignmentRow.Add(alignmentDefault);
            orientationGroup.Add(alignmentRow);

            // The tilt limit only matters for entries that follow the ground, so it hides for Keep Upright.
            tiltFade = Indented(Field(entry, "fadeUntil", "Fade Until"));
            tiltFade.name = TiltFadeName;
            tiltRange = Indented(Field(entry, "maxTilt", "Max Tilt"), Field(entry, "tiltFallback", "On Steeper Ground"), tiltFade);
            tiltRange.name = TiltRangeName;
            tiltOverride = new VisualElement { name = TiltOverrideName };
            tiltOverride.Add(OverrideRow(entry, "overrideTilt", "Override Tilt Limit", TiltDefaultName, out tiltDefault));
            tiltOverride.Add(tiltRange);
            orientationGroup.Add(tiltOverride);

            orientationGroup.Add(OverrideRow(entry, "overrideRotation", "Override Rotation", RotationDefaultName, out rotationDefault));
            rotationRange = Indented(Field(entry, "minRotation", "Min Angle"), Field(entry, "maxRotation", "Max Angle"));
            rotationRange.name = RotationRangeName;
            orientationGroup.Add(rotationRange);

            orientationGroup.Add(OverrideRow(entry, "overrideScale", "Override Scale", ScaleDefaultName, out scaleDefault));
            uniformScale = Indented(Field(entry, "minScale", "Min Scale"), Field(entry, "maxScale", "Max Scale"));
            axisScale = Indented(Field(entry, "minAxisScale", "Min Axis Scale"), Field(entry, "maxAxisScale", "Max Axis Scale"));
            scaleRange = Indented(Field(entry, "scalePerAxis", "Per Axis"), uniformScale, axisScale);
            uniformScale.style.marginLeft = 0;
            axisScale.style.marginLeft = 0;
            scaleRange.name = ScaleRangeName;
            orientationGroup.Add(scaleRange);

            orientationGroup.Add(OverrideRow(entry, "overrideSink", "Override Sink", SinkDefaultName, out sinkDefault));
            sinkRange = Indented(Field(entry, "sink", "Sink"));
            sinkRange.name = SinkRangeName;
            orientationGroup.Add(sinkRange);

            surfaceGroup.Add(OverrideRow(entry, "overrideSlope", "Override Slope", SlopeDefaultName, out slopeDefault));
            slopeRange = Indented(Field(entry, "minSlope", "Min Slope"), Field(entry, "maxSlope", "Max Slope"));
            slopeRange.name = SlopeRangeName;
            surfaceGroup.Add(slopeRange);

            surfaceGroup.Add(OverrideRow(entry, "overrideHeight", "Override Height", HeightDefaultName, out heightDefault));
            heightRange = Indented(Field(entry, "minHeight", "Min Height"), Field(entry, "maxHeight", "Max Height"));
            heightRange.name = HeightRangeName;
            surfaceGroup.Add(heightRange);

            noiseGroup.Add(OverrideRow(entry, "overrideNoise", "Override Noise", NoiseDefaultName, out noiseDefault));
            noiseRange = Indented(Field(entry, "noiseScale", "Noise Scale"), Field(entry, "coverage", "Coverage"));
            noiseRange.name = NoiseRangeName;
            noiseGroup.Add(noiseRange);

            detailsFields.Add(orientationGroup);
            detailsFields.Add(surfaceGroup);
            detailsFields.Add(noiseGroup);
        }

        private void RefreshEntryState(PaletteEntry selected)
        {
            // Terrain trees always stand upright, so alignment and tilt don't apply to them.
            var tree = selected.PlaceAsTerrainTree;
            var aligns = !tree && selected.Alignment != EntryAlignment.KeepUpright;
            alignmentRow.style.display = Display(!tree);
            uniformScale.style.display = Display(!selected.ScalePerAxis);
            axisScale.style.display = Display(selected.ScalePerAxis);
            rotationRange.style.display = Display(selected.OverrideRotation);
            scaleRange.style.display = Display(selected.OverrideScale);
            sinkRange.style.display = Display(selected.OverrideSink);
            slopeRange.style.display = Display(selected.OverrideSlope);
            heightRange.style.display = Display(selected.OverrideHeight);
            noiseRange.style.display = Display(selected.OverrideNoise);
            countRange.style.display = Display(selected.LimitCount);
            tiltOverride.style.display = Display(aligns);
            tiltRange.style.display = Display(selected.OverrideTilt);
            tiltFade.style.display = Display(selected.TiltFallback == TiltFallback.FadeToUpright);

            // A closed group must not hide an exception, so its header counts them.
            orientationGroup.text = GroupTitle("Orientation", Active(!tree && selected.Alignment != EntryAlignment.UseEngine,
                aligns && selected.OverrideTilt, selected.OverrideRotation, selected.OverrideScale, selected.OverrideSink));
            surfaceGroup.text = GroupTitle("Surface Filters", Active(selected.OverrideSlope, selected.OverrideHeight));
            noiseGroup.text = GroupTitle("Noise", Active(selected.OverrideNoise));

            var d = defaults;
            ShowDefault(alignmentDefault, d != null && selected.Alignment == EntryAlignment.UseEngine,
                () => d.AlignToSurfaceNormal ? "align to surface" : "keep upright");
            ShowDefault(tiltDefault, d != null && !selected.OverrideTilt, () => TiltText(d));
            ShowDefault(rotationDefault, d != null && !selected.OverrideRotation,
                () => $"{Number(d.MinRotation)}\u00B0 to {Number(d.MaxRotation)}\u00B0");
            ShowDefault(scaleDefault, d != null && !selected.OverrideScale, () => $"{Number(d.MinScale)} to {Number(d.MaxScale)}");
            ShowDefault(sinkDefault, d != null && !selected.OverrideSink, () => Number(d.Sink));
            ShowDefault(slopeDefault, d != null && !selected.OverrideSlope,
                () => $"{Number(d.MinSlope)}\u00B0 to {Number(d.MaxSlope)}\u00B0");
            ShowDefault(heightDefault, d != null && !selected.OverrideHeight, () => $"{Number(d.MinHeight)} to {Number(d.MaxHeight)}");
            ShowDefault(noiseDefault, d != null && !selected.OverrideNoise,
                () => d.UseNoise ? $"scale {Number(d.NoiseScale)}, coverage {Number(d.Coverage)}" : "off");
        }

        private static int Active(params bool[] overrides) => overrides.Count(active => active);

        private static string GroupTitle(string name, int active) => active > 0 ? $"{name} ({active} active)" : name;

        private static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private static string TiltText(PrefabGenerationSettings settings)
        {
            var fallback = settings.TiltFallback switch
            {
                TiltFallback.StandUpright => "stand upright",
                TiltFallback.FadeToUpright => $"fade to upright by {Number(settings.FadeUntil)}\u00B0",
                TiltFallback.DontPlace => "don't place",
                _ => "lean to the limit",
            };
            return $"{Number(settings.MaxTilt)}\u00B0, {fallback}";
        }

        private static void ShowDefault(Label label, bool visible, Func<string> text)
        {
            label.style.display = Display(visible);
            label.text = visible ? $"default: {text()}" : string.Empty;
        }

        private static Label DefaultLabel(string name)
        {
            var label = new Label { name = name };
            label.AddToClassList(LdpStyle.Inherited);
            return label;
        }

        // An override's toggle with the engine's value beside it.
        private static VisualElement OverrideRow(SerializedProperty entry, string name, string label, string defaultName, out Label inherited)
        {
            var row = new VisualElement();
            row.AddToClassList(LdpStyle.OverrideRow);
            row.Add(Field(entry, name, label));
            inherited = DefaultLabel(defaultName);
            row.Add(inherited);
            return row;
        }

        private static VisualElement Field(SerializedProperty entry, string name, string label, Type objectType = null)
        {
            var property = entry.FindPropertyRelative(name);
            if (objectType == null)
                return new PropertyField(property, label);

            // Prefab assets only, like the placement tool expects.
            var field = new ObjectField(label) { objectType = objectType, allowSceneObjects = false };
            field.BindProperty(property);
            return field;
        }

        private static VisualElement Indented(params VisualElement[] children)
        {
            var container = new VisualElement();
            container.style.marginLeft = IndentWidth;
            foreach (var child in children)
                container.Add(child);
            return container;
        }

        private static DisplayStyle Display(bool visible) => visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
