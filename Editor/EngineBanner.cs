using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor
{
    /// <summary>
    /// The compact title bar at the top of the engine Inspector: the package icon, its name and tagline, its version, and links
    /// to the documentation (the HTML pages) and the changelog that ship inside the package.
    /// </summary>
    internal sealed class EngineBanner : VisualElement
    {
        internal const string BannerName = "level-designer-banner";
        internal const string TitleName = "level-designer-banner-title";
        internal const string VersionName = "level-designer-banner-version";
        internal const string DocsButtonName = "level-designer-banner-docs";
        internal const string ChangelogButtonName = "level-designer-banner-changelog";
        /// <summary>The Asset Store version has no "~": Unity doesn't import folders that end with it.</summary>
        internal static string DocsPath => (PackagePaths.Package() != null ? "Documentation~" : "Documentation") + "/html/index.html";
        internal const string ChangelogPath = "CHANGELOG.md";

        internal const string Title = "FUAH Games Level Designer PRO";
        internal static string LogoPath => PackagePaths.Icons + "FuahGamesLogo.png";
        internal const string Tagline = "Procedural environments for Unity";

        public EngineBanner()
        {
            name = BannerName;
            AddToClassList("ldp-banner");

            var icon = new Image { image = AssetDatabase.LoadAssetAtPath<Texture2D>(LogoPath), scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("ldp-banner__icon");
            Add(icon);

            var text = new VisualElement();
            text.AddToClassList("ldp-banner__text");
            var title = new Label(Title) { name = TitleName };
            title.AddToClassList("ldp-banner__title");
            text.Add(title);
            var subtitle = new Label(Tagline);
            subtitle.AddToClassList("ldp-banner__subtitle");
            text.Add(subtitle);
            Add(text);

            var side = new VisualElement();
            side.AddToClassList("ldp-banner__side");
            var version = Version();
            var versionLabel = new Label(string.IsNullOrEmpty(version) ? string.Empty : "v" + version) { name = VersionName };
            versionLabel.AddToClassList("ldp-banner__version");
            side.Add(versionLabel);

            var links = new VisualElement();
            links.AddToClassList("ldp-banner__links");
            links.Add(CreateLink("Docs", DocsButtonName, "Open the documentation in your browser", DocsPath));
            links.Add(CreateLink("Changelog", ChangelogButtonName, "Open the list of changes", ChangelogPath));
            side.Add(links);
            Add(side);
        }

        private static Button CreateLink(string text, string name, string tooltip, string file)
        {
            var button = new Button(() => OpenPackageFile(file)) { name = name, text = text, tooltip = tooltip };
            button.AddToClassList("ldp-banner__link");
            return button;
        }

        /// <summary>The package's version (from its package.json, which the Asset Store version doesn't have).</summary>
        internal static string Version() => PackagePaths.Package()?.version ?? LevelDesignerPro.Version;

        /// <summary>Folder of the package on disk.</summary>
        internal static string PackageFolder() => PackagePaths.Package()?.resolvedPath ?? Path.GetFullPath(PackagePaths.Root);

        internal static void OpenPackageFile(string file)
        {
            var path = Path.Combine(PackageFolder(), file);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"Couldn't find {file} in the Level Designer PRO package.");
                return;
            }

            EditorUtility.OpenWithDefaultApp(path);
        }
    }
}
