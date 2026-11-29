using FuahGames.LevelDesignerPro.Areas;
using FuahGames.LevelDesignerPro.Editor.Areas;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Tests
{
    public class BlockedAreasEditorTests
    {
        // Hosts the Inspector in a panel, so UI Toolkit dispatches events.
        private sealed class AreasHostWindow : EditorWindow
        {
        }

        private LevelDesignerEngine engine;
        private TerrainData data;
        private GameObject terrainObject;
        private UnityEditor.Editor inspector;
        private AreasHostWindow window;

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            data = new TerrainData { heightmapResolution = 33, size = new Vector3(200f, 50f, 200f) };
            terrainObject = new GameObject("Terrain");
            terrainObject.transform.position = new Vector3(10f, 5f, 20f);
            var terrain = terrainObject.AddComponent<Terrain>();
            terrain.terrainData = data;
            engine.Terrain = terrain;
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
        }

        private BlockedAreasView ShowView()
        {
            var view = new BlockedAreasView(new SerializedObject(engine));
            inspector = null;
            window = EditorWindow.GetWindow<AreasHostWindow>();
            window.rootVisualElement.Add(view);
            return view;
        }

        [Test]
        public void ViewAddsRemovesAndMovesAreas_AsUndoSteps()
        {
            var view = ShowView();
            Assert.That(engine.BlockedAreas.Count, Is.EqualTo(0));
            Assert.That(view.Query(className: BlockedAreasView.RowClass).ToList().Count, Is.EqualTo(0));

            Undo.IncrementCurrentGroup();
            view.AddArea();
            view.AddArea();

            Assert.That(engine.BlockedAreas.Count, Is.EqualTo(2));
            Assert.That(engine.BlockedAreas[1].Name, Is.EqualTo("Blocked Area 2"));
            Assert.That(engine.BlockedAreas[1].Area.Center, Is.EqualTo(Vector2.zero), "a new area starts at the center of the terrain");
            Assert.That(engine.BlockedAreas[1].Area.Radius, Is.EqualTo(50f));
            Assert.That(view.SelectedIndex, Is.EqualTo(1));
            Assert.That(view.Query(className: BlockedAreasView.RowClass).ToList().Count, Is.EqualTo(2));

            view.MoveSelected(-1);
            Assert.That(engine.BlockedAreas[0].Name, Is.EqualTo("Blocked Area 2"));
            Assert.That(view.SelectedIndex, Is.EqualTo(0));

            Undo.IncrementCurrentGroup();
            view.RemoveSelected();
            Assert.That(engine.BlockedAreas.Count, Is.EqualTo(1));
            Assert.That(engine.BlockedAreas[0].Name, Is.EqualTo("Blocked Area 1"));

            Undo.PerformUndo();
            Assert.That(engine.BlockedAreas.Count, Is.EqualTo(2), "removing is one Undo step");
        }

        [Test]
        public void ANewAreaIsFreshEvenAfterEditingTheLastOne()
        {
            var view = ShowView();
            view.AddArea();
            var first = engine.BlockedAreas[0];
            first.Area.Shape = AreaShape.Rectangle;
            first.Area.Center = new Vector2(30f, 40f);
            first.Height = 0.7f;
            EditorUtility.SetDirty(engine);

            view.AddArea();

            var added = engine.BlockedAreas[1];
            Assert.That(added.Area.Shape, Is.EqualTo(AreaShape.Circle));
            Assert.That(added.Area.Center, Is.EqualTo(Vector2.zero));
            Assert.That(added.Height, Is.EqualTo(0f));
        }

        [Test]
        public void TheFields_ShowTheRadiusForACircle_AndTheSizeForARectangle()
        {
            var view = ShowView();
            view.AddArea();
            var radius = view.Q(BlockedAreasView.RadiusFieldName);
            var size = view.Q(BlockedAreasView.SizeFieldName);
            Assert.That(radius.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(size.style.display.value, Is.EqualTo(DisplayStyle.None));

            var serialized = new SerializedObject(engine);
            serialized.FindProperty("blockedAreas").GetArrayElementAtIndex(0).FindPropertyRelative("area").FindPropertyRelative("shape").enumValueIndex = (int)AreaShape.Rectangle;
            serialized.ApplyModifiedProperties();
            view.SelectedIndex = 0; // rebuilds

            Assert.That(radius.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(size.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void TheHeightIsShownInMeters_OnceTheTerrainIsKnown()
        {
            var view = ShowView();
            view.AddArea();
            engine.BlockedAreas[0].Height = 0.2f;
            view.SelectedIndex = 0;
            var label = view.Q<Label>(BlockedAreasView.HeightMetersName);
            Assert.That(label.style.display.value, Is.EqualTo(DisplayStyle.None), "no terrain height known yet");

            view.SetTerrainHeight(50f);

            Assert.That(label.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(label.text, Does.Contain("10"));
        }

        [Test]
        public void TheEngineInspector_HasTheSectionWithItsView()
        {
            inspector = UnityEditor.Editor.CreateEditor(engine);
            var root = inspector.CreateInspectorGUI();
            window = EditorWindow.GetWindow<AreasHostWindow>();
            window.rootVisualElement.Add(root);

            var section = root.Q(LevelDesignerEngineEditor.BlockedAreasSectionName);
            Assert.That(section, Is.Not.Null);
            Assert.That(section.Q(BlockedAreasView.AddButtonName), Is.Not.Null);
        }

        [Test]
        public void TheSwitches_AreShown_AndHeightHidesWhenFlattenIsOff()
        {
            var view = ShowView();
            view.AddArea();
            Assert.That(view.Q(BlockedAreasView.FlattenFieldName), Is.Not.Null);
            Assert.That(view.Q(BlockedAreasView.IslandsFieldName), Is.Not.Null);
            Assert.That(view.Q(BlockedAreasView.RiversFieldName), Is.Not.Null);
            Assert.That(view.Q(BlockedAreasView.PlacementFieldName), Is.Not.Null);
            var heightOptions = view.Q(BlockedAreasView.HeightOptionsName);
            Assert.That(heightOptions.style.display.value, Is.EqualTo(DisplayStyle.Flex));

            engine.BlockedAreas[0].FlattensTerrain = false;
            EditorUtility.SetDirty(engine);
            view.SelectedIndex = 0; // rebuilds

            Assert.That(heightOptions.style.display.value, Is.EqualTo(DisplayStyle.None), "Height only matters when the terrain is flattened");
        }

        [Test]
        public void ANewAreaHasEveryEffectOn_EvenAfterTurningThemOffOnTheLastOne()
        {
            var view = ShowView();
            view.AddArea();
            var first = engine.BlockedAreas[0];
            first.FlattensTerrain = first.BlocksIslands = first.BlocksRivers = first.BlocksPlacement = false;
            EditorUtility.SetDirty(engine);

            view.AddArea();

            var added = engine.BlockedAreas[1];
            Assert.That(added.FlattensTerrain && added.BlocksIslands && added.BlocksRivers && added.BlocksPlacement, Is.True);
        }

        [Test]
        public void Gizmo_AnAreaThatDoesNotFlatten_IsDrawnAtTheTerrainHeight()
        {
            var blocked = new BlockedArea("a", Area.Circle(Vector2.zero, 30f), 0.9f) { FlattensTerrain = false };

            Assert.That(AreaGizmo.PlaneY(engine, blocked), Is.EqualTo(5f).Within(1e-3f), "the flat test terrain sits at the position's Y, not at the area's Height");
        }

        [Test]
        public void Rows_ShowNameShapeSizeAndHeight_AndMarksOnlyForAPartialArea()
        {
            var view = ShowView();
            view.AddArea();
            view.AddArea();
            var harbor = engine.BlockedAreas[1];
            harbor.Name = "Harbor";
            harbor.Area.Shape = AreaShape.Rectangle;
            harbor.Area.Size = new Vector2(100f, 60f);
            harbor.FlattensTerrain = harbor.BlocksIslands = harbor.BlocksRivers = false;
            EditorUtility.SetDirty(engine);
            view.SetTerrainHeight(50f);
            var rows = view.Query(className: BlockedAreasView.RowClass).ToList();

            Assert.That(rows[0].Q<Label>(BlockedAreasView.RowNameName).text, Is.EqualTo("1  Blocked Area 1 (Circle)"));
            Assert.That(rows[0].Q<Label>(BlockedAreasView.RowSummaryName).text, Is.EqualTo("r 50 m, flat 0 m"));
            Assert.That(rows[0].Query(className: BlockedAreasView.RowMarkClass).ToList(), Is.Empty);
            Assert.That(rows[1].Q<Label>(BlockedAreasView.RowNameName).text, Is.EqualTo("2  Harbor (Rectangle)"));
            Assert.That(rows[1].Q<Label>(BlockedAreasView.RowSummaryName).text, Is.EqualTo("100x60 m"));
            var marks = rows[1].Query<Label>(className: BlockedAreasView.RowMarkClass).ToList();
            Assert.That(marks.Count, Is.EqualTo(1));
            Assert.That(marks[0].text, Is.EqualTo("prefabs"));
            Assert.That(view.Q<Label>(BlockedAreasView.DetailsTitleName).text, Is.EqualTo("Selected Area: Harbor (Rectangle)") .Or.EqualTo("Selected Area: Blocked Area 1 (Circle)"));
        }

        [Test]
        public void Fields_AreGrouped_AndTheAboutTextStartsClosed()
        {
            SessionState.EraseBool(BlockedAreasView.AboutOpenKey);
            var view = ShowView();
            view.AddArea();

            Assert.That(view.Q<Foldout>(BlockedAreasView.AboutName).value, Is.False);
            Assert.That(view.Query<HelpBox>().ToList(), Is.Empty);
            Assert.That(view.Q(BlockedAreasView.ShapeGroupName).Q(BlockedAreasView.RadiusFieldName), Is.Not.Null);
            Assert.That(view.Q(BlockedAreasView.AffectsGroupName).Q(BlockedAreasView.PlacementFieldName), Is.Not.Null);
        }

        [Test]
        public void Duplicate_CopiesTheAreaBelow_AsOneUndoStep()
        {
            var view = ShowView();
            view.AddArea();
            var first = engine.BlockedAreas[0];
            first.Name = "Harbor";
            first.Enabled = false;
            first.Area.Radius = 33f;
            EditorUtility.SetDirty(engine);
            Undo.IncrementCurrentGroup();

            view.DuplicateSelected();

            Assert.That(engine.BlockedAreas.Count, Is.EqualTo(2));
            Assert.That(view.SelectedIndex, Is.EqualTo(1));
            var copy = engine.BlockedAreas[1];
            Assert.That(copy.Name, Is.EqualTo("Harbor"));
            Assert.That(copy.Enabled, Is.False);
            Assert.That(copy.Area.Radius, Is.EqualTo(33f));
            Assert.That(copy.Area, Is.Not.SameAs(engine.BlockedAreas[0].Area));

            Undo.PerformUndo();
            Assert.That(engine.BlockedAreas.Count, Is.EqualTo(1));
        }

        [Test]
        public void ANewAreaIsEnabled_EvenAfterADisabledOne()
        {
            var view = ShowView();
            view.AddArea();
            engine.BlockedAreas[0].Enabled = false;
            EditorUtility.SetDirty(engine);

            view.AddArea();

            Assert.That(engine.BlockedAreas[1].Enabled, Is.True);
        }

        [Test]
        public void FrameButton_NeedsATerrain_AndTheBoundsCoverTheAreaAndItsFeather()
        {
            var view = ShowView();
            view.AddArea();
            var frame = view.Q<Button>(BlockedAreasView.FrameButtonName);
            Assert.That(frame.enabledSelf, Is.False);
            view.SetTerrainHeight(50f);
            Assert.That(frame.enabledSelf, Is.True);

            Assert.That(AreaGizmo.TryGetBounds(engine, engine.BlockedAreas[0], out var bounds), Is.True);
            // The terrain's center is at (110, 5, 120); radius 50 plus feather 20.
            Assert.That(bounds.center, Is.EqualTo(new Vector3(110f, 5f, 120f)));
            Assert.That(bounds.size.x, Is.EqualTo(140f));
            engine.Terrain = null;
            Assert.That(AreaGizmo.TryGetBounds(engine, engine.BlockedAreas[0], out _), Is.False);
        }

        // ---------- Gizmo maths ----------

        [Test]
        public void Gizmo_OriginIsTheCenterOfTheTerrain_AndAreasConvertBothWays()
        {
            Assert.That(AreaGizmo.TryGetOrigin(engine, out var origin, out var size), Is.True);
            Assert.That(origin, Is.EqualTo(new Vector3(110f, 30f, 120f)));
            Assert.That(size, Is.EqualTo(new Vector3(200f, 50f, 200f)));

            var world = AreaGizmo.ToWorld(origin, 7f, new Vector2(15f, -25f));
            Assert.That(world, Is.EqualTo(new Vector3(125f, 7f, 95f)));
            Assert.That(AreaGizmo.ToOffset(origin, world), Is.EqualTo(new Vector2(15f, -25f)));

            engine.Terrain = null;
            Assert.That(AreaGizmo.TryGetOrigin(engine, out _, out _), Is.False);
        }

        [Test]
        public void Gizmo_IsDrawnAtTheHeightTheGroundIsFlattenedTo_WithRectangleCorners()
        {
            var blocked = new BlockedArea("a", Area.Rectangle(new Vector2(10f, 0f), new Vector2(40f, 20f), 5f), 0.4f);
            AreaGizmo.TryGetOrigin(engine, out var origin, out _);

            Assert.That(AreaGizmo.PlaneY(engine, blocked), Is.EqualTo(5f + 0.4f * 50f));

            var corners = AreaGizmo.Corners(origin, 1f, blocked.Area);
            Assert.That(corners.Length, Is.EqualTo(4));
            Assert.That(corners[0], Is.EqualTo(new Vector3(110f + 10f - 20f, 1f, 120f - 10f)));
            Assert.That(corners[2], Is.EqualTo(new Vector3(110f + 10f + 20f, 1f, 120f + 10f)));
            Assert.That(AreaGizmo.Corners(origin, 1f, blocked.Area, 5f)[0], Is.EqualTo(new Vector3(110f + 10f - 25f, 1f, 120f - 15f)), "grown by the feather");
        }

        [Test]
        public void Gizmo_DraggingChangesTheArea_AsOneUndoStep_AndSkipsNoChange()
        {
            engine.BlockedAreas.Add(new BlockedArea("a", Area.Circle(Vector2.zero, 50f, 10f)));
            Undo.IncrementCurrentGroup();

            AreaGizmo.SetCenter(engine, 0, new Vector2(12f, -7f));
            AreaGizmo.SetRadius(engine, 0, 80f);
            Assert.That(engine.BlockedAreas[0].Area.Center, Is.EqualTo(new Vector2(12f, -7f)));
            Assert.That(engine.BlockedAreas[0].Area.Radius, Is.EqualTo(80f));

            AreaGizmo.SetRadius(engine, 0, -5f);
            Assert.That(engine.BlockedAreas[0].Area.Radius, Is.EqualTo(0f), "clamped");

            AreaGizmo.SetSize(engine, 0, new Vector2(300f, 120f));
            Assert.That(engine.BlockedAreas[0].Area.Size, Is.EqualTo(new Vector2(300f, 120f)));

            Undo.PerformUndo();
            Assert.That(engine.BlockedAreas[0].Area.Center, Is.EqualTo(Vector2.zero), "the drag is undone");
            Assert.That(engine.BlockedAreas[0].Area.Radius, Is.EqualTo(50f));
        }
    }
}
