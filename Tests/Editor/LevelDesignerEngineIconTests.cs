using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Editor.Tests
{
    public class LevelDesignerEngineIconTests
    {
        private GameObject gameObject;

        [TearDown]
        public void TearDown()
        {
            if (gameObject != null)
                Object.DestroyImmediate(gameObject);
        }

        [Test]
        public void Create_AssignsEngineIconToGameObject()
        {
            gameObject = LevelDesignerEngine.Create().gameObject;

            var icon = EditorGUIUtility.GetIconForObject(gameObject);

            Assert.That(icon, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(icon), Is.EqualTo(LevelDesignerEngine.IconPath));
        }

        [Test]
        public void AddComponent_KeepsExistingCustomIcon()
        {
            gameObject = new GameObject();
            var customIcon = EditorGUIUtility.IconContent("d_Favorite Icon").image as Texture2D;
            EditorGUIUtility.SetIconForObject(gameObject, customIcon);

            gameObject.AddComponent<LevelDesignerEngine>();

            Assert.That(EditorGUIUtility.GetIconForObject(gameObject), Is.EqualTo(customIcon));
        }
    }
}
