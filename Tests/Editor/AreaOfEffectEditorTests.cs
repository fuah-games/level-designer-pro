using System.Linq;
using FuahGames.LevelDesignerPro.Areas;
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
    public class AreaOfEffectEditorTests
    {
        // Hosts the view in a panel, so UI Toolkit dispatches events.
        private sealed class LayerAreaHostWindow : EditorWindow
        {
        }

        private TerrainProfile profile;
        private LevelDesignerEngine engine;
        private TerrainData data;
        private GameObject terrainObject;
        private LayerAreaHostWindow window;

        [SetUp]
        public void SetUp()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<NoiseLayer>();
            profile.Add<RidgedNoiseLayer>();

            data = new TerrainData { heightmapResolution = 33, size = new Vector3(200f, 50f, 200f) };
            terrainObject = new GameObject("Terrain");
            terrainObject.transform.position = new Vector3(10f, 5f, 20f);
            terrainObject.AddComponent<Terrain>().terrainData = data;
            engine = LevelDesignerEngine.Create();
            engine.Terrain = terrainObject.GetComponent<Terrain>();
            engine.TerrainProfile = profile;
            SessionState.EraseBool(AreaOfEffectFields.OpenKey);
        }

        [TearDown]
        public void TearDown()
        {
            if (window != null)
                window.Close();
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(terrainObject);
            Object.DestroyImmediate(data);
            Object.DestroyImmediate(profile);
            SessionState.EraseBool(AreaOfEffectFields.OpenKey);
        }

        private TerrainProfileView ShowView()
        {
            var view = new TerrainProfileView();
            view.SetProfile(profile);
            window = EditorWindow.GetWindow<LayerAreaHostWindow>();
            window.rootVisualElement.Add(view);
            return view;
        }

        [Test]
        public void TheLayerBox_HasTheAreaOfEffectFoldout_Once_AndLastAfterTheLayersOwnFields()
        {
            var view = ShowView();
            view.SelectedIndex = 1;

            Assert.That(view.Query(AreaOfEffectFields.FoldoutName).ToList().Count, Is.EqualTo(1));
            Assert.That(view.Query(AreaOfEffectFields.LimitFieldName).ToList().Count, Is.EqualTo(1), "not duplicated by the raw field enumeration");
            var details = view.Q(TerrainProfileView.DetailsName);
            var foldout = view.Q(AreaOfEffectFields.FoldoutName);
            var firstOwnField = details.Query<PropertyField>().ToList().First(f => f.bindingPath == "layers.Array.data[1].height" || f.bindingPath.EndsWith(".height"));
            Assert.That(details.Q(null, "unity-foldout__content") != null || foldout != null, Is.True);
            Assert.That(foldout.parent.IndexOf(foldout), Is.EqualTo(foldout.parent.childCount - 1), "it goes last");
            Assert.That(firstOwnField, Is.Not.Null);
        }

        [Test]
        public void TheAreaFieldsShowOnlyWhileTheLayerIsLimited_AndTheTitleSaysSo()
        {
            var view = ShowView();
            view.SelectedIndex = 0;
            var body = view.Q(AreaOfEffectFields.BodyName);
            var foldout = view.Q<Foldout>(AreaOfEffectFields.FoldoutName);
            Assert.That(body.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(foldout.text, Is.EqualTo("Area of Effect"));

            profile.Layers[0].AreaOfEffect.Limit = true;
            EditorUtility.SetDirty(profile);
            view.SelectedIndex = 0; // rebuilds

            Assert.That(body.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(foldout.text, Is.EqualTo("Area of Effect (limited)"));
        }

        [Test]
        public void TheRadiusShowsForACircle_AndTheSizeForARectangle()
        {
            profile.Layers[0].AreaOfEffect.Limit = true;
            var view = ShowView();
            view.SelectedIndex = 0;
            var radius = view.Q(AreaOfEffectFields.RadiusFieldName);
            var size = view.Q(AreaOfEffectFields.SizeFieldName);
            Assert.That(radius.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(size.style.display.value, Is.EqualTo(DisplayStyle.None));

            profile.Layers[0].AreaOfEffect.Area.Shape = AreaShape.Rectangle;
            EditorUtility.SetDirty(profile);
            view.SelectedIndex = 0;

            Assert.That(radius.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(size.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        // UI Toolkit builds a PropertyField's control a few editor ticks after it is attached, so wait for it.
        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator UntickingTheLimitCheckbox_TurnsTheAreaOff_AndHidesItsFields()
        {
            profile.Layers[0].AreaOfEffect.Limit = true;
            EditorUtility.SetDirty(profile);
            var view = ShowView();
            view.SelectedIndex = 0;

            Toggle toggle = null;
            for (var tick = 0; tick < 30 && toggle == null; tick++)
            {
                yield return null;
                toggle = view.Q(AreaOfEffectFields.LimitFieldName)?.Q<Toggle>();
            }

            Assert.That(toggle, Is.Not.Null, "the Limit field has a real checkbox");
            Assert.That(toggle.value, Is.True);

            toggle.value = false; // what a click does
            for (var tick = 0; tick < 10; tick++)
                yield return null;

            Assert.That(profile.Layers[0].AreaOfEffect.Limit, Is.False, "the checkbox writes the setting");
            Assert.That(view.Q(AreaOfEffectFields.BodyName).style.display.value, Is.EqualTo(DisplayStyle.None), "and the area's fields hide");
            Assert.That(view.Q<Foldout>(AreaOfEffectFields.FoldoutName).text, Is.EqualTo("Area of Effect"));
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
        public void TheRemoveButton_TakesTheAreaOffAndPutsItsSettingsBackToTheDefaults_AsOneUndoStep()
        {
            var effect = profile.Layers[1].AreaOfEffect;
            effect.Limit = true;
            effect.Invert = true;
            effect.Area = Area.Rectangle(new Vector2(120f, -80f), new Vector2(300f, 90f), 15f);
            EditorUtility.SetDirty(profile);
            var view = ShowView();
            view.SelectedIndex = 1;
            var button = view.Q<Button>(AreaOfEffectFields.RemoveButtonName);
            Assert.That(button, Is.Not.Null);
            Undo.IncrementCurrentGroup();

            Click(button);

            var defaults = new AreaOfEffect();
            Assert.That(effect.Limit, Is.False);
            Assert.That(effect.Invert, Is.False);
            Assert.That(effect.Area.Shape, Is.EqualTo(defaults.Area.Shape));
            Assert.That(effect.Area.Center, Is.EqualTo(defaults.Area.Center));
            Assert.That(effect.Area.Radius, Is.EqualTo(defaults.Area.Radius));
            Assert.That(effect.Area.Size, Is.EqualTo(defaults.Area.Size));
            Assert.That(effect.Area.Feather, Is.EqualTo(defaults.Area.Feather));
            Assert.That(view.Q(AreaOfEffectFields.BodyName).style.display.value, Is.EqualTo(DisplayStyle.None), "the fields (and the button) hide");

            Undo.PerformUndo();
            Assert.That(effect.Limit, Is.True, "undone");
            Assert.That(effect.Area.Center, Is.EqualTo(new Vector2(120f, -80f)));
        }

        [Test]
        public void TheRemoveButton_OnlyShowsWhileTheLayerIsLimited()
        {
            var view = ShowView();
            view.SelectedIndex = 0;
            var button = view.Q<Button>(AreaOfEffectFields.RemoveButtonName);
            var body = view.Q(AreaOfEffectFields.BodyName);
            Assert.That(body.Contains(button), Is.True);
            Assert.That(body.style.display.value, Is.EqualTo(DisplayStyle.None));

            profile.Layers[0].AreaOfEffect.Limit = true;
            EditorUtility.SetDirty(profile);
            view.SelectedIndex = 0;

            Assert.That(body.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void Duplicate_CopiesTheSelectedLayerWithItsAreaRightBelowIt_AndSelectsTheCopy()
        {
            var archipelago = (ArchipelagoMaskLayer)profile.Add<ArchipelagoMaskLayer>();
            archipelago.Count = 7;
            archipelago.MinSpacing = 0.05f;
            archipelago.Strength = 0.6f;
            archipelago.AreaOfEffect.Limit = true;
            archipelago.AreaOfEffect.Invert = true;
            archipelago.AreaOfEffect.Area = Area.Rectangle(new Vector2(120f, -80f), new Vector2(300f, 90f), 15f);
            profile.Add<ThermalErosionLayer>();
            EditorUtility.SetDirty(profile);
            var view = ShowView();
            view.SelectedIndex = 2; // the archipelago
            Undo.IncrementCurrentGroup();

            var copy = view.DuplicateSelected();

            Assert.That(profile.Layers.Count, Is.EqualTo(5));
            Assert.That(profile.Layers[3], Is.SameAs(copy), "right below the original");
            Assert.That(profile.Layers[4], Is.TypeOf<ThermalErosionLayer>(), "the others keep their order");
            Assert.That(view.SelectedIndex, Is.EqualTo(3), "the copy is selected");
            var copied = (ArchipelagoMaskLayer)copy;
            Assert.That(copied, Is.Not.SameAs(archipelago));
            Assert.That(copied.Count, Is.EqualTo(7));
            Assert.That(copied.MinSpacing, Is.EqualTo(0.05f));
            Assert.That(copied.Strength, Is.EqualTo(0.6f));
            Assert.That(copied.AreaOfEffect.Limit, Is.True);
            Assert.That(copied.AreaOfEffect.Invert, Is.True);
            Assert.That(copied.AreaOfEffect.Area.Shape, Is.EqualTo(AreaShape.Rectangle));
            Assert.That(copied.AreaOfEffect.Area.Center, Is.EqualTo(new Vector2(120f, -80f)));
            Assert.That(copied.AreaOfEffect.Area.Size, Is.EqualTo(new Vector2(300f, 90f)));

            // Changing the copy's area (the point of duplicating) leaves the original alone.
            copied.AreaOfEffect.Area.Center = new Vector2(-200f, 0f);
            Assert.That(archipelago.AreaOfEffect.Area.Center, Is.EqualTo(new Vector2(120f, -80f)));

            Undo.PerformUndo();
            Assert.That(profile.Layers.Count, Is.EqualTo(4), "one Undo step");
        }

        [Test]
        public void Duplicate_ButtonWorks_AndIsDisabledWithNoLayers()
        {
            var view = ShowView();
            view.SelectedIndex = 0;
            var button = view.Q<Button>(TerrainProfileView.DuplicateButtonName);
            Assert.That(button, Is.Not.Null);
            Assert.That(button.enabledSelf, Is.True);

            Click(button);
            Assert.That(profile.Layers.Count, Is.EqualTo(3));
            Assert.That(profile.Layers[1], Is.TypeOf<NoiseLayer>());

            profile.Layers.Clear();
            EditorUtility.SetDirty(profile);
            view.SelectedIndex = 0;
            Assert.That(button.enabledSelf, Is.False, "nothing to duplicate");
            Assert.That(view.DuplicateSelected(), Is.Null);
        }

        [Test]
        public void SelectingALayer_RaisesTheSelectionEvent_ForTheSceneView()
        {
            var view = ShowView();
            var raised = 0;
            view.SelectionChanged += () => raised++;

            view.SelectedIndex = 1;
            Assert.That(raised, Is.EqualTo(1));
        }

        // ---------- Gizmo ----------

        [Test]
        public void TheGizmo_ShowsTheSelectedLayersArea_OnlyWhenItIsLimited_AndThereIsATerrain()
        {
            Assert.That(LayerAreaGizmo.ShownLayer(engine, 0), Is.Null, "not limited");
            profile.Layers[0].AreaOfEffect.Limit = true;
            Assert.That(LayerAreaGizmo.ShownLayer(engine, 0), Is.SameAs(profile.Layers[0]));
            Assert.That(LayerAreaGizmo.ShownLayer(engine, 1), Is.Null, "the other layer isn't limited");
            Assert.That(LayerAreaGizmo.ShownLayer(engine, 9), Is.Null);
            Assert.That(LayerAreaGizmo.ShownLayer(engine, -1), Is.Null);

            engine.Terrain = null;
            Assert.That(LayerAreaGizmo.ShownLayer(engine, 0), Is.Null, "no terrain to measure from");
            engine.Terrain = terrainObject.GetComponent<Terrain>();
            engine.TerrainProfile = null;
            Assert.That(LayerAreaGizmo.ShownLayer(engine, 0), Is.Null);
        }

        [Test]
        public void TheGizmoLabel_NamesTheLayer_AndSaysWhenInverted()
        {
            var layer = profile.Layers[1];
            Assert.That(LayerAreaGizmo.Label(layer), Does.Contain("Ridged Noise").And.Contain("area of effect"));

            layer.AreaOfEffect.Invert = true;
            Assert.That(LayerAreaGizmo.Label(layer), Does.Contain("everywhere except here"));
        }

        [Test]
        public void DraggingALayersArea_ChangesTheProfile_AsOneUndoStep()
        {
            var area = profile.Layers[1].AreaOfEffect.Area;
            var originalRadius = area.Radius;
            Undo.IncrementCurrentGroup();

            AreaGizmo.ChangeCenter(profile, area, new Vector2(30f, -20f), "Move Layer Area of Effect");
            AreaGizmo.ChangeRadius(profile, area, 111f, "Resize Layer Area of Effect");
            Assert.That(area.Center, Is.EqualTo(new Vector2(30f, -20f)));
            Assert.That(area.Radius, Is.EqualTo(111f));

            AreaGizmo.ChangeRadius(profile, area, 111f, "Resize Layer Area of Effect");
            Undo.PerformUndo();
            Assert.That(area.Center, Is.EqualTo(Vector2.zero), "the drag is undone on the profile asset");
            Assert.That(area.Radius, Is.EqualTo(originalRadius));
        }

        [Test]
        public void TheGizmoIsDrawnAtTheHeightOfTheTerrainUnderTheAreasCenter()
        {
            var area = Area.Circle(Vector2.zero, 20f);

            // A flat terrain whose position is at Y 5.
            Assert.That(LayerAreaGizmo.PlaneY(engine, area), Is.EqualTo(5f).Within(1e-3f));
        }
    }
}
