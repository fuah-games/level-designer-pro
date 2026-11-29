using System.Linq;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Tests
{
    public class PrefabGenerationEditorTests
    {
        // Hosts the Inspector in a panel, so UI Toolkit dispatches change events.
        private sealed class InspectorHostWindow : EditorWindow
        {
        }

        private const string PrefabPath = "Assets/LevelDesignerProAreaTestPrefab.prefab";

        private LevelDesignerEngine engine;
        private GameObject ground;
        private GameObject prefabAsset;
        private PrefabPalette palette;
        private UnityEditor.Editor inspector;
        private InspectorHostWindow window;

        [SetUp]
        public void SetUp()
        {
            var source = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefabAsset = PrefabUtility.SaveAsPrefabAsset(source, PrefabPath);
            Object.DestroyImmediate(source);

            engine = LevelDesignerEngine.Create();
            palette = PrefabPalette.Create(prefabAsset);
            engine.Palette = palette;

            ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(100f, 1f, 100f);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            if (window != null)
                window.Close();
            if (inspector != null)
                Object.DestroyImmediate(inspector);
            SessionState.EraseInt(LevelDesignerEngineEditor.SelectedSectionKey);
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(palette);
            AssetDatabase.DeleteAsset(PrefabPath);
        }

        [Test]
        public void PlaceInArea_IsSingleUndoStep()
        {
            engine.PrefabGeneration.Density = 5;
            Undo.IncrementCurrentGroup();

            var placed = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            Assert.That(placed, Has.Count.EqualTo(5));
            Assert.That(placed.All(instance => PrefabUtility.GetCorrespondingObjectFromSource(instance) == prefabAsset), Is.True);

            Undo.PerformUndo();
            Assert.That(engine.transform.childCount, Is.EqualTo(0));
        }

        [Test]
        public void NewSeed_IsUndoneWithTheGeneration()
        {
            engine.Randomness.UseFixedSeed = false;
            engine.Randomness.Seed = -1;
            engine.PrefabGeneration.Density = 3;
            Undo.IncrementCurrentGroup();

            ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            Assert.That(engine.Randomness.Seed, Is.Not.EqualTo(-1));

            Undo.PerformUndo();
            Assert.That(engine.Randomness.Seed, Is.EqualTo(-1));
            Assert.That(engine.transform.childCount, Is.EqualTo(0));
        }

        [Test]
        public void GenerationScope_IsSingleUndoStepIncludingTheSeed()
        {
            engine.Randomness.UseFixedSeed = false;
            engine.Randomness.Seed = -1;
            engine.PrefabGeneration.Density = 3;
            Undo.IncrementCurrentGroup();

            using (engine.BeginGeneration())
            {
                ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
                ObjectPlacement.PlaceInArea(engine, prefabAsset, new Vector3(10f, 0f, 0f), Vector3.up);
                ObjectPlacement.Place(engine, prefabAsset, new Vector3(-10f, 0f, 0f), Vector3.up);
            }

            Assert.That(engine.transform.childCount, Is.EqualTo(7));

            Undo.PerformUndo();
            Assert.That(engine.transform.childCount, Is.EqualTo(0));
            Assert.That(engine.Randomness.Seed, Is.EqualTo(-1));
        }

        [Test]
        public void Inspector_MinDistanceShowsOnlyForEvenSpacing()
        {
            engine.PrefabGeneration.Mode = PlacementMode.Area;

            DisplayStyle MinDistanceDisplay(AreaDistribution distribution)
            {
                engine.PrefabGeneration.Distribution = distribution;
                if (inspector != null)
                    Object.DestroyImmediate(inspector);
                inspector = UnityEditor.Editor.CreateEditor(engine);
                var root = inspector.CreateInspectorGUI();
                return root.Q(LevelDesignerEngineEditor.MinDistanceOptionsName).style.display.value;
            }

            Assert.That(MinDistanceDisplay(AreaDistribution.Random), Is.EqualTo(DisplayStyle.None));
            Assert.That(MinDistanceDisplay(AreaDistribution.EvenSpacing), Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void Inspector_MaxTiltShowsOnlyWithNormalAlignment()
        {
            DisplayStyle MaxTiltDisplay(bool align)
            {
                engine.PrefabGeneration.AlignToSurfaceNormal = align;
                if (inspector != null)
                    Object.DestroyImmediate(inspector);
                inspector = UnityEditor.Editor.CreateEditor(engine);
                return inspector.CreateInspectorGUI().Q(LevelDesignerEngineEditor.MaxTiltOptionsName).style.display.value;
            }

            Assert.That(MaxTiltDisplay(false), Is.EqualTo(DisplayStyle.None));
            Assert.That(MaxTiltDisplay(true), Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void Inspector_OnSteeperGroundSitsUnderMaxTilt_AndFadeUntilOnlyForTheFade()
        {
            engine.PrefabGeneration.AlignToSurfaceNormal = true;
            inspector = UnityEditor.Editor.CreateEditor(engine);
            var root = inspector.CreateInspectorGUI();
            var maxTilt = root.Q(LevelDesignerEngineEditor.MaxTiltOptionsName);
            var fade = root.Q(LevelDesignerEngineEditor.FadeUntilOptionsName);

            // Max Tilt's own options are inside its container: Max Tilt, On Steeper Ground, then (nested) Fade Until.
            var fields = maxTilt.Query<UnityEditor.UIElements.PropertyField>().ToList();
            Assert.That(fields.Count, Is.EqualTo(3));
            Assert.That(fields[1].label, Is.EqualTo("On Steeper Ground"));
            Assert.That(fade.parent, Is.EqualTo(maxTilt), "Fade Until sits inside Max Tilt's block");
            Assert.That(fade.style.display.value, Is.EqualTo(DisplayStyle.None), "not shown for Lean to the limit");
        }

        [Test]
        public void Inspector_FadeUntilShowsOnlyWithFadeToUpright()
        {
            DisplayStyle FadeDisplay(TiltFallback fallback)
            {
                engine.PrefabGeneration.AlignToSurfaceNormal = true;
                engine.PrefabGeneration.TiltFallback = fallback;
                if (inspector != null)
                    Object.DestroyImmediate(inspector);
                inspector = UnityEditor.Editor.CreateEditor(engine);
                return inspector.CreateInspectorGUI().Q(LevelDesignerEngineEditor.FadeUntilOptionsName).style.display.value;
            }

            Assert.That(FadeDisplay(TiltFallback.LeanToLimit), Is.EqualTo(DisplayStyle.None));
            Assert.That(FadeDisplay(TiltFallback.StandUpright), Is.EqualTo(DisplayStyle.None));
            Assert.That(FadeDisplay(TiltFallback.DontPlace), Is.EqualTo(DisplayStyle.None));
            Assert.That(FadeDisplay(TiltFallback.FadeToUpright), Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void Inspector_SurfaceLayersSitsRightUnderIgnorePlacedObjects()
        {
            inspector = UnityEditor.Editor.CreateEditor(engine);
            var root = inspector.CreateInspectorGUI();
            var fields = root.Query<UnityEditor.UIElements.PropertyField>().ToList();

            var ignore = fields.FindIndex(f => f.label == "Ignore Placed Objects");
            var layers = fields.FindIndex(f => f.label == "Surface Layers");
            Assert.That(ignore, Is.GreaterThanOrEqualTo(0));
            Assert.That(layers, Is.EqualTo(ignore + 1), "the raycast options sit together");
        }

        [Test]
        public void Inspector_AreaOptionsSitRightUnderMode_InHowToPlace()
        {
            inspector = UnityEditor.Editor.CreateEditor(engine);
            var root = inspector.CreateInspectorGUI();
            var area = root.Q(LevelDesignerEngineEditor.AreaOptionsName);
            var card = root.Q(LevelDesignerEngineEditor.HowToPlaceCardName);

            // How to Place holds its title, Mode, then the Single options, then the Area options.
            Assert.That(area.parent, Is.EqualTo(card));
            Assert.That(card.IndexOf(area), Is.EqualTo(3));
            Assert.That(card[1], Is.InstanceOf<UnityEditor.UIElements.PropertyField>(), "Mode comes first");

            // The default rules follow each other: Orientation, Surface Filters, Noise, with Max Tilt in Orientation.
            var rules = root.Q(LevelDesignerEngineEditor.GenerationSettingsCardName);
            var orientation = rules.Q(LevelDesignerEngineEditor.OrientationGroupName);
            var filters = rules.Q(LevelDesignerEngineEditor.SurfaceFiltersGroupName);
            var noise = rules.Q(LevelDesignerEngineEditor.NoiseGroupName);
            Assert.That(rules.IndexOf(orientation), Is.LessThan(rules.IndexOf(filters)));
            Assert.That(rules.IndexOf(filters), Is.LessThan(rules.IndexOf(noise)));
            Assert.That(orientation.Q(LevelDesignerEngineEditor.MaxTiltOptionsName), Is.Not.Null);
            Assert.That(noise.Q(LevelDesignerEngineEditor.NoiseOptionsName), Is.Not.Null);
        }

        [Test]
        public void Inspector_NoiseOptionsShowOnlyWithNoise()
        {
            engine.PrefabGeneration.Mode = PlacementMode.Area;

            DisplayStyle NoiseDisplay(bool useNoise)
            {
                engine.PrefabGeneration.UseNoise = useNoise;
                if (inspector != null)
                    Object.DestroyImmediate(inspector);
                inspector = UnityEditor.Editor.CreateEditor(engine);
                return inspector.CreateInspectorGUI().Q(LevelDesignerEngineEditor.NoiseOptionsName).style.display.value;
            }

            Assert.That(NoiseDisplay(false), Is.EqualTo(DisplayStyle.None));
            Assert.That(NoiseDisplay(true), Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void FilteredSinglePlacement_RecordsNoUndoStep()
        {
            engine.PrefabGeneration.MinHeight = 1f;
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();

            Assert.That(ObjectPlacement.Place(engine, Vector3.zero, Vector3.up), Is.Null);

            Assert.That(Undo.GetCurrentGroup(), Is.EqualTo(group));
            Assert.That(engine.transform.childCount, Is.EqualTo(0));
        }

        [Test]
        public void EvenSpacing_AreaIsSingleUndoStep()
        {
            engine.PrefabGeneration.Distribution = AreaDistribution.EvenSpacing;
            engine.PrefabGeneration.Density = 6;
            engine.PrefabGeneration.MinDistance = 1f;
            Undo.IncrementCurrentGroup();

            var placed = ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            Assert.That(placed.Count, Is.EqualTo(6));
            Assert.That(placed.All(instance => PrefabUtility.GetCorrespondingObjectFromSource(instance) == prefabAsset), Is.True);

            Undo.PerformUndo();
            Assert.That(engine.transform.childCount, Is.EqualTo(0));
        }

        [Test]
        public void Inspector_SeedRowIsBoundToEngine()
        {
            engine.Randomness.SetFixedSeed(4321);
            inspector = UnityEditor.Editor.CreateEditor(engine);
            var root = inspector.CreateInspectorGUI();
            window = EditorWindow.GetWindow<InspectorHostWindow>();
            window.rootVisualElement.Add(root);
            root.Bind(inspector.serializedObject);

            Assert.That(root.Q<IntegerField>(LevelDesignerEngineEditor.SeedFieldName).value, Is.EqualTo(4321));
            Assert.That(root.Q<Toggle>(LevelDesignerEngineEditor.FixedSeedToggleName).value, Is.True);

            // The seed lives in the Seed card of the Settings section, apart from the sections that use it.
            var card = root.Q(LevelDesignerEngineEditor.SeedCardName);
            Assert.That(card.Contains(root.Q<IntegerField>(LevelDesignerEngineEditor.SeedFieldName)), Is.True);
            Assert.That(root.Q(LevelDesignerEngineEditor.SettingsSectionName).Contains(card), Is.True);
        }

        private static void Click(Button button)
        {
            using (var evt = NavigationSubmitEvent.GetPooled())
            {
                evt.target = button;
                button.SendEvent(evt);
            }
        }

        private VisualElement ShowEngine()
        {
            inspector = UnityEditor.Editor.CreateEditor(engine);
            var root = inspector.CreateInspectorGUI();
            window = EditorWindow.GetWindow<InspectorHostWindow>();
            window.rootVisualElement.Add(root);
            return root;
        }

        [Test]
        public void NewSeedButton_PicksAnotherSeedAndFixesIt_AsOneUndoStep()
        {
            engine.Randomness.Seed = 4321;
            engine.Randomness.UseFixedSeed = false;
            var root = ShowEngine();
            var explanation = root.Q<Label>(LevelDesignerEngineEditor.SeedExplanationName);
            Assert.That(explanation.text, Is.EqualTo(LevelDesignerEngineEditor.FreeSeedExplanation));
            Undo.IncrementCurrentGroup();

            Click(root.Q<Button>(LevelDesignerEngineEditor.NewSeedButtonName));

            var seed = engine.Randomness.Seed;
            Assert.That(seed, Is.Not.EqualTo(4321));
            Assert.That(engine.Randomness.UseFixedSeed, Is.True);
            Assert.That(explanation.text, Is.EqualTo(LevelDesignerEngineEditor.FixedSeedExplanation));
            Assert.That(root.Q<Label>(LevelDesignerEngineEditor.PrefabSeedLineName).text, Is.EqualTo($"Seed {seed} (fixed)"));

            Undo.PerformUndo();
            Assert.That(engine.Randomness.Seed, Is.EqualTo(4321));
            Assert.That(engine.Randomness.UseFixedSeed, Is.False);
        }

        [Test]
        public void CopySeedButton_PutsTheSeedOnTheClipboard()
        {
            engine.Randomness.SetFixedSeed(987);
            var root = ShowEngine();
            var clipboard = EditorGUIUtility.systemCopyBuffer;
            try
            {
                Click(root.Q<Button>(LevelDesignerEngineEditor.CopySeedButtonName));
                Assert.That(EditorGUIUtility.systemCopyBuffer, Is.EqualTo("987"));
            }
            finally
            {
                EditorGUIUtility.systemCopyBuffer = clipboard;
            }
        }

        [Test]
        public void ClearPlaced_IsSingleUndoStep()
        {
            engine.PrefabGeneration.Density = 5;
            ObjectPlacement.PlaceInArea(engine, Vector3.zero, Vector3.up);
            Undo.IncrementCurrentGroup();

            Assert.That(ObjectPlacement.ClearPlaced(engine), Is.EqualTo(5));
            Assert.That(engine.transform.childCount, Is.EqualTo(0));

            Undo.PerformUndo();
            Assert.That(engine.transform.childCount, Is.EqualTo(5));
        }

        [Test]
        public void ClearPlacedMenu_IsEnabledOnlyWithPlacedObjects()
        {
            var command = new MenuCommand(engine);
            Assert.That(LevelDesignerEngineMenu.CanClearPlaced(command), Is.False);

            ObjectPlacement.Place(engine, Vector3.zero);
            Assert.That(LevelDesignerEngineMenu.CanClearPlaced(command), Is.True);

            LevelDesignerEngineMenu.ClearPlaced(command);
            Assert.That(engine.transform.childCount, Is.EqualTo(0));
        }

        [Test]
        public void Inspector_ToolbarSwitchesBetweenSections()
        {
            SessionState.EraseInt(LevelDesignerEngineEditor.SelectedSectionKey);
            inspector = UnityEditor.Editor.CreateEditor(engine);

            var root = inspector.CreateInspectorGUI();
            window = EditorWindow.GetWindow<InspectorHostWindow>();
            window.rootVisualElement.Add(root);
            var toolbar = root.Q<ToggleButtonGroup>(LevelDesignerEngineEditor.ToolbarName);
            var title = root.Q<Label>(LevelDesignerEngineEditor.SectionTitleName);
            var buttons = toolbar.Query<Button>().ToList();

            Assert.That(buttons.Select(button => button.tooltip), Is.EqualTo(new[]
            {
                LevelDesignerEngineEditor.PrefabGenerationLabel,
                LevelDesignerEngineEditor.TerrainGenerationLabel,
                LevelDesignerEngineEditor.TexturePaintingLabel,
                LevelDesignerEngineEditor.BlockedAreasLabel,
                LevelDesignerEngineEditor.SettingsLabel,
            }));
            Assert.That(buttons.All(button => button.iconImage.texture != null), Is.True);
            Assert.That(title.text, Is.EqualTo(LevelDesignerEngineEditor.PrefabGenerationLabel));

            var terrain = new ToggleButtonGroupState(0, buttons.Count);
            terrain[1] = true;
            toolbar.value = terrain;

            Assert.That(title.text, Is.EqualTo(LevelDesignerEngineEditor.TerrainGenerationLabel));
            Assert.That(root.Q(LevelDesignerEngineEditor.PrefabGenerationSectionName).style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(root.Q(LevelDesignerEngineEditor.TerrainGenerationSectionName).style.display.value, Is.EqualTo(DisplayStyle.Flex));

            var texture = new ToggleButtonGroupState(0, buttons.Count);
            texture[2] = true;
            toolbar.value = texture;

            Assert.That(title.text, Is.EqualTo(LevelDesignerEngineEditor.TexturePaintingLabel));
            Assert.That(root.Q(LevelDesignerEngineEditor.TerrainGenerationSectionName).style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(root.Q(LevelDesignerEngineEditor.TexturePaintingSectionName).style.display.value, Is.EqualTo(DisplayStyle.Flex));

            var blocked = new ToggleButtonGroupState(0, buttons.Count);
            blocked[3] = true;
            toolbar.value = blocked;

            Assert.That(title.text, Is.EqualTo(LevelDesignerEngineEditor.BlockedAreasLabel));
            Assert.That(root.Q(LevelDesignerEngineEditor.BlockedAreasSectionName).style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(root.Q(LevelDesignerEngineEditor.TexturePaintingSectionName).style.display.value, Is.EqualTo(DisplayStyle.None));

            var settings = new ToggleButtonGroupState(0, buttons.Count);
            settings[4] = true;
            toolbar.value = settings;

            Assert.That(title.text, Is.EqualTo(LevelDesignerEngineEditor.SettingsLabel));
            Assert.That(root.Q(LevelDesignerEngineEditor.SettingsSectionName).style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(root.Q(LevelDesignerEngineEditor.BlockedAreasSectionName).style.display.value, Is.EqualTo(DisplayStyle.None));
        }
    }
}
