using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FuahGames.LevelDesignerPro.Editor
{
    /// <summary>
    /// The shared look of the Level Designer PRO Inspectors. <see cref="Apply"/> attaches the stylesheet
    /// (<c>LevelDesignerPro.uss</c>) to a root element; the constants are the class names the sheet styles, so views
    /// name them instead of setting inline styles.
    /// </summary>
    internal static class LdpStyle
    {
        internal const string SheetPath = "Packages/games.fuah.level-designer-pro/Editor/Styles/LevelDesignerPro.uss";

        /// <summary>Marks a root that has the sheet's variables (the accent color and so on).</summary>
        internal const string Root = "ldp";

        /// <summary>The box under a list: selected layer, rule, area, palette entry.</summary>
        internal const string Card = "ldp-card";
        internal const string CardTitle = "ldp-card__title";

        /// <summary>A row of a list, and the extra class of the selected one.</summary>
        internal const string Row = "ldp-row";
        internal const string RowSelected = "ldp-row--selected";

        /// <summary>On a list row: the name, a faded summary of the settings, a small outlined mark and a small icon.</summary>
        internal const string RowName = "ldp-row__name";

        internal const string RowSummary = "ldp-row__summary";
        internal const string Badge = "ldp-badge";
        internal const string RowSwatch = "ldp-row__swatch";
        internal const string RowIcon = "ldp-row__icon";

        /// <summary>A small heading over a group of fields that is always open.</summary>
        internal const string Subheading = "ldp-subheading";

        /// <summary>A foldout among headed groups, set apart from the one above like they are.</summary>
        internal const string SpacedGroup = "ldp-group--spaced";

        /// <summary>The row with a section's main action and its secondary one, and the secondary button.</summary>
        internal const string Actions = "ldp-actions";

        internal const string SecondaryButton = "ldp-secondary";

        /// <summary>The faded line saying which seed the section's action uses.</summary>
        internal const string SeedLine = "ldp-seed-line";

        /// <summary>A faded line of explanation under a setting.</summary>
        internal const string Note = "ldp-note";

        /// <summary>A foldout that groups related options.</summary>
        internal const string Group = "ldp-group";

        /// <summary>A thumbnail in a grid that selects on click, and its selected state.</summary>
        internal const string Tile = "ldp-tile";

        internal const string TileSelected = "ldp-tile--selected";

        /// <summary>The row of add, remove and reorder buttons under a list.</summary>
        internal const string ListButtons = "ldp-list-buttons";

        /// <summary>A large card title with an accent underline.</summary>
        internal const string CardHeading = "ldp-card__heading";

        /// <summary>A view placed inside a card: its own cards lose their boxes.</summary>
        internal const string Flat = "ldp-flat";

        /// <summary>In a flat view, a part separated from the one above by a line.</summary>
        internal const string Divided = "ldp-divided";

        /// <summary>An override's toggle and the inherited value beside it.</summary>
        internal const string OverrideRow = "ldp-override-row";

        /// <summary>The faded text showing the value an option inherits.</summary>
        internal const string Inherited = "ldp-inherited";

        internal const string SectionTitle = "ldp-section-title";
        internal const string Toolbar = "ldp-toolbar";

        /// <summary>The main action of a section (Generate, Place, Paint).</summary>
        internal const string PrimaryButton = "ldp-primary";

        internal const string Help = "ldp-help";

        /// <summary>
        /// The icon file for an editor skin: "d_Name.png" (light shapes) on the dark skin, "Name.png" on the light one.
        /// </summary>
        internal static string SkinIconPath(string path, bool darkSkin)
        {
            if (!darkSkin)
                return path;

            var name = path.LastIndexOf('/') + 1;
            return path.Substring(0, name) + "d_" + path.Substring(name);
        }

        /// <summary>Attaches the stylesheet to <paramref name="root"/> (once) and marks it as a Level Designer root.</summary>
        internal static void Apply(VisualElement root)
        {
            root.AddToClassList(Root);
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(SheetPath);
            if (sheet != null && !root.styleSheets.Contains(sheet))
                root.styleSheets.Add(sheet);
        }

        /// <summary>Shows or hides the "selected" look of a list row.</summary>
        internal static void SetRowSelected(VisualElement row, bool selected)
        {
            row.EnableInClassList(RowSelected, selected);
        }

        /// <summary>
        /// A foldout for a group of related options that remembers whether it is open for the rest of the Unity session
        /// (<c>SessionState</c>), starting at <paramref name="openByDefault"/>.
        /// </summary>
        internal static Foldout CreateGroup(string title, string name, bool openByDefault)
        {
            var key = "FuahGames.LevelDesignerPro.Group." + name;
            var foldout = new Foldout { name = name, text = title, value = SessionState.GetBool(key, openByDefault) };
            foldout.AddToClassList(LdpStyle.Group);
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == foldout)
                    SessionState.SetBool(key, evt.newValue);
            });
            return foldout;
        }

        /// <summary>The key a group's open state is stored under, for tests.</summary>
        internal static string GroupKey(string name) => "FuahGames.LevelDesignerPro.Group." + name;
    }
}
