using System.Linq;
using FuahGames.LevelDesignerPro.Editor.Placement;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Tests
{
    public class PrefabPaletteEditorTests
    {
        // Hosts the Inspector in a panel, so UI Toolkit dispatches events.
        private sealed class PaletteHostWindow : EditorWindow
        {
        }

        private LevelDesignerEngine engine;
        private GameObject prefabA;
        private GameObject prefabB;
        private PrefabPalette palette;
        private UnityEditor.Editor inspector;
        private PaletteHostWindow window;

        [SetUp]
        public void SetUp()
        {
            prefabA = new GameObject("A");
            prefabB = new GameObject("B");
            palette = PrefabPalette.Create(prefabA, prefabB);

            engine = LevelDesignerEngine.Create();
            engine.Palette = palette;
            SessionState.EraseInt(LevelDesignerEngineEditor.SelectedSectionKey);
        }

        [TearDown]
        public void TearDown()
        {
            if (window != null)
                window.Close();
            if (inspector != null)
                Object.DestroyImmediate(inspector);
            Object.DestroyImmediate(engine.gameObject);
            Object.DestroyImmediate(prefabA);
            Object.DestroyImmediate(prefabB);
            Object.DestroyImmediate(palette);
        }

        private VisualElement ShowInspector(Object target)
        {
            inspector = UnityEditor.Editor.CreateEditor(target);
            var root = inspector.CreateInspectorGUI();
            window = EditorWindow.GetWindow<PaletteHostWindow>();
            window.rootVisualElement.Add(root);
            return root;
        }

        private static void Click(VisualElement element)
        {
            using (var evt = ClickEvent.GetPooled())
            {
                evt.target = element;
                element.SendEvent(evt);
            }
        }

        [Test]
        public void EngineInspector_ShowsTilePerEntry()
        {
            var root = ShowInspector(engine);

            Assert.That(root.Query(className: PrefabPaletteView.TileClass).ToList(), Has.Count.EqualTo(2));
        }

        [Test]
        public void ClickingTile_StoresSelectionOnEngine()
        {
            var root = ShowInspector(engine);

            Click(root.Query(className: PrefabPaletteView.TileClass).AtIndex(1));

            Assert.That(engine.SelectedEntryIndex, Is.EqualTo(1));
            Assert.That(engine.SelectedEntry.Prefab, Is.EqualTo(prefabB));
            var tiles = root.Query(className: PrefabPaletteView.TileClass).ToList();
            Assert.That(tiles[1].ClassListContains(LdpStyle.TileSelected), Is.True);
            Assert.That(tiles[0].ClassListContains(LdpStyle.TileSelected), Is.False);
        }

        [Test]
        public void AddEntry_SelectsItAndCanBeUndone()
        {
            var root = ShowInspector(engine);
            var view = root.Q<PrefabPaletteView>();
            Undo.IncrementCurrentGroup();

            view.AddEntry();
            Assert.That(palette.Entries, Has.Count.EqualTo(3));
            Assert.That(engine.SelectedEntryIndex, Is.EqualTo(2));

            Undo.PerformUndo();
            Assert.That(palette.Entries, Has.Count.EqualTo(2));
        }

        [Test]
        public void RemoveEntry_RemovesSelectedAndCanBeUndone()
        {
            var root = ShowInspector(engine);
            var view = root.Q<PrefabPaletteView>();
            view.SelectedIndex = 0;
            Undo.IncrementCurrentGroup();

            view.RemoveSelectedEntry();
            Assert.That(palette.Entries, Has.Count.EqualTo(1));
            Assert.That(palette.Entries[0].Prefab, Is.EqualTo(prefabB));

            Undo.PerformUndo();
            Assert.That(palette.Entries, Has.Count.EqualTo(2));
            Assert.That(palette.Entries[0].Prefab, Is.EqualTo(prefabA));
        }

        [Test]
        public void TheSection_ReadsHowToPlace_ThenDefaultRules_ThenThePaletteAndItsEntry()
        {
            var root = ShowInspector(engine);
            var section = root.Q(LevelDesignerEngineEditor.PrefabGenerationSectionName);
            var view = root.Q<PrefabPaletteView>();
            var order = new[]
            {
                section.IndexOf(root.Q(LevelDesignerEngineEditor.HowToPlaceCardName)),
                section.IndexOf(root.Q(LevelDesignerEngineEditor.GenerationSettingsCardName)),
                section.IndexOf(root.Q(LevelDesignerEngineEditor.PrefabsCardName)),
            };

            Assert.That(order, Is.Ordered);
            Assert.That(order[0], Is.GreaterThanOrEqualTo(0));
            var prefabs = root.Q(LevelDesignerEngineEditor.PrefabsCardName);
            Assert.That(prefabs.Q(LevelDesignerEngineEditor.PaletteFieldName), Is.Not.Null);
            Assert.That(view.parent, Is.EqualTo(prefabs));
            Assert.That(view.ClassListContains(LdpStyle.Flat), Is.True);
            Assert.That(section.Query<Label>(className: LdpStyle.CardHeading).ToList().Count, Is.EqualTo(3), "one per card");
            Assert.That(root.Q<Label>(LevelDesignerEngineEditor.GenerationSettingsTitleName).text, Is.EqualTo(LevelDesignerEngineEditor.GenerationSettingsLabel));
            Assert.That(root.Q<Label>(PrefabPaletteView.DetailsTitleName).text, Does.Contain(prefabA.name));
            Assert.That(root.Q(PrefabPaletteView.DetailsName).parent, Is.EqualTo(view));
        }

        [Test]
        public void AnOverrideThatIsOff_ShowsTheEnginesValue()
        {
            engine.PrefabGeneration.MinHeight = 10f;
            engine.PrefabGeneration.MaxHeight = 100f;
            var root = ShowInspector(engine);
            var label = root.Q<Label>(PrefabPaletteView.HeightDefaultName);

            Assert.That(label.text, Is.EqualTo("default: 10 to 100"));
            Assert.That(root.Q<Label>(PrefabPaletteView.NoiseDefaultName).text, Is.EqualTo("default: off"));

            palette.Entries[0].OverrideHeight = true;
            var again = ShowInspector(engine).Q<Label>(PrefabPaletteView.HeightDefaultName);
            Assert.That(again.style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void OverrideGroupHeaders_CountTheActiveOverrides()
        {
            palette.Entries[0].OverrideHeight = true;
            palette.Entries[0].OverrideSlope = true;
            palette.Entries[0].Alignment = EntryAlignment.KeepUpright;
            var root = ShowInspector(engine);

            Assert.That(root.Q<Foldout>(PrefabPaletteView.SurfaceFiltersGroupName).text, Is.EqualTo("Surface Filters (2 active)"));
            Assert.That(root.Q<Foldout>(PrefabPaletteView.OrientationGroupName).text, Is.EqualTo("Orientation (1 active)"));
            Assert.That(root.Q<Foldout>(PrefabPaletteView.NoiseGroupName).text, Is.EqualTo("Noise"));
        }

        [Test]
        public void ThePaletteAssetsOwnInspector_ShowsNoEngineDefaults()
        {
            var view = new PrefabPaletteView();
            view.SetPalette(palette);

            Assert.That(view.Q<Label>(PrefabPaletteView.HeightDefaultName).style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void OverrideToggles_ShowTheirRangesDirectly()
        {
            var root = ShowInspector(engine);
            var view = root.Q<PrefabPaletteView>();
            var rotationRange = root.Q(PrefabPaletteView.RotationRangeName);
            var scaleRange = root.Q(PrefabPaletteView.ScaleRangeName);

            Assert.That(rotationRange.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(scaleRange.style.display.value, Is.EqualTo(DisplayStyle.None));

            palette.Entries[0].OverrideRotation = true;
            view.SelectedIndex = 0;

            Assert.That(rotationRange.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(scaleRange.style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void SlopeAndHeightOverrides_ShowTheirRangesDirectly()
        {
            var root = ShowInspector(engine);
            var view = root.Q<PrefabPaletteView>();
            var slopeRange = root.Q(PrefabPaletteView.SlopeRangeName);
            var heightRange = root.Q(PrefabPaletteView.HeightRangeName);

            Assert.That(slopeRange.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(heightRange.style.display.value, Is.EqualTo(DisplayStyle.None));

            palette.Entries[0].OverrideSlope = true;
            palette.Entries[0].OverrideHeight = true;
            view.SelectedIndex = 0;

            Assert.That(slopeRange.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(heightRange.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void LimitCount_ShowsMinAndMaxDirectly()
        {
            var root = ShowInspector(engine);
            var view = root.Q<PrefabPaletteView>();
            var countRange = root.Q(PrefabPaletteView.CountRangeName);

            Assert.That(countRange.style.display.value, Is.EqualTo(DisplayStyle.None));

            palette.Entries[0].LimitCount = true;
            view.SelectedIndex = 0;

            Assert.That(countRange.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void TiltOverride_ShowsItsFieldsDirectly_AndHidesForKeepUpright()
        {
            var root = ShowInspector(engine);
            var view = root.Q<PrefabPaletteView>();
            var section = root.Q(PrefabPaletteView.TiltOverrideName);
            var range = root.Q(PrefabPaletteView.TiltRangeName);
            var fade = root.Q(PrefabPaletteView.TiltFadeName);

            Assert.That(section.style.display.value, Is.EqualTo(DisplayStyle.Flex), "entries that follow the engine can override the limit");
            Assert.That(range.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(fade.style.display.value, Is.EqualTo(DisplayStyle.None));

            palette.Entries[0].OverrideTilt = true;
            view.SelectedIndex = 0;
            Assert.That(range.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(range.Query<UnityEditor.UIElements.PropertyField>().ToList().Select(f => f.label).ToArray(),
                Is.EqualTo(new[] { "Max Tilt", "On Steeper Ground", "Fade Until" }));
            Assert.That(fade.style.display.value, Is.EqualTo(DisplayStyle.None));

            palette.Entries[0].TiltFallback = TiltFallback.FadeToUpright;
            view.SelectedIndex = 0;
            Assert.That(fade.style.display.value, Is.EqualTo(DisplayStyle.Flex));

            palette.Entries[0].Alignment = EntryAlignment.KeepUpright;
            view.SelectedIndex = 0;
            Assert.That(section.style.display.value, Is.EqualTo(DisplayStyle.None), "a Keep Upright entry has no tilt limit to set");
        }

        [Test]
        public void SinkOverride_ShowsItsDepth_AndTheEnginesWhenOff()
        {
            engine.PrefabGeneration.Sink = 0.75f;
            var root = ShowInspector(engine);
            var view = root.Q<PrefabPaletteView>();
            var range = root.Q(PrefabPaletteView.SinkRangeName);
            var inherited = root.Q<Label>(PrefabPaletteView.SinkDefaultName);

            Assert.That(range.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(inherited.text, Is.EqualTo("default: 0.75"));

            palette.Entries[0].OverrideSink = true;
            view.SelectedIndex = 0;

            Assert.That(range.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(inherited.style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void NoiseOverride_ShowsItsSettingsDirectly()
        {
            var root = ShowInspector(engine);
            var view = root.Q<PrefabPaletteView>();
            var noiseRange = root.Q(PrefabPaletteView.NoiseRangeName);

            Assert.That(noiseRange.style.display.value, Is.EqualTo(DisplayStyle.None));

            palette.Entries[0].OverrideNoise = true;
            view.SelectedIndex = 0;

            Assert.That(noiseRange.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void PaletteAssetInspector_ShowsPaletteView()
        {
            var root = ShowInspector(palette);

            Assert.That(root, Is.InstanceOf<PrefabPaletteView>());
            Assert.That(root.Query(className: PrefabPaletteView.TileClass).ToList(), Has.Count.EqualTo(2));
        }
    }
}
