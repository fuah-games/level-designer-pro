using System.Globalization;
using FuahGames.LevelDesignerPro.Editor.Areas;
using FuahGames.LevelDesignerPro.Editor.Placement;
using FuahGames.LevelDesignerPro.Editor.Terrains;
using FuahGames.LevelDesignerPro.Placement;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor
{
    [CustomEditor(typeof(LevelDesignerEngine))]
    internal sealed class LevelDesignerEngineEditor : UnityEditor.Editor
    {
        internal const string PrefabGenerationLabel = "Prefab Generation";
        internal const string TerrainGenerationLabel = "Terrain Generation";
        internal const string ToolbarName = "level-designer-toolbar";
        internal const string SectionTitleName = "level-designer-section-title";
        internal const string PrefabGenerationSectionName = "level-designer-prefab-generation";
        internal const string TerrainGenerationSectionName = "level-designer-terrain-generation";
        internal const string TexturePaintingLabel = "Texture Painting";
        internal const string TexturePaintingSectionName = "level-designer-texture-painting";
        internal const string BlockedAreasLabel = "Blocked Areas";
        internal const string SettingsLabel = "Settings";
        internal const string SettingsSectionName = "level-designer-settings";
        internal const string BlockedAreasSectionName = "level-designer-blocked-areas";
        internal const string SeedCardName = "level-designer-seed-card";
        internal const string PerformanceCardName = "level-designer-performance-card";
        internal const string NewSeedButtonName = "engine-new-seed";
        internal const string CopySeedButtonName = "engine-copy-seed";
        internal const string SeedExplanationName = "engine-seed-explanation";
        internal const string PrefabSeedLineName = "engine-prefab-seed";
        internal const string FixedSeedExplanation = "Fixed: the same seed and inputs give the same result.";
        internal const string FreeSeedExplanation = "Not fixed: each generation picks a new seed and shows it here.";
        internal const string OrientationGroupName = "engine-group-orientation";
        internal const string SurfaceFiltersGroupName = "engine-group-surface-filters";
        // Index of the Blocked Areas section in the toolbar: its Scene handles only show while it is the visible section.
        private const int BlockedAreasSectionIndex = 3;
        private const int TerrainGenerationSectionIndex = 1;

        private const string IconFolder = "Packages/games.fuah.level-designer-pro/Editor/Icons/";
        // Remembers the selected section across selection changes and domain reloads.
        internal const string SelectedSectionKey = "FuahGames.LevelDesignerPro.EngineSection";
        private const float IndentWidth = 15f;

        private readonly struct Section
        {
            public readonly string Label;
            public readonly string IconPath;
            public readonly VisualElement Content;

            public Section(string label, string iconPath, VisualElement content)
            {
                Label = label;
                IconPath = iconPath;
                Content = content;
            }
        }

        private Section[] sections;
        private Label sectionTitle;

        internal const string PaletteFieldName = "engine-palette";
        internal const string NewPaletteButtonName = "engine-new-palette";
        internal const string GenerationSettingsTitleName = "engine-generation-settings-title";
        internal const string GenerationSettingsLabel = "Default Rules (all prefabs)";
        internal const string PrefabsCardName = "engine-prefabs";
        internal const string PrefabsLabel = "Prefabs";
        internal const string HowToPlaceCardName = "engine-how-to-place";
        internal const string HowToPlaceLabel = "How to Place";
        internal const string NoiseGroupName = "engine-group-noise";
        internal const string GenerationSettingsCardName = "engine-generation-settings";
        internal const string SeedFieldName = "engine-seed";
        internal const string FixedSeedToggleName = "engine-fixed-seed";

        private const string SeedTooltip =
            "Seed shared by every generation. With Fixed on, each generation starts from this seed, so the same seed and inputs " +
            "give the same result. With Fixed off, each generation picks a new seed and shows it here: turn Fixed on to repeat it.";

        internal const string TerrainFieldName = "engine-terrain";
        internal const string NewTerrainButtonName = "engine-new-terrain";
        internal const string ProfileFieldName = "engine-terrain-profile";
        internal const string NewProfileButtonName = "engine-new-terrain-profile";
        internal const string GenerateTerrainButtonName = "engine-generate-terrain";
        internal const string ResetTerrainButtonName = "engine-reset-terrain";
        internal const string TerrainSeedLineName = "engine-terrain-seed";
        internal const string TerrainCardName = "engine-terrain-card";
        internal const string ExecutionFieldName = "engine-execution";
        internal const string TextureProfileFieldName = "engine-texture-profile";
        internal const string NewTextureProfileButtonName = "engine-new-texture-profile";
        internal const string PaintAfterGeneratingName = "engine-paint-after-generating";
        internal const string PaintTexturesButtonName = "engine-paint-textures";
        internal const string ResetTexturesButtonName = "engine-reset-textures";
        internal const string TextureSeedLineName = "engine-texture-seed";

        private TerrainProfileView profileView;
        private HelpBox terrainProblemHelp;
        private Button generateTerrainButton;
        private Button resetTerrainButton;
        private Label terrainSeedLine;
        private Label prefabSeedLine;
        private Label seedExplanation;
        private TextureProfileView textureView;
        private BlockedAreasView blockedAreasView;
        private HelpBox paintProblemHelp;
        private Button paintTexturesButton;
        private Button resetTexturesButton;
        private Label textureSeedLine;
        private ObjectField paletteField;
        private PrefabPaletteView paletteView;
        private Button placeButton;
        private HelpBox problemHelp;
        private VisualElement singleOptions;
        private VisualElement areaOptions;
        private VisualElement minDistanceOptions;
        private VisualElement maxTiltOptions;
        private VisualElement fadeUntilOptions;
        private VisualElement noiseOptions;
        private Foldout noiseGroup;

        internal const string NoiseOptionsName = "engine-noise";
        internal const string AreaOptionsName = "engine-area-options";

        internal const string MaxTiltOptionsName = "engine-max-tilt";
        internal const string FadeUntilOptionsName = "engine-fade-until";

        internal const string MinDistanceOptionsName = "engine-min-distance";

        // The sea level arrow in the Scene view, while the engine is selected.
        private void OnSceneGUI()
        {
            var engine = (LevelDesignerEngine)target;
            SeaLevelGizmo.DrawHandle(engine);
            // The areas are always drawn; the handles only while the Blocked Areas section is open, so they can't be dragged by accident.
            AreaGizmo.Draw(engine, blockedAreasView != null ? blockedAreasView.SelectedIndex : -1,
                SessionState.GetInt(SelectedSectionKey, 0) == BlockedAreasSectionIndex);
            // The selected terrain layer's area of effect, with handles while the Terrain Generation section is open.
            LayerAreaGizmo.Draw(engine, profileView != null ? profileView.SelectedIndex : -1,
                SessionState.GetInt(SelectedSectionKey, 0) == TerrainGenerationSectionIndex);
        }

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();

            sections = new[]
            {
                new Section(PrefabGenerationLabel, IconFolder + "PrefabGeneration.png", CreatePrefabGenerationSection()),
                new Section(TerrainGenerationLabel, IconFolder + "TerrainGeneration.png", CreateTerrainGenerationSection()),
                new Section(TexturePaintingLabel, IconFolder + "TexturePainting.png", CreateTexturePaintingSection()),
                new Section(BlockedAreasLabel, IconFolder + "BlockedAreas.png", CreateBlockedAreasSection()),
                new Section(SettingsLabel, IconFolder + "Settings.png", CreateSettingsSection()),
            };

            LdpStyle.Apply(root);
            root.Add(new EngineBanner());

            root.Add(CreateToolbar());

            sectionTitle = new Label { name = SectionTitleName };
            sectionTitle.AddToClassList(LdpStyle.SectionTitle);
            root.Add(sectionTitle);

            foreach (var section in sections)
                root.Add(section.Content);

            root.RegisterCallback<AttachToPanelEvent>(_ => ToolManager.activeToolChanged += Refresh);
            root.RegisterCallback<DetachFromPanelEvent>(_ => ToolManager.activeToolChanged -= Refresh);
            root.TrackSerializedObjectValue(serializedObject, _ => Refresh());

            ShowSection(SessionState.GetInt(SelectedSectionKey, 0));
            Refresh();
            return root;
        }

        /// <summary>
        /// The engine-wide settings every other section uses, in two cards: the seed, which changes what is generated, and
        /// how the per-cell loops run, which only changes how fast.
        /// </summary>
        private VisualElement CreateSettingsSection()
        {
            var section = new VisualElement { name = SettingsSectionName };

            var seed = Card(SeedCardName, "Seed");
            seed.Add(CreateSeedRow());

            var buttons = new VisualElement();
            buttons.AddToClassList(LdpStyle.ListButtons);
            buttons.Add(new Button(NewSeed) { name = NewSeedButtonName, text = "New Seed", tooltip = "Pick another random seed and turn Fixed on, so you can repeat the result" });
            buttons.Add(new Button(CopySeed) { name = CopySeedButtonName, text = "Copy", tooltip = "Copy the seed to the clipboard" });
            seed.Add(buttons);

            seedExplanation = Note(SeedExplanationName);
            seed.Add(seedExplanation);
            section.Add(seed);

            var performance = Card(PerformanceCardName, "Performance");
            performance.Add(new PropertyField(serializedObject.FindProperty("execution"), "Execution") { name = ExecutionFieldName });
            var note = Note(null);
            note.text = "How terrain generation and texture painting run their loops. Prefab placement isn't affected.";
            performance.Add(note);
            section.Add(performance);
            return section;
        }

        private static VisualElement Card(string name, string title)
        {
            var card = new VisualElement { name = name };
            card.AddToClassList(LdpStyle.Card);
            var heading = new Label(title);
            heading.AddToClassList(LdpStyle.CardTitle);
            heading.AddToClassList(LdpStyle.CardHeading);
            card.Add(heading);
            return card;
        }

        // A faded line of explanation under a setting.
        private static Label Note(string name)
        {
            var note = new Label { name = name };
            note.AddToClassList(LdpStyle.Note);
            return note;
        }

        private void NewSeed()
        {
            var engine = (LevelDesignerEngine)target;
            Undo.RecordObject(engine, "New Seed");
            engine.Randomness.SetNewSeed();
            EditorUtility.SetDirty(engine);
            serializedObject.Update();
            Refresh();
        }

        private void CopySeed()
        {
            EditorGUIUtility.systemCopyBuffer = ((LevelDesignerEngine)target).Randomness.Seed.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The engine-wide seed, shared by every section: an integer field with a Fixed checkbox beside it.
        /// </summary>
        private VisualElement CreateSeedRow()
        {
            var randomness = serializedObject.FindProperty("randomness");

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;

            var seedField = new IntegerField("Seed") { name = SeedFieldName, tooltip = SeedTooltip };
            seedField.style.flexGrow = 1;
            seedField.AddToClassList(BaseField<int>.alignedFieldUssClassName);
            seedField.BindProperty(randomness.FindPropertyRelative("seed"));
            row.Add(seedField);

            var fixedToggle = new Toggle { name = FixedSeedToggleName, text = "Fixed", tooltip = SeedTooltip };
            fixedToggle.style.marginLeft = 6;
            fixedToggle.BindProperty(randomness.FindPropertyRelative("useFixedSeed"));
            row.Add(fixedToggle);

            return row;
        }

        /// <summary>
        /// Row of icon buttons that switches between sections, like the Terrain Inspector's toolbar.
        /// </summary>
        private ToggleButtonGroup CreateToolbar()
        {
            var toolbar = new ToggleButtonGroup
            {
                name = ToolbarName,
                isMultipleSelection = false,
                allowEmptySelection = false,
            };
            toolbar.AddToClassList(LdpStyle.Toolbar);

            foreach (var section in sections)
            {
                var button = new Button
                {
                    iconImage = AssetDatabase.LoadAssetAtPath<Texture2D>(LdpStyle.SkinIconPath(section.IconPath, EditorGUIUtility.isProSkin)),
                    tooltip = section.Label,
                };
                button.style.width = 36;
                button.style.height = 26;
                toolbar.Add(button);
            }

            var selected = new ToggleButtonGroupState(0, sections.Length);
            selected[ClampSection(SessionState.GetInt(SelectedSectionKey, 0))] = true;
            toolbar.SetValueWithoutNotify(selected);

            toolbar.RegisterValueChangedCallback(evt =>
            {
                var active = evt.newValue.GetActiveOptions(stackalloc int[sections.Length]);
                if (active.Length > 0)
                    ShowSection(active[0]);
            });

            return toolbar;
        }

        private void ShowSection(int index)
        {
            index = ClampSection(index);
            SessionState.SetInt(SelectedSectionKey, index);

            for (var i = 0; i < sections.Length; i++)
                sections[i].Content.style.display = Display(i == index);
            sectionTitle.text = sections[index].Label;
        }

        private int ClampSection(int index) => Mathf.Clamp(index, 0, sections.Length - 1);

        private VisualElement CreatePrefabGenerationSection()
        {
            var section = new VisualElement { name = PrefabGenerationSectionName };
            var settings = serializedObject.FindProperty("prefabGeneration");

            // Top to bottom: how you place, the rules every prefab follows, then what you place and its exceptions.
            var howToPlace = new VisualElement { name = HowToPlaceCardName };
            howToPlace.AddToClassList(LdpStyle.Card);
            var howToPlaceTitle = new Label(HowToPlaceLabel);
            howToPlaceTitle.AddToClassList(LdpStyle.CardTitle);
            howToPlaceTitle.AddToClassList(LdpStyle.CardHeading);
            howToPlace.Add(howToPlaceTitle);

            // Each mode's options sit right under Mode, indented, so they read as part of it.
            howToPlace.Add(Field(settings, "mode", "Mode"));
            singleOptions = Indented(Field(settings, "singleModePick", "Pick"));
            howToPlace.Add(singleOptions);

            minDistanceOptions = Indented(Field(settings, "minDistance", "Min Distance"));
            minDistanceOptions.name = MinDistanceOptionsName;
            areaOptions = Indented(
                Field(settings, "areaRadius", "Radius"),
                Field(settings, "density", "Density"),
                Field(settings, "distribution", "Distribution"),
                minDistanceOptions);
            areaOptions.name = AreaOptionsName;
            howToPlace.Add(areaOptions);
            section.Add(howToPlace);

            var rulesCard = new VisualElement { name = GenerationSettingsCardName };
            rulesCard.AddToClassList(LdpStyle.Card);
            var settingsTitle = new Label(GenerationSettingsLabel) { name = GenerationSettingsTitleName };
            settingsTitle.AddToClassList(LdpStyle.CardTitle);
            settingsTitle.AddToClassList(LdpStyle.CardHeading);
            rulesCard.Add(settingsTitle);

            // Related rules live in foldouts that remember whether they are open. A palette entry's overrides use the same names.
            var orientation = LdpStyle.CreateGroup("Orientation", OrientationGroupName, false);
            var surfaceFilters = LdpStyle.CreateGroup("Surface Filters", SurfaceFiltersGroupName, false);
            noiseGroup = LdpStyle.CreateGroup("Noise", NoiseGroupName, false);

            orientation.Add(Field(settings, "alignToSurfaceNormal", "Align to Surface Normal"));
            // On Steeper Ground and Fade Until belong to Max Tilt, so they sit right under it, indented.
            fadeUntilOptions = Indented(Field(settings, "fadeUntil", "Fade Until"));
            fadeUntilOptions.name = FadeUntilOptionsName;
            maxTiltOptions = Indented(Field(settings, "maxTilt", "Max Tilt"), Field(settings, "tiltFallback", "On Steeper Ground"), fadeUntilOptions);
            maxTiltOptions.name = MaxTiltOptionsName;
            orientation.Add(maxTiltOptions);
            // Each range always applies; min = max gives a fixed value.
            orientation.Add(Field(settings, "minRotation", "Min Rotation"));
            orientation.Add(Field(settings, "maxRotation", "Max Rotation"));
            orientation.Add(Field(settings, "minScale", "Min Scale"));
            orientation.Add(Field(settings, "maxScale", "Max Scale"));
            orientation.Add(Field(settings, "sink", "Sink"));

            // Where instances may be placed; the defaults allow any surface.
            surfaceFilters.Add(Field(settings, "ignorePlacedObjects", "Ignore Placed Objects"));
            surfaceFilters.Add(Field(settings, "surfaceLayers", "Surface Layers"));
            surfaceFilters.Add(Field(settings, "minSlope", "Min Slope"));
            surfaceFilters.Add(Field(settings, "maxSlope", "Max Slope"));
            surfaceFilters.Add(Field(settings, "minHeight", "Min Height"));
            surfaceFilters.Add(Field(settings, "maxHeight", "Max Height"));

            noiseOptions = Indented(Field(settings, "noiseScale", "Noise Scale"), Field(settings, "coverage", "Coverage"));
            noiseOptions.name = NoiseOptionsName;
            noiseGroup.Add(Field(settings, "useNoise", "Noise"));
            noiseGroup.Add(noiseOptions);

            rulesCard.Add(orientation);
            rulesCard.Add(surfaceFilters);
            rulesCard.Add(noiseGroup);
            section.Add(rulesCard);

            // The palette and its selected entry share one card, like the two above.
            var prefabs = new VisualElement { name = PrefabsCardName };
            prefabs.AddToClassList(LdpStyle.Card);
            var prefabsTitle = new Label(PrefabsLabel);
            prefabsTitle.AddToClassList(LdpStyle.CardTitle);
            prefabsTitle.AddToClassList(LdpStyle.CardHeading);
            prefabs.Add(prefabsTitle);
            section.Add(prefabs);

            var paletteRow = new VisualElement();
            paletteRow.style.flexDirection = FlexDirection.Row;
            paletteField = new ObjectField("Palette")
            {
                name = PaletteFieldName,
                objectType = typeof(PrefabPalette),
                allowSceneObjects = false,
            };
            paletteField.style.flexGrow = 1;
            paletteField.BindProperty(serializedObject.FindProperty("palette"));
            paletteField.RegisterValueChangedCallback(_ => Refresh());
            paletteRow.Add(paletteField);
            paletteRow.Add(new Button(CreatePalette) { name = NewPaletteButtonName, text = "New", tooltip = "Create a prefab palette asset and assign it" });
            prefabs.Add(paletteRow);

            // The palette's selection is stored on the engine, so engines sharing a palette select independently.
            var selectedEntry = serializedObject.FindProperty("selectedEntry");
            paletteView = new PrefabPaletteView();
            paletteView.SelectionChanged += index =>
            {
                serializedObject.Update();
                selectedEntry.intValue = index;
                serializedObject.ApplyModifiedProperties();
            };
            paletteView.PaletteChanged += Refresh;
            paletteView.SetPalette(((LevelDesignerEngine)target).Palette);
            paletteView.SelectedIndex = selectedEntry.intValue;
            paletteView.AddToClassList(LdpStyle.Flat);
            prefabs.Add(paletteView);

            problemHelp = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            problemHelp.AddToClassList(LdpStyle.Help);
            section.Add(problemHelp);

            prefabSeedLine = SeedLabel(PrefabSeedLineName);
            section.Add(prefabSeedLine);

            placeButton = new Button(TogglePlacementTool);
            placeButton.AddToClassList(LdpStyle.PrimaryButton);
            section.Add(placeButton);

            return section;
        }

        private VisualElement CreateTerrainGenerationSection()
        {
            var section = new VisualElement { name = TerrainGenerationSectionName };

            var terrainCard = new VisualElement { name = TerrainCardName };
            terrainCard.AddToClassList(LdpStyle.Card);
            var terrainTitle = new Label("Terrain");
            terrainTitle.AddToClassList(LdpStyle.CardTitle);
            terrainTitle.AddToClassList(LdpStyle.CardHeading);
            terrainCard.Add(terrainTitle);
            section.Add(terrainCard);

            var terrainRow = new VisualElement();
            terrainRow.style.flexDirection = FlexDirection.Row;
            var terrainField = new ObjectField("Terrain")
            {
                name = TerrainFieldName,
                objectType = typeof(Terrain),
                allowSceneObjects = true,
            };
            terrainField.style.flexGrow = 1;
            terrainField.BindProperty(serializedObject.FindProperty("terrain"));
            terrainField.RegisterValueChangedCallback(_ => Refresh());
            terrainRow.Add(terrainField);
            terrainRow.Add(new Button(CreateTerrain) { name = NewTerrainButtonName, text = "New", tooltip = "Create a Terrain and its data asset, and assign it" });
            terrainCard.Add(terrainRow);

            var profileRow = new VisualElement();
            profileRow.style.flexDirection = FlexDirection.Row;
            var profileField = new ObjectField("Profile")
            {
                name = ProfileFieldName,
                objectType = typeof(TerrainProfile),
                allowSceneObjects = false,
            };
            profileField.style.flexGrow = 1;
            profileField.BindProperty(serializedObject.FindProperty("terrainProfile"));
            profileField.RegisterValueChangedCallback(_ => Refresh());
            profileRow.Add(profileField);
            profileRow.Add(new Button(CreateProfile) { name = NewProfileButtonName, text = "New", tooltip = "Create a terrain profile asset (starting from the Island template) and assign it" });
            terrainCard.Add(profileRow);

            profileView = new TerrainProfileView();
            profileView.SetProfile(((LevelDesignerEngine)target).TerrainProfile);
            profileView.ProfileChanged += Refresh;
            profileView.SelectionChanged += SceneView.RepaintAll;
            section.Add(profileView);

            terrainProblemHelp = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            terrainProblemHelp.AddToClassList(LdpStyle.Help);
            section.Add(terrainProblemHelp);

            terrainSeedLine = SeedLabel(TerrainSeedLineName);
            section.Add(terrainSeedLine);

            generateTerrainButton = new Button(GenerateTerrain) { name = GenerateTerrainButtonName, text = "Generate Terrain" };
            resetTerrainButton = new Button(ResetTerrain)
            {
                name = ResetTerrainButtonName,
                text = "Reset Terrain",
                tooltip = "Flatten the terrain. Placed objects and textures stay. Undo brings the shape back.",
            };
            section.Add(Actions(generateTerrainButton, resetTerrainButton));

            return section;
        }

        // The seed is edited in Settings; by a section's buttons this line says which one the next click starts from.
        private static Label SeedLabel(string name)
        {
            var label = new Label { name = name, tooltip = "The seed is set in Settings. With Fixed off, each generation picks a new one and shows it here." };
            label.AddToClassList(LdpStyle.SeedLine);
            return label;
        }

        // A section's main button, stretched, with its secondary one beside it.
        private static VisualElement Actions(Button primary, Button secondary)
        {
            var row = new VisualElement();
            row.AddToClassList(LdpStyle.Actions);
            primary.AddToClassList(LdpStyle.PrimaryButton);
            secondary.AddToClassList(LdpStyle.SecondaryButton);
            row.Add(primary);
            row.Add(secondary);
            return row;
        }

        private void ResetTextures()
        {
            var engine = (LevelDesignerEngine)target;
            if (TerrainTexturing.CanReset(engine, out _))
                TerrainTexturing.ResetTextures(engine);
        }

        private VisualElement CreateBlockedAreasSection()
        {
            var section = new VisualElement { name = BlockedAreasSectionName };
            blockedAreasView = new BlockedAreasView(serializedObject);
            blockedAreasView.Changed += SceneView.RepaintAll;
            section.Add(blockedAreasView);
            return section;
        }

        private VisualElement CreateTexturePaintingSection()
        {
            var section = new VisualElement { name = TexturePaintingSectionName };

            var profileRow = new VisualElement();
            profileRow.style.flexDirection = FlexDirection.Row;
            var profileField = new ObjectField("Profile")
            {
                name = TextureProfileFieldName,
                objectType = typeof(TextureProfile),
                allowSceneObjects = false,
            };
            profileField.style.flexGrow = 1;
            profileField.BindProperty(serializedObject.FindProperty("textureProfile"));
            profileField.RegisterValueChangedCallback(_ => Refresh());
            profileRow.Add(profileField);
            profileRow.Add(new Button(CreateTextureProfile) { name = NewTextureProfileButtonName, text = "New", tooltip = "Create a texture profile asset and assign it" });
            textureView = new TextureProfileView(profileRow);
            textureView.SetProfile(((LevelDesignerEngine)target).TextureProfile);
            textureView.ProfileChanged += Refresh;
            section.Add(textureView);

            var afterGenerating = new PropertyField(serializedObject.FindProperty("paintAfterGenerating"), "Paint After Generating Terrain") { name = PaintAfterGeneratingName };
            section.Add(afterGenerating);

            paintProblemHelp = new HelpBox(string.Empty, HelpBoxMessageType.Info);
            paintProblemHelp.AddToClassList(LdpStyle.Help);
            section.Add(paintProblemHelp);

            textureSeedLine = SeedLabel(TextureSeedLineName);
            section.Add(textureSeedLine);

            paintTexturesButton = new Button(PaintTextures) { name = PaintTexturesButtonName, text = "Paint Textures" };
            resetTexturesButton = new Button(ResetTextures)
            {
                name = ResetTexturesButtonName,
                text = "Reset Textures",
                tooltip = "Cover the terrain with the Base Layer only. Heights and placed objects stay. Undo brings the paint back.",
            };
            section.Add(Actions(paintTexturesButton, resetTexturesButton));

            return section;
        }

        private void PaintTextures()
        {
            var engine = (LevelDesignerEngine)target;
            if (TerrainTexturing.CanPaint(engine, out _))
                TerrainTexturing.Paint(engine);
        }

        private void CreateTextureProfile()
        {
            var path = EditorUtility.SaveFilePanelInProject("New Texture Profile", "TextureProfile", "asset", "Choose where to save the texture profile.");
            if (string.IsNullOrEmpty(path))
                return;

            AssetDatabase.CreateAsset(CreateInstance<TextureProfile>(), path);
            AssetDatabase.SaveAssets();

            serializedObject.Update();
            serializedObject.FindProperty("textureProfile").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextureProfile>(path);
            serializedObject.ApplyModifiedProperties();
            Refresh();
        }

        private void GenerateTerrain()
        {
            var engine = (LevelDesignerEngine)target;
            if (TerrainGeneration.CanGenerate(engine, out _))
                TerrainGeneration.Generate(engine);
        }

        private void ResetTerrain()
        {
            var engine = (LevelDesignerEngine)target;
            if (TerrainGeneration.CanReset(engine, out _))
                TerrainGeneration.ResetTerrain(engine);
        }

        private static string SeedLine(RandomSettings randomness)
        {
            return $"Seed {randomness.Seed} ({(randomness.UseFixedSeed ? "fixed" : "not fixed")})";
        }

        private void CreateTerrain()
        {
            var path = EditorUtility.SaveFilePanelInProject("New Terrain Data", "TerrainData", "asset", "Choose where to save the terrain data.");
            if (string.IsNullOrEmpty(path))
                return;

            var data = new TerrainData { heightmapResolution = 513, size = new Vector3(1000f, 200f, 1000f) };
            AssetDatabase.CreateAsset(data, path);
            AssetDatabase.SaveAssets();

            var terrain = Terrain.CreateTerrainGameObject(data).GetComponent<Terrain>();
            terrain.gameObject.name = "Terrain";
            Undo.RegisterCreatedObjectUndo(terrain.gameObject, "Create Terrain");

            serializedObject.Update();
            serializedObject.FindProperty("terrain").objectReferenceValue = terrain;
            serializedObject.ApplyModifiedProperties();
            Refresh();
        }

        private void CreateProfile()
        {
            var path = EditorUtility.SaveFilePanelInProject("New Terrain Profile", "TerrainProfile", "asset", "Choose where to save the terrain profile.");
            if (string.IsNullOrEmpty(path))
                return;

            AssetDatabase.CreateAsset(TerrainProfile.Create(TerrainTemplate.Island), path);
            AssetDatabase.SaveAssets();

            serializedObject.Update();
            serializedObject.FindProperty("terrainProfile").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TerrainProfile>(path);
            serializedObject.ApplyModifiedProperties();
            Refresh();
        }

        private static PropertyField Field(SerializedProperty parent, string name, string label)
        {
            return new PropertyField(parent.FindPropertyRelative(name), label);
        }

        private static VisualElement Indented(params VisualElement[] children)
        {
            var container = new VisualElement();
            container.style.marginLeft = IndentWidth;
            foreach (var child in children)
                container.Add(child);
            return container;
        }

        private void CreatePalette()
        {
            var path = EditorUtility.SaveFilePanelInProject("New Prefab Palette", "PrefabPalette", "asset", "Choose where to save the prefab palette.");
            if (string.IsNullOrEmpty(path))
                return;

            var palette = CreateInstance<PrefabPalette>();
            AssetDatabase.CreateAsset(palette, path);
            AssetDatabase.SaveAssets();

            serializedObject.Update();
            serializedObject.FindProperty("palette").objectReferenceValue = palette;
            serializedObject.FindProperty("selectedEntry").intValue = 0;
            serializedObject.ApplyModifiedProperties();
            Refresh();
        }

        private static bool IsPlacing => ToolManager.activeToolType == typeof(PlacementTool);

        private static void TogglePlacementTool()
        {
            if (IsPlacing)
                ToolManager.RestorePreviousPersistentTool();
            else
                ToolManager.SetActiveTool<PlacementTool>();
        }

        private void Refresh()
        {
            if (placeButton == null || generateTerrainButton == null || paintTexturesButton == null || blockedAreasView == null || target == null)
                return;

            var engine = (LevelDesignerEngine)target;
            var settings = engine.PrefabGeneration;
            paletteView.SetPalette(engine.Palette);
            paletteView.SetDefaults(settings);
            if (paletteView.SelectedIndex != engine.SelectedEntryIndex)
                paletteView.SelectedIndex = engine.SelectedEntryIndex;

            singleOptions.style.display = Display(settings.Mode == PlacementMode.Single);
            areaOptions.style.display = Display(settings.Mode == PlacementMode.Area);
            minDistanceOptions.style.display = Display(settings.Distribution != AreaDistribution.Random);
            maxTiltOptions.style.display = Display(settings.AlignToSurfaceNormal);
            fadeUntilOptions.style.display = Display(settings.TiltFallback == TiltFallback.FadeToUpright);
            noiseOptions.style.display = Display(settings.UseNoise);
            // Noise only affects Area mode.
            noiseGroup.style.display = Display(settings.Mode == PlacementMode.Area);

            var canGenerate = ObjectPlacement.CanGenerate(engine, out var problem);
            problemHelp.text = problem;
            problemHelp.style.display = Display(!canGenerate);
            placeButton.text = IsPlacing
                ? "Stop Placing"
                : "Place in Scene (click on any collider)";

            profileView.SetProfile(engine.TerrainProfile);
            var terrainData = engine.Terrain != null ? engine.Terrain.terrainData : null;
            profileView.SetTerrain(terrainData != null ? engine.Terrain.transform.position.y : 0f, terrainData != null ? terrainData.size.y : 0f, terrainData != null ? terrainData.heightmapResolution : 0);
            var canGenerateTerrain = TerrainGeneration.CanGenerate(engine, out var terrainProblem);
            terrainProblemHelp.text = terrainProblem;
            terrainProblemHelp.style.display = Display(!canGenerateTerrain);
            generateTerrainButton.SetEnabled(canGenerateTerrain);
            resetTerrainButton.SetEnabled(TerrainGeneration.CanReset(engine, out _));
            terrainSeedLine.text = SeedLine(engine.Randomness);
            prefabSeedLine.text = SeedLine(engine.Randomness);
            seedExplanation.text = engine.Randomness.UseFixedSeed ? FixedSeedExplanation : FreeSeedExplanation;

            blockedAreasView.SetTerrainHeight(terrainData != null ? terrainData.size.y : 0f);
            textureView.SetProfile(engine.TextureProfile);
            var canPaint = TerrainTexturing.CanPaint(engine, out var paintProblem);
            paintProblemHelp.text = paintProblem;
            paintProblemHelp.style.display = Display(!canPaint);
            paintTexturesButton.SetEnabled(canPaint);
            resetTexturesButton.SetEnabled(TerrainTexturing.CanReset(engine, out _));
            textureSeedLine.text = SeedLine(engine.Randomness);
        }

        private static DisplayStyle Display(bool visible) => visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
