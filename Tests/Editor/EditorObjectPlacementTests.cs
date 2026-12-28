using System.Collections;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Editor.Placement;
using FuahGames.LevelDesignerPro.Placement;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace FuahGames.LevelDesignerPro.Editor.Tests
{
    public class EditorObjectPlacementTests
    {
        private const string PrefabPath = "Assets/LevelDesignerProTestPrefab.prefab";

        private readonly List<GameObject> created = new List<GameObject>();
        private GameObject prefabAsset;
        private PrefabPalette palette;

        [SetUp]
        public void SetUp()
        {
            var source = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefabAsset = PrefabUtility.SaveAsPrefabAsset(source, PrefabPath);
            Object.DestroyImmediate(source);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var gameObject in created)
            {
                if (gameObject != null)
                    Object.DestroyImmediate(gameObject);
            }

            created.Clear();
            if (palette != null)
                Object.DestroyImmediate(palette);
            AssetDatabase.DeleteAsset(PrefabPath);
        }

        private LevelDesignerEngine CreateEngine()
        {
            var engine = LevelDesignerEngine.Create();
            palette = PrefabPalette.Create(prefabAsset);
            engine.Palette = palette;
            created.Add(engine.gameObject);
            return engine;
        }

        [Test]
        public void Spawner_IsEditorSpawner()
        {
            Assert.That(ObjectPlacement.Spawner, Is.InstanceOf<EditorObjectSpawner>());
        }

        [UnityTest]
        public IEnumerator Spawner_SetInPlayMode_IsReplacedByTheEditorSpawnerAfterwards()
        {
            yield return new EnterPlayMode(ReloadsDomainOnPlay());
            ObjectPlacement.Spawner = new PlainSpawner();
            yield return new ExitPlayMode();

            Assert.That(ObjectPlacement.Spawner, Is.InstanceOf<EditorObjectSpawner>());
        }

        private static bool ReloadsDomainOnPlay()
        {
            return !EditorSettings.enterPlayModeOptionsEnabled
                || (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
        }

        private sealed class PlainSpawner : IObjectSpawner
        {
            public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
            {
                return Object.Instantiate(prefab, position, rotation, parent);
            }
        }

        [Test]
        public void Place_PrefabAsset_KeepsPrefabLink()
        {
            var engine = CreateEngine();

            var instance = ObjectPlacement.Place(engine, Vector3.one);

            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(instance), Is.EqualTo(prefabAsset));
            Assert.That(instance.transform.parent, Is.EqualTo(engine.transform));
            Assert.That(instance.transform.position, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void Place_CanBeUndone()
        {
            var engine = CreateEngine();
            Undo.IncrementCurrentGroup();

            ObjectPlacement.Place(engine, Vector3.zero);
            Assert.That(engine.transform.childCount, Is.EqualTo(1));

            Undo.PerformUndo();
            Assert.That(engine.transform.childCount, Is.EqualTo(0));
        }

        [Test]
        public void CreateMenu_CreatesAndSelectsEngine()
        {
            Selection.activeObject = null;

            var executed = EditorApplication.ExecuteMenuItem("GameObject/FUAH Level Designer Pro/Level Designer Engine");
            created.Add(Selection.activeGameObject);

            Assert.That(executed, Is.True);
            Assert.That(Selection.activeGameObject, Is.Not.Null);
            Assert.That(Selection.activeGameObject.GetComponent<LevelDesignerEngine>(), Is.Not.Null);
        }
    }
}
