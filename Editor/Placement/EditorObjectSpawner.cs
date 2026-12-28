using System;
using FuahGames.LevelDesignerPro.Placement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FuahGames.LevelDesignerPro.Editor.Placement
{
    /// <summary>
    /// Spawner used while the Editor is loaded: keeps prefab links and registers Undo in edit mode.
    /// </summary>
    [InitializeOnLoad]
    internal sealed class EditorObjectSpawner : IObjectSpawner
    {
        static EditorObjectSpawner()
        {
            ObjectPlacement.Spawner = new EditorObjectSpawner();
            ObjectPlacement.EditorBeginBatch = BeginUndoBatch;
            ObjectPlacement.EditorDestroy = Undo.DestroyObjectImmediate;
            LevelDesignerEngine.EditorRecordChange = RecordChange;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        // Leaving Play mode doesn't reload the scripts, so a spawner set by the game would stay in use in edit mode.
        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
                ObjectPlacement.Spawner = new EditorObjectSpawner();
        }

        // Records the engine before a change (such as a new seed), so it's undone with the generation and saved with the scene.
        private static void RecordChange(LevelDesignerEngine engine, string name)
        {
            if (!Application.isPlaying)
                Undo.RecordObject(engine, name);
        }

        private static IDisposable BeginUndoBatch(string name)
        {
            return Application.isPlaying ? null : new UndoBatch(name);
        }

        private sealed class UndoBatch : IDisposable
        {
            private readonly int group;

            public UndoBatch(string name)
            {
                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName(name);
                group = Undo.GetCurrentGroup();
            }

            public void Dispose()
            {
                Undo.CollapseUndoOperations(group);
            }
        }

        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            if (Application.isPlaying)
                return Object.Instantiate(prefab, position, rotation, parent);

            GameObject instance;
            if (PrefabUtility.IsPartOfPrefabAsset(prefab))
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                instance.transform.SetPositionAndRotation(position, rotation);
            }
            else
            {
                instance = Object.Instantiate(prefab, position, rotation, parent);
            }

            Undo.RegisterCreatedObjectUndo(instance, $"Place {prefab.name}");
            return instance;
        }
    }
}
