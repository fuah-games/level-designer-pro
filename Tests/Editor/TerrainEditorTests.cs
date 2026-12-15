using FuahGames.LevelDesignerPro.Placement;
using System.Linq;
using FuahGames.LevelDesignerPro.Editor.Areas;
using FuahGames.LevelDesignerPro.Editor.Terrains;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Tests
{
    public class TerrainEditorTests
    {
        // Hosts the Inspector in a panel, so UI Toolkit dispatches events.
        private sealed class TerrainHostWindow : EditorWindow
        {
        }

        private const int Resolution = 33;

        private LevelDesignerEngine engine;
        private TerrainData data;
        private GameObject terrainObject;
        private TerrainProfile profile;
        private UnityEditor.Editor inspector;
        private TerrainHostWindow window;

        [SetUp]
        public void SetUp()
        {
            data = new TerrainData { heightmapResolution = Resolution, size = new Vector3(200f, 50f, 200f) };
            terrainObject = Terrain.CreateTerrainGameObject(data);
            profile = TerrainProfile.Create(TerrainTemplate.Island);

            engine = LevelDesignerEngine.Create();
            engine.Terrain = terrainObject.GetComponent<Terrain>();
            engine.TerrainProfile = profile;
            SessionState.EraseInt(LevelDesignerEngineEditor.SelectedSectionKey);
        }

        [TearDown]
        public void TearDown()
        {
            if (window != null)
                window.Close();
            window = null;
            if (inspector != null)
                Object.DestroyImmediate(inspector);
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(terrainObject);
            Object.DestroyImmediate(data);
            Object.DestroyImmediate(profile);
        }

        private float[,] Heights() => data.GetHeights(0, 0, Resolution, Resolution);

        private static bool AnyAbove(float[,] heights, float value) => heights.Cast<float>().Any(h => h > value);

        private VisualElement ShowInspector(Object target)
        {
            inspector = UnityEditor.Editor.CreateEditor(target);
            var root = inspector.CreateInspectorGUI();
            window = EditorWindow.GetWindow<TerrainHostWindow>();
            window.rootVisualElement.Add(root);
            return root;
        }

        private static void Click(Button button)
        {
            // A Button runs its action on a submit event (the keyboard/gamepad "click").
            using (var evt = NavigationSubmitEvent.GetPooled())
            {
                evt.target = button;
                button.SendEvent(evt);
            }
        }

        [Test]
        public void Generate_InEditMode_IsOneUndoStep()
        {
            Assert.That(AnyAbove(Heights(), 0f), Is.False);
            engine.Randomness.SetFixedSeed(5);
            Undo.IncrementCurrentGroup();

            TerrainGeneration.Generate(engine);
            Assert.That(AnyAbove(Heights(), 0f), Is.True);

            Undo.PerformUndo();
            Assert.That(AnyAbove(Heights(), 0f), Is.False);
        }

        [Test]
        public void PlacingTerrainTrees_InEditMode_IsOneUndoStep()
        {
            var pine = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pine.transform.position = new Vector3(0f, -1000f, 0f);
            var palette = PrefabPalette.Create(pine);
            palette.Entries[0].PlaceAsTerrainTree = true;
            engine.Palette = palette;
            engine.PrefabGeneration.Density = 10;
            engine.PrefabGeneration.AreaRadius = 5f;
            engine.Randomness.SetFixedSeed(5);
            Physics.SyncTransforms();
            var terrain = engine.Terrain;
            var center = terrain.transform.position + new Vector3(terrain.terrainData.size.x / 2f, 0f, terrain.terrainData.size.z / 2f);
            Undo.IncrementCurrentGroup();

            ObjectPlacement.PlaceInArea(engine, center, Vector3.up);
            Assert.That(terrain.terrainData.treeInstanceCount, Is.GreaterThan(0));

            Undo.PerformUndo();
            Assert.That(terrain.terrainData.treeInstanceCount, Is.Zero);
            Object.DestroyImmediate(pine);
            Object.DestroyImmediate(palette);
        }

        [Test]
        public void ResetTerrain_InEditMode_FlattensTheTerrain_AsOneUndoStep()
        {
            engine.Randomness.SetFixedSeed(5);
            TerrainGeneration.Generate(engine);
            var generated = Heights();
            Assert.That(AnyAbove(generated, 0f), Is.True);

            Undo.IncrementCurrentGroup();
            TerrainGeneration.ResetTerrain(engine);
            Assert.That(AnyAbove(Heights(), 0f), Is.False, "flat again");

            Undo.PerformUndo();
            var restored = Heights();
            for (var y = 0; y < Resolution; y++)
            for (var x = 0; x < Resolution; x++)
                Assert.That(restored[y, x], Is.EqualTo(generated[y, x]).Within(1e-6f));
        }

        [Test]
        public void ResetTerrainMenu_IsEnabledOnlyWithATerrain_AndFlattensIt()
        {
            var command = new MenuCommand(engine);
            Assert.That(LevelDesignerEngineMenu.CanResetTerrain(command), Is.True);

            engine.Randomness.SetFixedSeed(5);
            TerrainGeneration.Generate(engine);
            Assert.That(AnyAbove(Heights(), 0f), Is.True);

            LevelDesignerEngineMenu.ResetTerrain(command);
            Assert.That(AnyAbove(Heights(), 0f), Is.False);

            engine.Terrain = null;
            Assert.That(LevelDesignerEngineMenu.CanResetTerrain(command), Is.False);
            Assert.That(LevelDesignerEngineMenu.CanResetTerrain(new MenuCommand(terrainObject)), Is.False, "only for the engine component");
        }

        [Test]
        public void Section_ShowsTerrainFieldsAndGenerates()
        {
            engine.Randomness.SetFixedSeed(6);
            var root = ShowInspector(engine);

            Assert.That(root.Q<ObjectField>(LevelDesignerEngineEditor.TerrainFieldName), Is.Not.Null);
            Assert.That(root.Q<ObjectField>(LevelDesignerEngineEditor.ProfileFieldName), Is.Not.Null);
            Assert.That(root.Q<Button>(LevelDesignerEngineEditor.NewTerrainButtonName), Is.Not.Null);
            Assert.That(root.Q<Button>(LevelDesignerEngineEditor.NewProfileButtonName), Is.Not.Null);
            Assert.That(root.Q(TerrainProfileView.DetailsName), Is.Not.Null);

            var generate = root.Q<Button>(LevelDesignerEngineEditor.GenerateTerrainButtonName);
            Assert.That(generate.enabledSelf, Is.True);

            Click(generate);
            Assert.That(AnyAbove(Heights(), 0f), Is.True);
        }

        [Test]
        public void Section_DisablesGenerateAndExplains_WhenSomethingIsMissing()
        {
            engine.TerrainProfile = null;
            var root = ShowInspector(engine);

            Assert.That(root.Q<Button>(LevelDesignerEngineEditor.GenerateTerrainButtonName).enabledSelf, Is.False);
            var help = root.Query<HelpBox>().ToList().Single(box => box.text.Contains("Terrain Profile"));
            Assert.That(help.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void ProfileView_ShowsATemplateMenuButton_NotAPresetDropdown()
        {
            var root = ShowInspector(profile);

            var button = root.Q<Button>(TerrainProfileView.TemplateButtonName);
            Assert.That(button.text, Does.StartWith("Start from template"));
            Assert.That(root.Query<EnumField>().ToList().Count, Is.EqualTo(0), "nothing that looks like a stored setting");
        }

        [Test]
        public void StartFromTemplate_OnAnEmptyProfile_FillsItWithoutAsking_AndUndoRestores()
        {
            profile.Layers.Clear();
            var view = new TerrainProfileView { ChooseMode = (_, __) => { Assert.Fail("must not ask for an empty profile"); return null; } };
            view.SetProfile(profile);

            Undo.IncrementCurrentGroup();
            Assert.That(view.StartFromTemplate(TerrainTemplate.Mountains), Is.True);
            Assert.That(profile.Layers.Count, Is.EqualTo(4));

            Undo.PerformUndo();
            Assert.That(profile.Layers.Count, Is.EqualTo(0));
        }

        [Test]
        public void StartFromTemplate_OnAProfileWithLayers_AsksAndReplaces()
        {
            string asked = null;
            var view = new TerrainProfileView { ChooseMode = (title, message) => { asked = message; return TemplateMode.Replace; } };
            view.SetProfile(profile);
            var before = profile.Layers.Count;

            Assert.That(view.StartFromTemplate(TerrainTemplate.Hills), Is.True);

            Assert.That(asked, Does.Contain($"{before} layers"));
            Assert.That(profile.Layers.Count, Is.EqualTo(2));
            Assert.That(profile.SeaLevel, Is.EqualTo(0.1f));
        }

        [Test]
        public void StartFromTemplate_AddToExisting_KeepsYourLayers_AndSelectsTheNewOnes()
        {
            var view = new TerrainProfileView { ChooseMode = (_, __) => TemplateMode.Append };
            view.SetProfile(profile);
            var original = profile.Layers.ToList();
            profile.SeaLevel = 0.6f;

            Undo.IncrementCurrentGroup();
            Assert.That(view.StartFromTemplate(TerrainTemplate.Hills), Is.True);

            Assert.That(profile.Layers.Count, Is.EqualTo(original.Count + 2));
            Assert.That(profile.Layers.Take(original.Count), Is.EqualTo(original));
            Assert.That(profile.SeaLevel, Is.EqualTo(0.6f));
            Assert.That(view.SelectedIndex, Is.EqualTo(original.Count + 1), "the last added layer is selected");

            Undo.PerformUndo();
            Assert.That(profile.Layers.Count, Is.EqualTo(original.Count));
        }

        [Test]
        public void ProfileView_ShowsHowManyDropletsErosionDrops_WhenItKnowsTheTerrain()
        {
            profile.Layers.Clear();
            profile.Add<HydraulicErosionLayer>().DropletsPer1000Cells = 100f;
            var view = new TerrainProfileView();
            view.SetProfile(profile);
            view.SelectedIndex = 0;

            var info = view.Q<Label>(TerrainProfileView.LayerInfoName);
            Assert.That(info.style.display.value, Is.EqualTo(DisplayStyle.None), "no terrain known yet");

            view.SetTerrain(0f, 100f, 513);

            Assert.That(info.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(info.text, Does.Contain("26,3").Or.Contain("26.3").Or.Contain("26 3").Or.Contain("26317"));
        }

        [Test]
        public void StartFromTemplate_Cancel_ChangesNothing()
        {
            var view = new TerrainProfileView { ChooseMode = (_, __) => null };
            view.SetProfile(profile);
            var original = profile.Layers.ToList();
            var seaLevel = profile.SeaLevel;

            Assert.That(view.StartFromTemplate(TerrainTemplate.Hills), Is.False);

            Assert.That(profile.Layers, Is.EqualTo(original));
            Assert.That(profile.SeaLevel, Is.EqualTo(seaLevel));
        }

        [Test]
        public void StartFromProfile_CopiesAnotherProfilesLayers()
        {
            var source = TerrainProfile.Create(TerrainTemplate.Hills);
            try
            {
                ((NoiseLayer)source.Layers[0]).Height = 0.77f;
                var view = new TerrainProfileView { ChooseMode = (_, __) => TemplateMode.Replace };
                view.SetProfile(profile);

                Assert.That(view.StartFromProfile(source), Is.True);

                Assert.That(profile.Layers.Count, Is.EqualTo(2));
                Assert.That(((NoiseLayer)profile.Layers[0]).Height, Is.EqualTo(0.77f));
                Assert.That(profile.Layers[0], Is.Not.SameAs(source.Layers[0]));
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void ProfileView_ShowsTheLayersWarning_OnlyWhenThereIsOne()
        {
            var root = ShowInspector(profile);
            var view = (TerrainProfileView)root;
            var layer = (ArchipelagoMaskLayer)view.AddLayer(typeof(ArchipelagoMaskLayer));

            var warning = root.Q<HelpBox>(TerrainProfileView.LayerWarningName);
            Assert.That(warning.style.display.value, Is.EqualTo(DisplayStyle.None), "the defaults are fine");

            Undo.RecordObject(profile, "test");
            layer.BaseHeight = 0.9f;
            EditorUtility.SetDirty(profile);
            view.SelectedIndex = view.SelectedIndex; // rebuild the box, as a property change does

            Assert.That(warning.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(warning.text, Does.Contain("Base Height"));
        }

        [Test]
        public void ProfileView_WarnsAboutASubtractLayerWithNothingToSubtractFrom_UntilItIsMovedDown()
        {
            ((NoiseLayer)profile.Layers[0]).Combine = NoiseCombine.Subtract; // the Island template starts with a Noise layer
            var root = ShowInspector(profile);
            var view = (TerrainProfileView)root;
            var warning = root.Q<HelpBox>(TerrainProfileView.LayerWarningName);

            Assert.That(view.SelectedIndex, Is.EqualTo(0));
            Assert.That(warning.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(warning.text, Does.Contain("nothing to subtract"));

            // Below the ridged noise layer there is something to subtract from.
            view.MoveSelected(1);

            Assert.That(view.SelectedIndex, Is.EqualTo(1));
            Assert.That(warning.style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        // A layer that doesn't explain itself, like a custom one might not.
        [System.Serializable]
        private sealed class PlainLayer : HeightLayer
        {
            public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
            {
            }
        }

        [Test]
        public void ProfileView_AboutThisLayer_StartsCollapsed_AndExplainsTheSelectedLayer()
        {
            SessionState.EraseBool(TerrainProfileView.AboutOpenKey);
            var root = ShowInspector(profile);
            var view = (TerrainProfileView)root;
            var about = root.Q<Foldout>(TerrainProfileView.LayerAboutName);
            var text = root.Q<Label>(TerrainProfileView.LayerAboutTextName);

            Assert.That(about.text, Is.EqualTo("About this layer"));
            Assert.That(about.value, Is.False, "collapsed by default");
            Assert.That(text.text, Is.EqualTo(new NoiseLayer().Description));

            view.SelectedIndex = 1; // the Island template's second layer is the ridged noise
            Assert.That(text.text, Is.EqualTo(new RidgedNoiseLayer().Description));
            Assert.That(text.text, Does.Contain("Plain Noise"));
        }

        [Test]
        public void ProfileView_AboutThisLayer_RemembersWhetherItWasOpen()
        {
            SessionState.EraseBool(TerrainProfileView.AboutOpenKey);
            var root = ShowInspector(profile);
            root.Q<Foldout>(TerrainProfileView.LayerAboutName).value = true;
            Assert.That(SessionState.GetBool(TerrainProfileView.AboutOpenKey, false), Is.True);

            var again = new TerrainProfileView();
            again.SetProfile(profile);
            Assert.That(again.Q<Foldout>(TerrainProfileView.LayerAboutName).value, Is.True, "a new view starts as the user left it");

            SessionState.EraseBool(TerrainProfileView.AboutOpenKey);
        }

        [Test]
        public void ProfileView_AboutThisLayer_IsHiddenForALayerWithoutADescription()
        {
            profile.Layers.Add(new PlainLayer());
            var root = ShowInspector(profile);
            var view = (TerrainProfileView)root;
            var about = root.Q<Foldout>(TerrainProfileView.LayerAboutName);

            view.SelectedIndex = profile.Layers.Count - 1;
            Assert.That(about.style.display.value, Is.EqualTo(DisplayStyle.None));

            view.SelectedIndex = 0;
            Assert.That(about.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void AddMenu_LabelsEachLayerWithAFewWordsOnWhatItIsFor()
        {
            Assert.That(TerrainProfileView.MenuLabel(new NoiseLayer()), Is.EqualTo("Noise - rolling hills and plains"));
            Assert.That(TerrainProfileView.MenuLabel(new RidgedNoiseLayer()), Is.EqualTo("Ridged Noise - mountain ranges"));
            Assert.That(TerrainProfileView.MenuLabel(new IslandMaskLayer()), Is.EqualTo("Island Mask - one island"));
            Assert.That(TerrainProfileView.MenuLabel(new ArchipelagoMaskLayer()), Is.EqualTo("Archipelago Mask - several islands"));
            Assert.That(TerrainProfileView.MenuLabel(new PlainLayer()), Is.EqualTo("PlainLayer"), "no hint, just the name");
        }

        [Test]
        public void SeaLevelGizmo_PutsTheWaterPlaneAtTheSeaHeightOverTheWholeTerrain()
        {
            terrainObject.transform.position = new Vector3(100f, 5f, -50f);
            data.size = new Vector3(400f, 50f, 200f);
            profile.SeaLevel = 0.2f;

            Assert.That(SeaLevelGizmo.TryGetPlane(engine, out var min, out var max, out var label), Is.True);

            // 5 m (the terrain's base) + 20% of 50 m = 15 m.
            Assert.That(min, Is.EqualTo(new Vector3(100f, 15f, -50f)));
            Assert.That(max, Is.EqualTo(new Vector3(500f, 15f, 150f)));
            Assert.That(label, Is.EqualTo("Sea level: 15 m (20%)"));
            Assert.That(label, Is.EqualTo(SeaLevelGizmo.Label(0.2f, TerrainGeneration.SeaLevelWorldY(engine))));
        }

        [Test]
        public void SeaLevelGizmo_FollowsTheSeaLevel()
        {
            data.size = new Vector3(200f, 50f, 200f);
            profile.SeaLevel = 0.2f;
            SeaLevelGizmo.TryGetPlane(engine, out var low, out _, out _);

            profile.SeaLevel = 0.6f;
            SeaLevelGizmo.TryGetPlane(engine, out var high, out _, out var label);

            Assert.That(low.y, Is.EqualTo(10f).Within(1e-4f));
            Assert.That(high.y, Is.EqualTo(30f).Within(1e-4f));
            Assert.That(label, Does.Contain("60%"));
        }

        [Test]
        public void SeaLevelGizmo_DrawsNothingWithoutATerrainOrAProfile()
        {
            engine.Terrain = null;
            Assert.That(SeaLevelGizmo.TryGetPlane(engine, out _, out _, out var label), Is.False);
            Assert.That(label, Is.Null);

            engine.Terrain = terrainObject.GetComponent<Terrain>();
            engine.TerrainProfile = null;
            Assert.That(SeaLevelGizmo.TryGetPlane(engine, out _, out _, out _), Is.False);

            Assert.That(SeaLevelGizmo.TryGetPlane(null, out _, out _, out _), Is.False);
        }

        [Test]
        public void SeaLevelGizmo_LabelStaysOnTheWaterNearestTheCamera()
        {
            var min = new Vector3(0f, 15f, 0f);
            var max = new Vector3(200f, 15f, 100f);

            Assert.That(SeaLevelGizmo.LabelPosition(min, max, new Vector3(50f, 300f, 40f)), Is.EqualTo(new Vector3(50f, 15f, 40f)), "above the terrain: right below the camera");
            Assert.That(SeaLevelGizmo.LabelPosition(min, max, new Vector3(-500f, 20f, 40f)), Is.EqualTo(new Vector3(0f, 15f, 40f)), "outside: on the nearest edge");
            Assert.That(SeaLevelGizmo.LabelPosition(min, max, new Vector3(900f, 20f, 900f)), Is.EqualTo(new Vector3(200f, 15f, 100f)), "outside: the nearest corner");
        }

        [Test]
        public void SeaLevelHandle_ConvertsAWorldHeightIntoAFractionOfTheTerrain()
        {
            // A terrain whose base is at 5 m and which is 50 m tall.
            Assert.That(SeaLevelGizmo.LevelFromWorldY(25f, 5f, 50f), Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(SeaLevelGizmo.LevelFromWorldY(5f, 5f, 50f), Is.EqualTo(0f));
            Assert.That(SeaLevelGizmo.LevelFromWorldY(55f, 5f, 50f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(SeaLevelGizmo.LevelFromWorldY(-100f, 5f, 50f), Is.EqualTo(0f), "below the terrain: clamped");
            Assert.That(SeaLevelGizmo.LevelFromWorldY(1000f, 5f, 50f), Is.EqualTo(1f), "above the terrain: clamped");
            Assert.That(SeaLevelGizmo.LevelFromWorldY(10f, 5f, 0f), Is.EqualTo(0f), "a flat terrain has nothing to convert");
        }

        [Test]
        public void SeaLevelHandle_DraggingSetsTheProfilesSeaLevel_AndIsOneUndoStep()
        {
            terrainObject.transform.position = new Vector3(0f, 5f, 0f);
            data.size = new Vector3(200f, 50f, 200f);
            profile.SeaLevel = 0.2f;
            Undo.IncrementCurrentGroup();

            SeaLevelGizmo.SetFromWorldY(engine, 30f);   // 5 m base + 50% of 50 m

            Assert.That(profile.SeaLevel, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(TerrainGeneration.SeaLevelWorldY(engine), Is.EqualTo(30f).Within(1e-4f), "the water ends up where the handle was");

            Undo.PerformUndo();
            Assert.That(profile.SeaLevel, Is.EqualTo(0.2f).Within(1e-5f));
        }

        [Test]
        public void SeaLevelHandle_DraggingPastTheTerrainStopsAtTheEnds()
        {
            data.size = new Vector3(200f, 50f, 200f);

            SeaLevelGizmo.SetFromWorldY(engine, 9999f);
            Assert.That(profile.SeaLevel, Is.EqualTo(1f));

            SeaLevelGizmo.SetFromWorldY(engine, -9999f);
            Assert.That(profile.SeaLevel, Is.EqualTo(0f));
        }

        // The Inspector follows through UI Toolkit's change tracking, which updates on the next editor ticks, so this waits for them.
        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator SeaLevelHandle_TheInspectorFollowsADragInTheSceneView()
        {
            data.size = new Vector3(200f, 50f, 200f);
            profile.SeaLevel = 0.2f;
            var root = ShowInspector(engine);
            var label = root.Q<Label>(TerrainProfileView.SeaLevelMetersName);
            Assert.That(label.text, Is.EqualTo("20% = 10 m"));

            SeaLevelGizmo.SetFromWorldY(engine, 20f);

            for (var tick = 0; tick < 60 && label.text != "40% = 20 m"; tick++)
                yield return null;

            Assert.That(label.text, Is.EqualTo("40% = 20 m"), "dragging in the Scene view updates the Inspector");
        }

        [Test]
        public void SeaLevelField_ShowsTheHeightInMetersNextToIt()
        {
            var view = new TerrainProfileView();
            view.SetProfile(profile);
            profile.SeaLevel = 0.2f;
            var label = view.Q<Label>(TerrainProfileView.SeaLevelMetersName);

            Assert.That(label.style.display.value, Is.EqualTo(DisplayStyle.None), "no terrain known, nothing to convert to meters");

            view.SetTerrain(5f, 50f);
            Assert.That(label.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(label.text, Is.EqualTo("20% = 15 m"));

            profile.SeaLevel = 0.4f;
            view.SelectedIndex = view.SelectedIndex; // rebuild, as a change to the slider does
            Assert.That(label.text, Is.EqualTo("40% = 25 m"));

            view.SetTerrain(0f, 0f);
            Assert.That(label.style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void EngineInspector_ShowsTheSeaLevelInMetersFromItsTerrain()
        {
            data.size = new Vector3(200f, 50f, 200f);
            profile.SeaLevel = 0.2f;

            var root = ShowInspector(engine);

            Assert.That(root.Q<Label>(TerrainProfileView.SeaLevelMetersName).text, Is.EqualTo("20% = 10 m"));
        }

        [Test]
        public void ProfileView_AddRemoveAndReorderLayers()
        {
            var view = new TerrainProfileView();
            view.SetProfile(profile);
            var original = profile.Layers.ToList();

            var added = view.AddLayer(typeof(RidgedNoiseLayer));
            Assert.That(profile.Layers.Count, Is.EqualTo(original.Count + 1));
            Assert.That(profile.Layers.Last(), Is.SameAs(added));
            Assert.That(view.SelectedIndex, Is.EqualTo(profile.Layers.Count - 1));

            view.MoveSelected(-1);
            Assert.That(profile.Layers[profile.Layers.Count - 2], Is.SameAs(added));

            view.RemoveSelected();
            Assert.That(profile.Layers, Is.EqualTo(original));
        }

        [Test]
        public void ProfileView_SelectedLayerBoxShowsItsFields()
        {
            var root = ShowInspector(profile);
            var title = root.Q<Label>(TerrainProfileView.DetailsTitleName);
            Assert.That(title.text, Is.EqualTo("Selected Layer: Noise"));

            var details = root.Q(TerrainProfileView.DetailsName);
            // Noise layer: name, strength, combine, height, scale, then in the Detail foldout octaves, persistence,
            // lacunarity, offset (enabled is the list toggle).
            Assert.That(OwnFields(details).Count, Is.EqualTo(9));
        }

        [Test]
        public void ProfileView_ArchipelagoLayer_CanBeAdded_AndShowsItsFields()
        {
            var root = ShowInspector(profile);
            var view = (TerrainProfileView)root;

            view.AddLayer(typeof(ArchipelagoMaskLayer));

            Assert.That(root.Q<Label>(TerrainProfileView.DetailsTitleName).text, Is.EqualTo("Selected Layer: Archipelago Mask"));
            // Name, Strength, Count, Min/Max Radius, Min Spacing, Profile, Cone Curve, Min/Max Height, Falloff, Base Height, Coast Noise, Coast Scale (Enabled is the list toggle).
            Assert.That(OwnFields(root.Q(TerrainProfileView.DetailsName)).Count, Is.EqualTo(14));
        }

        // The layer's own fields: not those of the Area of Effect foldout (every layer has one), nor the fields Unity
        // builds inside a nested class.
        private static System.Collections.Generic.List<PropertyField> OwnFields(VisualElement details)
        {
            return details.Query<PropertyField>().ToList()
                .Where(field => field.GetFirstAncestorOfType<AreaOfEffectFields>() == null && field.GetFirstAncestorOfType<PropertyField>() == null)
                .ToList();
        }

        private static string[] FieldNames(VisualElement group)
        {
            return OwnFields(group).Select(field => field.bindingPath.Substring(field.bindingPath.LastIndexOf('.') + 1)).ToArray();
        }

        [Test]
        public void SelectedLayer_GroupsItsFields_WithTheFinerOnesInAClosedFoldout()
        {
            SessionState.EraseBool(LdpStyle.GroupKey(TerrainProfileView.GroupNamePrefix + "detail"));
            var root = ShowInspector(profile);
            var view = (TerrainProfileView)root;
            view.SelectedIndex = 1; // the Island template's second layer is the ridged noise

            Assert.That(FieldNames(root.Q(TerrainProfileView.GroupNamePrefix + "blend")), Is.EqualTo(new[] { "strength", "combine" }));
            Assert.That(FieldNames(root.Q(TerrainProfileView.GroupNamePrefix + "shape")), Is.EqualTo(new[] { "height", "scale", "sharpness" }));
            var detail = root.Q<Foldout>(TerrainProfileView.GroupNamePrefix + "detail");
            Assert.That(detail.value, Is.False);
            Assert.That(FieldNames(detail), Is.EqualTo(new[] { "octaves", "persistence", "lacunarity", "offset" }));
            Assert.That(root.Q(TerrainProfileView.GroupNamePrefix + "other"), Is.Null);
        }

        [Test]
        public void EveryBuiltInLayer_HasAllItsFieldsInAGroup()
        {
            var root = ShowInspector(profile);
            var view = (TerrainProfileView)root;
            foreach (var type in TypeCache.GetTypesDerivedFrom<HeightLayer>().Where(t => !t.IsAbstract && t.Assembly == typeof(HeightLayer).Assembly))
            {
                view.AddLayer(type);
                Assert.That(root.Q(TerrainProfileView.GroupNamePrefix + "other"), Is.Null, type.Name);

                var named = LayerFieldLayout.For(profile.Layers.Last()).SelectMany(g => g.Fields).ToList();
                var shown = OwnFields(root.Q(TerrainProfileView.DetailsName)).Count - 1; // all but the name
                // Plain Noise lacks Sharpness, which it shares its layout with Ridged Noise.
                Assert.That(shown, Is.EqualTo(named.Count - (type == typeof(NoiseLayer) ? 1 : 0)), type.Name);
            }
        }

        [Test]
        public void TheAddMenu_OffersTheBuiltInLayers_ButNoTestLayers()
        {
            var builtIn = TypeCache.GetTypesDerivedFrom<HeightLayer>()
                .Where(t => !t.IsAbstract && t.Assembly == typeof(HeightLayer).Assembly);

            var offered = TerrainProfileView.AddableLayerTypes().ToArray();

            Assert.That(builtIn.ToArray(), Is.SubsetOf(offered));
            Assert.That(offered, Has.No.Member(typeof(TunableLayer)));
            Assert.That(offered.Select(t => t.Assembly.GetName().Name), Has.None.StartsWith("FuahGames.LevelDesignerPro.").And.EndsWith("Tests"));
        }

        [Test]
        public void TheAddMenu_GroupsTheLayers_SortedByName_WithCustomOnesLast()
        {
            var builtIn = TypeCache.GetTypesDerivedFrom<HeightLayer>()
                .Where(t => !t.IsAbstract && t.Assembly == typeof(HeightLayer).Assembly)
                .ToArray();

            var groups = TerrainProfileView.AddMenuGroups(builtIn.Append(typeof(TunableLayer)));

            Assert.That(groups.Select(g => g.Title).ToArray(),
                Is.EqualTo(new[] { "Shape", "Masks", "Erosion and Water", TerrainProfileView.CustomGroupTitle }));
            Assert.That(groups[0].Items.Select(i => i.Type).ToArray(), Is.EqualTo(new[] { typeof(CraterLayer), typeof(NoiseLayer), typeof(RidgedNoiseLayer), typeof(TerraceLayer) }));
            Assert.That(groups[1].Items.Select(i => i.Type).ToArray(), Is.EqualTo(new[] { typeof(ArchipelagoMaskLayer), typeof(IslandMaskLayer) }));
            Assert.That(groups[2].Items.Select(i => i.Type).ToArray(),
                Is.EqualTo(new[] { typeof(HydraulicErosionLayer), typeof(RiverLayer), typeof(ThermalErosionLayer) }));
            // A built-in layer missing from every group would show up here too.
            Assert.That(groups[3].Items.Select(i => i.Type).ToArray(), Is.EqualTo(new[] { typeof(TunableLayer) }));
        }

        [Test]
        public void TheAddMenu_LeavesOutGroupsWithNothingToOffer()
        {
            var groups = TerrainProfileView.AddMenuGroups(new[] { typeof(IslandMaskLayer) });

            Assert.That(groups.Select(g => g.Title).ToArray(), Is.EqualTo(new[] { "Masks" }));
        }

        [Test]
        public void ACustomLayersOwnFields_AreStillShown()
        {
            profile.Layers.Add(new TunableLayer());
            var root = ShowInspector(profile);
            ((TerrainProfileView)root).SelectedIndex = profile.Layers.Count - 1;

            Assert.That(FieldNames(root.Q(TerrainProfileView.GroupNamePrefix + "other")), Is.EqualTo(new[] { "amount" }));
        }

        [System.Serializable]
        private sealed class TunableLayer : HeightLayer
        {
            [SerializeField] private float amount = 1f;

            public override void Apply(float[,] heights, HeightContext context, SeededRandom random)
            {
                heights[0, 0] = amount;
            }
        }

        private static VisualElement[] Rows(VisualElement root) => root.Query(className: TerrainProfileView.LayerRowClass).ToList().ToArray();

        [Test]
        public void LayerRows_ShowTheNameOrTheType_AndASettingsSummary()
        {
            profile.Layers.Clear();
            var ridges = profile.Add<RidgedNoiseLayer>();
            ridges.Combine = NoiseCombine.Max;
            ridges.Height = 0.6f;
            var named = profile.Add<ArchipelagoMaskLayer>();
            named.CustomName = "East islands";
            named.Count = 5;
            named.Strength = 0.5f;
            var root = ShowInspector(profile);
            var rows = Rows(root);

            Assert.That(rows[0].Q<Label>(TerrainProfileView.RowNameName).text, Is.EqualTo("1  Ridged Noise"));
            Assert.That(rows[0].Q<Label>(TerrainProfileView.RowSummaryName).text, Is.EqualTo("Max 0.6"));
            Assert.That(rows[1].Q<Label>(TerrainProfileView.RowNameName).text, Is.EqualTo("2  East islands (Archipelago Mask)"));
            Assert.That(rows[1].Q<Label>(TerrainProfileView.RowSummaryName).text, Is.EqualTo("5 islands, 50%"));
            Assert.That(rows[1].tooltip, Is.EqualTo("Archipelago Mask"));

            ((TerrainProfileView)root).SelectedIndex = 1;
            Assert.That(root.Q<Label>(TerrainProfileView.DetailsTitleName).text, Is.EqualTo("Selected Layer: East islands (Archipelago Mask)"));
        }

        [Test]
        public void LayerRows_MarkALimitedAreaAndAWarning_OnlyWhereThereIsOne()
        {
            profile.Layers.Clear();
            profile.Add<NoiseLayer>().AreaOfEffect.Limit = true;
            profile.Add<ArchipelagoMaskLayer>().BaseHeight = 0.9f;
            var rows = Rows(ShowInspector(profile));

            Assert.That(rows[0].Q(TerrainProfileView.RowAreaName), Is.Not.Null);
            Assert.That(rows[0].Q(TerrainProfileView.RowWarningName), Is.Null);
            Assert.That(rows[1].Q(TerrainProfileView.RowAreaName), Is.Null);
            Assert.That(rows[1].Q(TerrainProfileView.RowWarningName).tooltip, Does.Contain("Base Height"));
        }

        [Test]
        public void ALayersName_IsEmptyByDefault_AndCopiedByDuplicate()
        {
            Assert.That(new NoiseLayer().CustomName, Is.Empty);

            var view = new TerrainProfileView();
            view.SetProfile(profile);
            profile.Layers[0].CustomName = "Base hills";

            Assert.That(view.DuplicateSelected().CustomName, Is.EqualTo("Base hills"));
        }

        [Test]
        public void Section_IsLaidOutInTitledCards()
        {
            var root = ShowInspector(engine);

            var card = root.Q(LevelDesignerEngineEditor.TerrainCardName);
            Assert.That(card.ClassListContains(LdpStyle.Card), Is.True);
            Assert.That(card.Q(LevelDesignerEngineEditor.TerrainFieldName), Is.Not.Null);
            Assert.That(card.Q(LevelDesignerEngineEditor.ProfileFieldName), Is.Not.Null);
            var water = root.Q(TerrainProfileView.WaterCardName);
            Assert.That(water.ClassListContains(LdpStyle.Card), Is.True);
            Assert.That(water.Q(TerrainProfileView.SeaLevelFieldName), Is.Not.Null);
        }

        [Test]
        public void ResetTerrainButton_Flattens_AndNeedsATerrain()
        {
            engine.Randomness.SetFixedSeed(5);
            TerrainGeneration.Generate(engine);
            var root = ShowInspector(engine);
            var reset = root.Q<Button>(LevelDesignerEngineEditor.ResetTerrainButtonName);
            Assert.That(reset.enabledSelf, Is.True);

            Click(reset);
            Assert.That(AnyAbove(Heights(), 0f), Is.False);

            engine.Terrain = null;
            var again = ShowInspector(engine);
            Assert.That(again.Q<Button>(LevelDesignerEngineEditor.ResetTerrainButtonName).enabledSelf, Is.False);
        }

        [Test]
        public void SeedLine_SaysTheSeedAndWhetherItIsFixed()
        {
            engine.Randomness.SetFixedSeed(42);
            var root = ShowInspector(engine);
            Assert.That(root.Q<Label>(LevelDesignerEngineEditor.TerrainSeedLineName).text, Is.EqualTo("Seed 42 (fixed)"));

            engine.Randomness.UseFixedSeed = false;
            var again = ShowInspector(engine);
            Assert.That(again.Q<Label>(LevelDesignerEngineEditor.TerrainSeedLineName).text, Is.EqualTo("Seed 42 (not fixed)"));
        }
    }
}
