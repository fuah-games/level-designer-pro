using System.IO;
using UnityEditor.Compilation;

namespace FuahGames.LevelDesignerPro.Editor
{
    /// <summary>
    /// Where the tool's own files are. It ships as a package (in <c>Packages/</c>) and, from the Asset Store, as a folder in
    /// <c>Assets/</c> that users may move, so paths start from the runtime assembly definition instead of being fixed.
    /// </summary>
    internal static class PackagePaths
    {
        /// <summary>Project path of the root folder, without a trailing slash.</summary>
        internal static string Root
        {
            get
            {
                var assembly = typeof(LevelDesignerEngine).Assembly.GetName().Name;
                var definition = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(assembly);
                return Path.GetDirectoryName(Path.GetDirectoryName(definition)).Replace('\\', '/');
            }
        }

        /// <summary>Project path of the icons folder, with a trailing slash.</summary>
        internal static string Icons => Root + "/Editor/Icons/";

        /// <summary>The package's information, or null when the tool is in <c>Assets/</c>.</summary>
        internal static UnityEditor.PackageManager.PackageInfo Package() =>
            UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(LevelDesignerEngine).Assembly);
    }
}
