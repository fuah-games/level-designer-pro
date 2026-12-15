using System.Linq;
using FuahGames.LevelDesignerPro.Editor;
using FuahGames.LevelDesignerPro.Editor.Terrains;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Tests
{
    public class TextureEditorTests
    {
        // Hosts the Inspector in a panel, so UI Toolkit dispatches events.
        private sealed class TextureHostWindow : EditorWindow
        {
        }

        private const int Resolution = 33;

        private LevelDesignerEngine engine;
        private TerrainData data;
        private GameObject terrainObject;
        private TerrainProfile terrainProfile;
        private TextureProfile textureProfile;
        private TerrainLayer baseLayer;
        private TerrainLayer rockLayer;
        private UnityEditor.Editor inspector;
        private TextureHostWindow window;

        [SetUp]
        public void SetUp()
        {
            data = new TerrainData { heightmapResolution = Resolution, size = new Vector3(200f, 50f, 200f), alphamapResolution = 16 };
            terrainObject = Terrain.CreateTerrainGameObject(data);
            terrainProfile = TerrainProfile.Create(TerrainTemplate.Island);
            baseLayer = new TerrainLayer { name = "Grass" };
            rockLayer = new TerrainLayer { name = "Rock" };
            textureProfile = ScriptableObject.CreateInstance<TextureProfile>();
            textureProfile.BaseLayer = baseLayer;
            textureProfile.Add(rockLayer).MinSlope = 15f;

            engine = LevelDesignerEngine.Create();
            engine.Terrain = terrainObject.GetComponent<Terrain>();
            engine.TerrainProfile = terrainProfile;
            engine.TextureProfile = textureProfile;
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
            Object.DestroyImmediate(terrainProfile);
            Object.DestroyImmediate(textureProfile);
            Object.DestroyImmediate(baseLayer);
            Object.DestroyImmediate(rockLayer);
        }

        private VisualElement ShowInspector(Object target)
        {
            inspector = UnityEditor.Editor.CreateEditor(target);
            var root = inspector.CreateInspectorGUI();
            window = EditorWindow.GetWindow<TextureHostWindow>();
            window.rootVisualElement.Add(root);
            return root;
        }

        private static void Click(Button button)
        {
            using (var evt = NavigationSubmitEvent.GetPooled())
            {
                evt.target = button;
                button.SendEvent(evt);
            }
        }

        [Test]
        public void Paint_InEditMode_IsOneUndoStep()
        {
            engine.Randomness.SetFixedSeed(5);
            TerrainGeneration.Generate(engine);
            Assert.That(data.terrainLayers.Length, Is.EqualTo(0));
            Undo.IncrementCurrentGroup();

            TerrainTexturing.Paint(engine);
            Assert.That(data.terrainLayers.Length, Is.EqualTo(2));

            Undo.PerformUndo();
            Assert.That(data.terrainLayers.Length, Is.EqualTo(0));
        }

        [Test]
        public void GenerateWithPaint_InEditMode_IsOneUndoStep()
        {
            engine.Randomness.SetFixedSeed(5);
            engine.PaintAfterGenerating = true;
            Undo.IncrementCurrentGroup();

            TerrainGeneration.Generate(engine);
            Assert.That(data.terrainLayers.Length, Is.EqualTo(2));

            Undo.PerformUndo();
            Assert.That(data.terrainLayers.Length, Is.EqualTo(0));
        }

        [Test]
        public void ProfileView_AddsRemovesAndMovesRules()
        {
            var view = new TextureProfileView();
            view.SetProfile(textureProfile);
            Assert.That(view.Query(className: TextureProfileView.RuleRowClass).ToList().Count, Is.EqualTo(1));

            view.AddRule();
            Assert.That(textureProfile.Rules.Count, Is.EqualTo(2));
            Assert.That(view.SelectedIndex, Is.EqualTo(1));

            view.MoveSelected(-1);
            Assert.That(textureProfile.Rules[0].Layer, Is.Null);
            Assert.That(textureProfile.Rules[1].Layer, Is.SameAs(rockLayer));

            view.RemoveSelected();
            Assert.That(textureProfile.Rules.Count, Is.EqualTo(1));
            Assert.That(textureProfile.Rules[0].Layer, Is.SameAs(rockLayer));
        }

        [Test]
        public void ProfileView_WarnsAboutARuleThatPaintsNothing()
        {
            Assert.That(TextureProfileView.Warning(new TextureRule()), Does.Contain("no Layer"));
            Assert.That(TextureProfileView.Warning(new TextureRule { Layer = rockLayer, Strength = 0f }), Does.Contain("Strength"));
            Assert.That(TextureProfileView.Warning(new TextureRule { Layer = rockLayer }), Is.Null);
        }

        [Test]
        public void TextureSection_PaintButton_PaintsAndExplainsWhatIsMissing()
        {
            engine.Randomness.SetFixedSeed(5);
            TerrainGeneration.Generate(engine);
            var root = ShowInspector(engine);
            var button = root.Q<Button>(LevelDesignerEngineEditor.PaintTexturesButtonName);
            Assert.That(button.enabledSelf, Is.True);

            Click(button);
            Assert.That(data.terrainLayers.Length, Is.EqualTo(2));

            textureProfile.BaseLayer = null;
            engine.TextureProfile = null;
            var again = UnityEditor.Editor.CreateEditor(engine);
            var secondRoot = again.CreateInspectorGUI();
            Assert.That(secondRoot.Q<Button>(LevelDesignerEngineEditor.PaintTexturesButtonName).enabledSelf, Is.False);
            Object.DestroyImmediate(again);
        }

        [Test]
        public void ExecutionMode_IsShownInTheSettingsSection()
        {
            var root = ShowInspector(engine);

            var field = root.Q(LevelDesignerEngineEditor.ExecutionFieldName);
            Assert.That(field, Is.Not.Null);
            Assert.That(root.Q(LevelDesignerEngineEditor.SettingsSectionName).Contains(field), Is.True);
            Assert.That(engine.Execution, Is.EqualTo(ExecutionMode.Burst));
        }

        [Test]
        public void RuleRows_ShowTheNameTheSummaryAndMarks()
        {
            var rock = textureProfile.Rules[0];
            rock.CustomName = "Cliffs";
            rock.NoiseAmount = 0.5f;
            var empty = new TextureRule { NearRivers = true };
            textureProfile.Rules.Add(empty);
            var root = ShowInspector(textureProfile);
            var rows = root.Query(className: TextureProfileView.RuleRowClass).ToList();

            Assert.That(rows[0].Q<Label>(TextureProfileView.RowNameName).text, Is.EqualTo("1  Cliffs (Rock)"));
            Assert.That(rows[0].Q<Label>(TextureProfileView.RowSummaryName).text, Is.EqualTo("15-90\u00B0"));
            Assert.That(rows[0].Q(TextureProfileView.RowSwatchName), Is.Not.Null);
            Assert.That(rows[0].Q(TextureProfileView.RowNoiseName), Is.Not.Null);
            Assert.That(rows[0].Q(TextureProfileView.RowRiversName), Is.Null);
            Assert.That(rows[0].Q(TextureProfileView.RowWarningName), Is.Null);
            Assert.That(rows[1].Q<Label>(TextureProfileView.RowNameName).text, Is.EqualTo("2  (no layer)"));
            Assert.That(rows[1].Q(TextureProfileView.RowRiversName), Is.Not.Null);
            Assert.That(rows[1].Q(TextureProfileView.RowWarningName).tooltip, Does.Contain("no Layer"));
            Assert.That(root.Q<Label>(TextureProfileView.DetailsTitleName).text, Is.EqualTo("Selected Rule: Cliffs (Rock)"));
        }

        [Test]
        public void SelectedRule_ShowsEveryField_InItsGroup_AndNoiseScaleOnlyWithNoise()
        {
            var root = ShowInspector(textureProfile);
            var details = root.Q(TextureProfileView.DetailsName);

            var shown = details.Query<UnityEditor.UIElements.PropertyField>().ToList()
                .Select(field => field.bindingPath.Substring(field.bindingPath.LastIndexOf('.') + 1)).ToList();
            var serialized = typeof(TextureRule).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Select(field => field.Name).Where(name => name != "enabled");
            Assert.That(shown, Is.EquivalentTo(serialized));
            foreach (var group in new[] { "paint", "height", "slope", "curvature", "variation" })
                Assert.That(details.Q(TextureProfileView.GroupNamePrefix + group), Is.Not.Null, group);
            Assert.That(details.Q(TextureProfileView.NoiseOptionsName).style.display.value, Is.EqualTo(DisplayStyle.None));

            textureProfile.Rules[0].NoiseAmount = 0.3f;
            var view = (TextureProfileView)root;
            view.SelectedIndex = 0; // rebuild, as a change to the slider does
            Assert.That(details.Q(TextureProfileView.NoiseOptionsName).style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void DuplicateRule_CopiesItBelow_AsOneUndoStep()
        {
            textureProfile.Rules[0].CustomName = "Cliffs";
            var view = new TextureProfileView();
            view.SetProfile(textureProfile);
            Undo.IncrementCurrentGroup();

            var copy = view.DuplicateSelected();

            Assert.That(textureProfile.Rules.Count, Is.EqualTo(2));
            Assert.That(textureProfile.Rules[1], Is.SameAs(copy));
            Assert.That(view.SelectedIndex, Is.EqualTo(1));
            Assert.That(copy.CustomName, Is.EqualTo("Cliffs"));
            Assert.That(copy.Layer, Is.SameAs(rockLayer));
            Assert.That(copy.MinSlope, Is.EqualTo(15f));

            Undo.PerformUndo();
            Assert.That(textureProfile.Rules.Count, Is.EqualTo(1));
        }

        [Test]
        public void Section_IsLaidOutInTitledCards_WithTheProfileShownEvenWithoutOne()
        {
            engine.TextureProfile = null;
            var root = ShowInspector(engine);

            var card = root.Q(TextureProfileView.SettingsCardName);
            Assert.That(card.ClassListContains(LdpStyle.Card), Is.True);
            var profileField = card.Q(LevelDesignerEngineEditor.TextureProfileFieldName);
            Assert.That(profileField, Is.Not.Null);
            Assert.That(profileField.parent.style.display.value, Is.Not.EqualTo(DisplayStyle.None));
            Assert.That(card.Q(TextureProfileView.BaseLayerFieldName).style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void ResetTexturesButton_LeavesOnlyTheBaseLayer_AsOneUndoStep()
        {
            engine.Randomness.SetFixedSeed(5);
            TerrainGeneration.Generate(engine);
            TerrainTexturing.Paint(engine);
            var root = ShowInspector(engine);
            Assert.That(root.Q<Label>(LevelDesignerEngineEditor.TextureSeedLineName).text, Is.EqualTo("Seed 5 (fixed)"));
            Undo.IncrementCurrentGroup();

            Click(root.Q<Button>(LevelDesignerEngineEditor.ResetTexturesButtonName));

            Assert.That(data.terrainLayers, Is.EqualTo(new[] { baseLayer }));
            var weights = data.GetAlphamaps(0, 0, data.alphamapResolution, data.alphamapResolution);
            Assert.That(weights.Cast<float>().All(w => Mathf.Abs(w - 1f) < 0.01f), Is.True);
            Assert.That(engine.Randomness.Seed, Is.EqualTo(5), "not a generation");

            Undo.PerformUndo();
            Assert.That(data.terrainLayers.Length, Is.EqualTo(2));
        }

        [Test]
        public void TextureProfileAsset_HasItsOwnInspector()
        {
            var root = ShowInspector(textureProfile);

            Assert.That(root, Is.InstanceOf<TextureProfileView>());
            Assert.That(root.Q(TextureProfileView.BaseLayerFieldName), Is.Not.Null);
        }
    }
}
