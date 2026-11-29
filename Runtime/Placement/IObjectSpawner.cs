using UnityEngine;

namespace FuahGames.LevelDesignerPro.Placement
{
    /// <summary>
    /// Creates instances of a prefab. The Editor assembly replaces the runtime implementation
    /// so that objects placed in edit mode keep their prefab link and support Undo.
    /// </summary>
    public interface IObjectSpawner
    {
        /// <summary>Creates one instance.</summary>
        /// <param name="prefab">The prefab to instantiate.</param>
        /// <param name="position">Position in world space.</param>
        /// <param name="rotation">Rotation in world space.</param>
        /// <param name="parent">Transform the instance must be a child of.</param>
        /// <returns>The new instance.</returns>
        GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent);
    }

    internal sealed class RuntimeObjectSpawner : IObjectSpawner
    {
        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            return Object.Instantiate(prefab, position, rotation, parent);
        }
    }
}
