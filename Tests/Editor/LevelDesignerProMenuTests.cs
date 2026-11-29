using NUnit.Framework;
using UnityEditor;

namespace FuahGames.LevelDesignerPro.Editor.Tests
{
    public class LevelDesignerProMenuTests
    {
        [Test]
        public void AboutMenuItem_Exists()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("Tools/FUAH Games/Level Designer PRO/About"), Is.True);
        }
    }
}
