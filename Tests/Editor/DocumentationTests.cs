using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Editor.Tests
{
    /// <summary>The HTML documentation is generated from the Markdown pages, and both ship in the package.</summary>
    public class DocumentationTests
    {
        private const string Rebuild = "Rebuild the HTML documentation: uv run Documentation~/Source~/build_docs.py";

        private static string Folder => EngineBanner.PackageFolder();

        [Test]
        public void TheHtmlDocumentation_IsUpToDateWithItsSources()
        {
            var manifest = Path.Combine(Folder, "Documentation~/html/sources.sha256");
            Assert.That(File.Exists(manifest), Is.True, Rebuild);

            // Each line is "<sha256>  <path in the package>".
            foreach (var line in File.ReadAllLines(manifest).Where(l => l.Length > 0))
            {
                var parts = line.Split(new[] { "  " }, 2, StringSplitOptions.None);
                var source = Path.Combine(Folder, parts[1]);
                Assert.That(File.Exists(source), Is.True, $"{parts[1]} is gone. {Rebuild}");
                Assert.That(Digest(source), Is.EqualTo(parts[0]), $"{parts[1]} changed. {Rebuild}");
            }
        }

        [Test]
        public void EveryDocumentationPage_HasAnHtmlPage()
        {
            var documentation = Path.Combine(Folder, "Documentation~");

            foreach (var page in Directory.GetFiles(documentation, "*.md"))
            {
                var html = Path.Combine(documentation, "html", Path.GetFileNameWithoutExtension(page) + ".html");
                Assert.That(File.Exists(html), Is.True, $"{Path.GetFileName(page)} has no HTML page. {Rebuild}");
            }
        }

        [Test]
        public void EveryPublicType_HasAnApiReferencePage()
        {
            var types = typeof(LevelDesignerEngine).Assembly.GetExportedTypes().Select(t => TypeName(t));
            var pages = Directory.GetFiles(Path.Combine(Folder, "Documentation~/html"), "api-*.html")
                .Select(p => Path.GetFileNameWithoutExtension(p).Substring("api-".Length));

            Assert.That(pages, Is.EquivalentTo(types), Rebuild);
        }

        [Test]
        public void EveryApiReferencePage_ListsThePublicMembersOfItsType()
        {
            foreach (var type in typeof(LevelDesignerEngine).Assembly.GetExportedTypes())
            {
                var name = TypeName(type);
                var page = Path.Combine(Folder, $"Documentation~/html/api-{name}.html");
                Assert.That(File.Exists(page), Is.True, $"{name} has no page. {Rebuild}");

                // The page marks each member (and overload) with its name and parameter names.
                var listed = Regex.Matches(File.ReadAllText(page), "data-member=\"(\\w+)\" data-params=\"([\\w,]*)\"")
                    .Cast<Match>()
                    .Select(m => $"{m.Groups[1].Value}({m.Groups[2].Value})")
                    // A parameterless constructor may be implicit, so it isn't compared.
                    .Where(m => m != $"{name}()");

                Assert.That(listed, Is.EquivalentTo(Members(type).ToArray()), $"{name}: the reference doesn't match the code. {Rebuild}");
            }
        }

        private static string TypeName(Type type) => type.Name.Split('`')[0];

        // What code outside the package can use: public members, and the protected ones for derived classes.
        private static IEnumerable<string> Members(Type type)
        {
            const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            bool Visible(MethodBase method) => method != null && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly);

            foreach (var method in type.GetMethods(Declared).Where(m => !m.IsSpecialName && Visible(m) && !type.IsEnum))
                yield return $"{method.Name}({string.Join(",", method.GetParameters().Select(p => p.Name))})";
            foreach (var constructor in type.GetConstructors(Declared).Where(c => Visible(c) && c.GetParameters().Length > 0))
                yield return $"{TypeName(type)}({string.Join(",", constructor.GetParameters().Select(p => p.Name))})";
            foreach (var property in type.GetProperties(Declared).Where(p => p.GetAccessors(true).Any(Visible)))
                yield return $"{property.Name}()";
            foreach (var member in type.GetFields(Declared).Where(f => !f.IsSpecialName && (f.IsPublic || f.IsFamily)))
                yield return $"{member.Name}()";
        }

        [Test]
        public void EverySampleThePackageDeclares_ShipsWithAReadme()
        {
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(Folder, "package.json")));

            Assert.That(manifest.samples, Is.Not.Empty);
            foreach (var sample in manifest.samples)
                Assert.That(File.Exists(Path.Combine(Folder, sample.path, "README.md")), Is.True, sample.displayName);
        }

        [Serializable]
        private sealed class Manifest
        {
            public Sample[] samples;
        }

        [Serializable]
        private sealed class Sample
        {
            public string displayName;
            public string path;
        }

        // Line endings are ignored for text files, as the build script does.
        private static string Digest(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                bytes = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n"));

            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
        }
    }
}
