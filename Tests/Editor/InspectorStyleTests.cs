using System.IO;
using System.Linq;
using FuahGames.LevelDesignerPro.Areas;
using FuahGames.LevelDesignerPro.Editor.Areas;
using FuahGames.LevelDesignerPro.Editor.Placement;
using FuahGames.LevelDesignerPro.Editor.Terrains;
using FuahGames.LevelDesignerPro.Placement;
using FuahGames.LevelDesignerPro.Terrains;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor.Tests
{
    /// <summary>The shared look of the Inspectors: stylesheet, title bar, Generation strip, groups, cards and primary buttons.</summary>
    public class InspectorStyleTests
    {
        // Hosts the Inspector in a panel, so UI Toolkit dispatches events.
        private sealed class StyleHostWindow : EditorWindow
        {
        }

        private LevelDesignerEngine engine;
        private UnityEditor.Editor inspector;
        private StyleHostWindow window;
        private TerrainProfile profile;

        private static readonly string[] GroupNames =
        {
            LevelDesignerEngineEditor.OrientationGroupName,
            LevelDesignerEngineEditor.SurfaceFiltersGroupName,
            LevelDesignerEngineEditor.NoiseGroupName,
        };

        [SetUp]
        public void SetUp()
        {
            engine = LevelDesignerEngine.Create();
            SessionState.EraseInt(LevelDesignerEngineEditor.SelectedSectionKey);
            foreach (var name in GroupNames)
                SessionState.EraseBool(LdpStyle.GroupKey(name));
        }

        [TearDown]
        public void TearDown()
        {
            if (window != null)
                window.Close();
            if (inspector != null)
                Object.DestroyImmediate(inspector);
            Object.DestroyImmediate(engine.gameObject);
            if (profile != null)
                Object.DestroyImmediate(profile);
            foreach (var name in GroupNames)
                SessionState.EraseBool(LdpStyle.GroupKey(name));
        }

        private VisualElement ShowEngineInspector()
        {
            inspector = UnityEditor.Editor.CreateEditor(engine);
            var root = inspector.CreateInspectorGUI();
            window = EditorWindow.GetWindow<StyleHostWindow>();
            window.rootVisualElement.Add(root);
            return root;
        }

        // ---------- The stylesheet ----------

        [Test]
        public void TheStylesheetExists_AndIsAttachedToTheEngineInspector()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(LdpStyle.SheetPath);
            Assert.That(sheet, Is.Not.Null, "LevelDesignerPro.uss is imported");

            var root = ShowEngineInspector();

            Assert.That(root.ClassListContains(LdpStyle.Root), Is.True);
            Assert.That(root.styleSheets.Contains(sheet), Is.True);
        }

        [Test]
        public void Apply_AttachesTheSheetOnce()
        {
            var element = new VisualElement();
            LdpStyle.Apply(element);
            LdpStyle.Apply(element);

            Assert.That(element.styleSheets.count, Is.EqualTo(1));
        }

        [Test]
        public void EveryClassTheViewsUseIsDefinedInTheSheet()
        {
            var text = File.ReadAllText(Path.Combine(EngineBanner.PackageFolder(), "Editor/Styles/LevelDesignerPro.uss"));
            foreach (var cssClass in new[]
                     {
                         LdpStyle.Card, LdpStyle.CardTitle, LdpStyle.Row, LdpStyle.RowSelected, LdpStyle.Group, LdpStyle.SectionTitle,
                         LdpStyle.Toolbar, LdpStyle.PrimaryButton, LdpStyle.Help, "ldp-banner", "ldp-banner__title", "ldp-banner__link",
                     })
                Assert.That(text, Does.Contain("." + cssClass), $".{cssClass} is styled");
        }

        // ---------- The title bar ----------

        [Test]
        public void TheEngineInspector_StartsWithTheTitleBar()
        {
            var root = ShowEngineInspector();

            var banner = root.Q<EngineBanner>();
            Assert.That(banner, Is.Not.Null);
            Assert.That(root[0], Is.SameAs(banner), "it is the first thing in the Inspector");
            Assert.That(banner.Q<Label>(EngineBanner.TitleName).text, Is.EqualTo("FUAH Games Level Designer PRO"));
            Assert.That(banner.Q<Button>(EngineBanner.DocsButtonName), Is.Not.Null);
            Assert.That(banner.Q<Button>(EngineBanner.ChangelogButtonName), Is.Not.Null);
        }

        [Test]
        public void TheTitleBar_ShowsThePackagesVersion()
        {
            var packageJson = File.ReadAllText(Path.Combine(EngineBanner.PackageFolder(), "package.json"));
            var expected = JsonUtility.FromJson<PackageVersion>(packageJson).version;

            var banner = new EngineBanner();

            Assert.That(EngineBanner.Version(), Is.EqualTo(expected));
            Assert.That(banner.Q<Label>(EngineBanner.VersionName).text, Is.EqualTo("v" + expected));
        }

        [System.Serializable]
        private sealed class PackageVersion
        {
            public string version;
        }

        [Test]
        public void TheDocsAndChangelogLinks_PointAtFilesThatShipInThePackage()
        {
            var folder = EngineBanner.PackageFolder();

            Assert.That(folder, Is.Not.Null);
            Assert.That(File.Exists(Path.Combine(folder, EngineBanner.DocsPath)), Is.True);
            Assert.That(File.Exists(Path.Combine(folder, EngineBanner.ChangelogPath)), Is.True);
        }

        // ---------- The Generation card ----------

        [Test]
        public void TheSettingsSection_HoldsASeedCardAndAPerformanceCard()
        {
            var root = ShowEngineInspector();
            var section = root.Q(LevelDesignerEngineEditor.SettingsSectionName);

            var seed = section.Q(LevelDesignerEngineEditor.SeedCardName);
            Assert.That(seed.ClassListContains(LdpStyle.Card), Is.True);
            Assert.That(seed.Q<Label>().text, Is.EqualTo("Seed"));
            Assert.That(seed.Q(LevelDesignerEngineEditor.SeedFieldName), Is.Not.Null);
            Assert.That(seed.Q(LevelDesignerEngineEditor.FixedSeedToggleName), Is.Not.Null);
            Assert.That(seed.Q(LevelDesignerEngineEditor.NewSeedButtonName), Is.Not.Null);
            Assert.That(seed.Q(LevelDesignerEngineEditor.CopySeedButtonName), Is.Not.Null);

            var performance = section.Q(LevelDesignerEngineEditor.PerformanceCardName);
            Assert.That(performance.ClassListContains(LdpStyle.Card), Is.True);
            Assert.That(performance.Q(LevelDesignerEngineEditor.ExecutionFieldName), Is.Not.Null);
        }

        // ---------- Groups ----------

        [Test]
        public void TheDefaultRulesAreInThreeGroups_ClosedAtFirst()
        {
            var root = ShowEngineInspector();

            var groups = GroupNames.Select(name => root.Q<Foldout>(name)).ToList();
            Assert.That(groups.All(g => g != null && g.ClassListContains(LdpStyle.Group)), Is.True);
            Assert.That(groups.Select(g => g.text), Is.EqualTo(new[] { "Orientation", "Surface Filters", "Noise" }));
            Assert.That(groups.Select(g => g.value), Is.EqualTo(new[] { false, false, false }));
        }

        [Test]
        public void EveryPrefabOptionStillExists_InsideItsGroup()
        {
            var root = ShowEngineInspector();
            var fields = root.Q(LevelDesignerEngineEditor.PrefabGenerationSectionName).Query<UnityEditor.UIElements.PropertyField>().ToList();

            // How to Place: Mode, Pick, Radius, Density, Distribution, Min Distance (6).
            // Orientation: Align, Max Tilt, On Steeper Ground, Fade Until, Min/Max Rotation, Min/Max Scale (8).
            // Surface Filters: Ignore Placed Objects, Surface Layers, Min/Max Slope, Min/Max Height (6).
            // Noise: Noise, Noise Scale, Coverage (3). The same 23 options as before, outside the palette view.
            int Fields(string name) => root.Q(name).Query<UnityEditor.UIElements.PropertyField>().ToList().Count;
            Assert.That(Fields(LevelDesignerEngineEditor.HowToPlaceCardName), Is.EqualTo(6));
            Assert.That(Fields(LevelDesignerEngineEditor.OrientationGroupName), Is.EqualTo(8));
            Assert.That(Fields(LevelDesignerEngineEditor.SurfaceFiltersGroupName), Is.EqualTo(6));
            Assert.That(Fields(LevelDesignerEngineEditor.NoiseGroupName), Is.EqualTo(3));
            var inPalette = root.Q<PrefabPaletteView>().Query<UnityEditor.UIElements.PropertyField>().ToList().Count;
            Assert.That(fields.Count - inPalette, Is.EqualTo(23));
        }

        [Test]
        public void AGroupsOpenState_IsRememberedByTheNextInspector()
        {
            var root = ShowEngineInspector();
            var orientation = root.Q<Foldout>(LevelDesignerEngineEditor.OrientationGroupName);
            var noise = root.Q<Foldout>(LevelDesignerEngineEditor.NoiseGroupName);
            noise.value = true;

            orientation.value = true;
            noise.value = false;

            Assert.That(SessionState.GetBool(LdpStyle.GroupKey(LevelDesignerEngineEditor.OrientationGroupName), false), Is.True);
            Assert.That(SessionState.GetBool(LdpStyle.GroupKey(LevelDesignerEngineEditor.NoiseGroupName), true), Is.False);

            window.Close();
            Object.DestroyImmediate(inspector);
            var again = ShowEngineInspector();
            Assert.That(again.Q<Foldout>(LevelDesignerEngineEditor.OrientationGroupName).value, Is.True, "still open");
            Assert.That(again.Q<Foldout>(LevelDesignerEngineEditor.NoiseGroupName).value, Is.False, "still closed");
        }

        // ---------- Buttons and the section title ----------

        [Test]
        public void TheMainActionOfEachSection_IsAnAccentButton()
        {
            var root = ShowEngineInspector();

            var primary = root.Query<Button>(className: LdpStyle.PrimaryButton).ToList();
            Assert.That(primary.Count, Is.EqualTo(3));
            Assert.That(primary.Any(b => b.name == LevelDesignerEngineEditor.GenerateTerrainButtonName), Is.True);
            Assert.That(primary.Any(b => b.name == LevelDesignerEngineEditor.PaintTexturesButtonName), Is.True);
            Assert.That(root.Q(LevelDesignerEngineEditor.PrefabGenerationSectionName).Q<Button>(className: LdpStyle.PrimaryButton), Is.Not.Null, "Place in Scene");
        }

        [Test]
        public void TheSectionTitleAndToolbar_UseTheSharedClasses()
        {
            var root = ShowEngineInspector();

            Assert.That(root.Q(LevelDesignerEngineEditor.SectionTitleName).ClassListContains(LdpStyle.SectionTitle), Is.True);
            Assert.That(root.Q(LevelDesignerEngineEditor.ToolbarName).ClassListContains(LdpStyle.Toolbar), Is.True);
        }

        // ---------- Cards and rows shared by the four list views ----------

        [Test]
        public void TheDetailsBoxOfEveryListView_IsTheSharedCard()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<NoiseLayer>();
            var terrainView = new TerrainProfileView();
            terrainView.SetProfile(profile);
            var textureProfile = ScriptableObject.CreateInstance<TextureProfile>();
            textureProfile.Add(null);
            var textureView = new TextureProfileView();
            textureView.SetProfile(textureProfile);
            engine.BlockedAreas.Add(new BlockedArea());
            var areasView = new BlockedAreasView(new SerializedObject(engine));
            var paletteView = new PrefabPaletteView();

            try
            {
                foreach (var (view, name) in new (VisualElement, string)[]
                         {
                             (terrainView, TerrainProfileView.DetailsName),
                             (textureView, TextureProfileView.DetailsName),
                             (areasView, BlockedAreasView.DetailsName),
                             (paletteView, PrefabPaletteView.DetailsName),
                         })
                {
                    var details = view.Q(name);
                    Assert.That(details.ClassListContains(LdpStyle.Card), Is.True, name);
                    Assert.That(view.styleSheets.count, Is.EqualTo(1), $"{name}: the view brings the sheet, so it looks right as an asset Inspector too");
                }

                Assert.That(terrainView.Q(TerrainProfileView.DetailsTitleName).ClassListContains(LdpStyle.CardTitle), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(textureProfile);
            }
        }

        [Test]
        public void ListRows_UseTheSharedRowClass_AndOnlyTheSelectedOneIsHighlighted()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<NoiseLayer>();
            profile.Add<RidgedNoiseLayer>();
            var view = new TerrainProfileView();
            view.SetProfile(profile);
            view.SelectedIndex = 1;

            var rows = view.Query(className: TerrainProfileView.LayerRowClass).ToList();

            Assert.That(rows.Count, Is.EqualTo(2));
            Assert.That(rows.All(r => r.ClassListContains(LdpStyle.Row)), Is.True);
            Assert.That(rows.Select(r => r.ClassListContains(LdpStyle.RowSelected)), Is.EqualTo(new[] { false, true }));

            view.SelectedIndex = 0;
            rows = view.Query(className: TerrainProfileView.LayerRowClass).ToList();
            Assert.That(rows.Select(r => r.ClassListContains(LdpStyle.RowSelected)), Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void TheAreaOfEffectFoldout_IsAGroup()
        {
            profile = ScriptableObject.CreateInstance<TerrainProfile>();
            profile.Add<NoiseLayer>();
            var view = new TerrainProfileView();
            view.SetProfile(profile);

            Assert.That(view.Q(AreaOfEffectFields.FoldoutName).ClassListContains(LdpStyle.Group), Is.True);
        }

        [TestCase("PrefabGeneration")]
        [TestCase("TerrainGeneration")]
        [TestCase("TexturePainting")]
        [TestCase("BlockedAreas")]
        [TestCase("Settings")]
        public void SectionIcons_ExistForBothSkins_ImportedAsInterfaceImages(string icon)
        {
            var path = "Packages/games.fuah.level-designer-pro/Editor/Icons/" + icon + ".png";

            foreach (var dark in new[] { false, true })
            {
                var skinPath = LdpStyle.SkinIconPath(path, dark);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(skinPath);
                Assert.That(texture, Is.Not.Null, skinPath);
                Assert.That(new Vector2Int(texture.width, texture.height), Is.EqualTo(new Vector2Int(40, 40)), skinPath);
                Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Bilinear), skinPath);
                Assert.That(texture.mipmapCount, Is.EqualTo(1), skinPath);
            }
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator ToolbarIcons_AreDrawnAtTheirPixelGridSize()
        {
            var root = ShowEngineInspector();
            var toolbar = root.Q(LevelDesignerEngineEditor.ToolbarName);
            for (var i = 0; i < 20; i++)
                yield return null;

            var images = toolbar.Query<Button>().ToList().Select(button => button.Q<Image>()).ToList();

            Assert.That(images.Count, Is.EqualTo(5));
            foreach (var image in images)
            {
                Assert.That(image, Is.Not.Null);
                Assert.That(image.resolvedStyle.width, Is.EqualTo(20f).Within(0.5f));
                Assert.That(image.resolvedStyle.height, Is.EqualTo(20f).Within(0.5f));
            }
        }

        [Test]
        public void GenerationSettings_SitInACard_WithTheThreeGroups()
        {
            var card = ShowEngineInspector().Q(LevelDesignerEngineEditor.GenerationSettingsCardName);

            Assert.That(card.ClassListContains(LdpStyle.Card), Is.True);
            Assert.That(card.Q(LevelDesignerEngineEditor.GenerationSettingsTitleName), Is.Not.Null);
            foreach (var name in GroupNames)
                Assert.That(card.Q<Foldout>(name), Is.Not.Null, name);
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator TheSelectedToolbarButton_IsTintedPink()
        {
            var toolbar = ShowEngineInspector().Q(LevelDesignerEngineEditor.ToolbarName);
            for (var i = 0; i < 20; i++)
                yield return null;

            var buttons = toolbar.Query<Button>().ToList();
            var selected = buttons[0].resolvedStyle.backgroundColor;
            var other = buttons[1].resolvedStyle.backgroundColor;

            Assert.That(selected.r, Is.EqualTo(227f / 255f).Within(0.01f));
            Assert.That(selected.g, Is.EqualTo(194f / 255f).Within(0.01f));
            Assert.That(selected.a, Is.EqualTo(0.45f).Within(0.01f));
            Assert.That(other, Is.Not.EqualTo(selected));
        }

        [Test]
        public void TheListsAndTheirButtons_SitInCards()
        {
            var root = ShowEngineInspector();
            var lists = new[]
            {
                (TerrainProfileView.ListCardName, TerrainProfileView.AddButtonName),
                (TextureProfileView.ListCardName, TextureProfileView.AddButtonName),
                (BlockedAreasView.ListCardName, BlockedAreasView.AddButtonName),
            };

            foreach (var (cardName, addName) in lists)
            {
                var card = root.Q(cardName);
                Assert.That(card.ClassListContains(LdpStyle.Card), Is.True, cardName);
                Assert.That(card.Q<Button>(addName).parent.ClassListContains(LdpStyle.ListButtons), Is.True, addName);
            }
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator FoldoutArrowsInCards_StayInsideTheBorder()
        {
            profile = TerrainProfile.Create(TerrainTemplate.Island);
            engine.TerrainProfile = profile;
            SessionState.SetInt(LevelDesignerEngineEditor.SelectedSectionKey, 1);
            var root = ShowEngineInspector();
            for (var i = 0; i < 20; i++)
                yield return null;

            var about = root.Q<Foldout>(TerrainProfileView.LayerAboutName);
            var arrow = about.Q(className: Foldout.toggleUssClassName);

            Assert.That(arrow.resolvedStyle.marginLeft, Is.EqualTo(0f).Within(0.5f));
        }

        [Test]
        public void RiverFields_ShowOnlyWithNearRivers_UnderIt()
        {
            var textures = ScriptableObject.CreateInstance<TextureProfile>();
            textures.Rules.Add(new TextureRule());
            textures.Rules.Add(new TextureRule { NearRivers = true });
            var view = new TextureProfileView();
            view.SetProfile(textures);

            Assert.That(view.Q(TextureProfileView.RiverOptionsName).style.display.value, Is.EqualTo(DisplayStyle.None));
            view.SelectedIndex = 1;

            var options = view.Q(TextureProfileView.RiverOptionsName);
            Assert.That(options.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(options.Query<UnityEditor.UIElements.PropertyField>().ToList().Select(field => field.bindingPath.Split('.').Last()),
                Is.EqualTo(new[] { "riverDistance", "riverBlend" }));
            Object.DestroyImmediate(textures);
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator AnInheritedValue_SitsRightOfItsCheckbox_InsideTheCard()
        {
            var palette = ScriptableObject.CreateInstance<PrefabPalette>();
            palette.Add(null);
            engine.Palette = palette;
            SessionState.SetBool(LdpStyle.GroupKey(PrefabPaletteView.SurfaceFiltersGroupName), true);
            var root = ShowEngineInspector();
            window.position = new Rect(100f, 100f, 450f, 900f);
            for (var i = 0; i < 30; i++)
                yield return null;

            var label = root.Q<Label>(PrefabPaletteView.HeightDefaultName);
            var checkbox = label.parent.Q<Toggle>().Q(className: Toggle.inputUssClassName).worldBound;
            var checkmark = label.parent.Q(className: Toggle.checkmarkUssClassName).worldBound;
            var card = root.Q(PrefabPaletteView.DetailsName).worldBound;
            var text = label.worldBound;
            SessionState.EraseBool(LdpStyle.GroupKey(PrefabPaletteView.SurfaceFiltersGroupName));
            Object.DestroyImmediate(palette);

            var report = $"checkbox {checkbox}, checkmark {checkmark}, label {text}, card {card}";
            Assert.That(text.width, Is.GreaterThan(60f), report);
            Assert.That(text.xMin, Is.GreaterThanOrEqualTo(checkmark.xMax), report);
            Assert.That(text.xMin - checkmark.xMax, Is.LessThan(40f), report);
            Assert.That(text.xMax, Is.LessThanOrEqualTo(card.xMax + 0.5f), report);
        }

        [Test]
        public void TheMainCardsHaveHeadings_AndTheSelectedItemBoxesDoNot()
        {
            var root = ShowEngineInspector();

            var headings = root.Query<Label>(className: LdpStyle.CardHeading).ToList().Select(label => label.text);

            Assert.That(headings, Is.EquivalentTo(new[]
            {
                "Seed", "Performance", "How to Place", "Default Rules (all prefabs)", "Prefabs", "Terrain", "Layers", "Water", "Texturing", "Rules", "Areas",
            }));
        }
    }
}
