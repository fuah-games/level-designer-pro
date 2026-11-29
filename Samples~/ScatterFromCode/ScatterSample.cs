using FuahGames.LevelDesignerPro.Placement;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Samples
{
    /// <summary>
    /// The shortest route to the placement API: places prefabs from the engine's palette at random points of a rectangle
    /// around this object, with the same settings the Scene view tool uses. Press Play, or use <b>Scatter</b> in the
    /// component's context menu in edit mode.
    /// </summary>
    public sealed class ScatterSample : MonoBehaviour
    {
        [SerializeField] private LevelDesignerEngine engine;

        [SerializeField, Min(0)] private int count = 60;

        [Tooltip("Width and depth of the rectangle, in meters.")]
        [SerializeField] private Vector2 areaSize = new Vector2(80f, 80f);

        [SerializeField] private bool scatterOnStart = true;

        private void Start()
        {
            if (scatterOnStart)
                Scatter();
        }

        [ContextMenu("Scatter")]
        public void Scatter()
        {
            if (!ObjectPlacement.CanGenerate(engine, out var problem))
            {
                Debug.LogWarning($"Can't scatter: {problem}", this);
                return;
            }

            // The scope groups every call under one seed (and one Undo step in edit mode).
            using (var generation = engine.BeginGeneration())
            {
                ObjectPlacement.ClearPlaced(engine);

                for (var i = 0; i < count; i++)
                {
                    var x = generation.Random.Range(-0.5f, 0.5f) * areaSize.x;
                    var z = generation.Random.Range(-0.5f, 0.5f) * areaSize.y;
                    var ray = new Ray(transform.position + new Vector3(x, 500f, z), Vector3.down);

                    if (ObjectPlacement.TryGetSurfacePoint(engine, ray, out var hit))
                        ObjectPlacement.Place(engine, hit.point, hit.normal);
                }

                Debug.Log($"Scattered from seed {generation.Seed}.", this);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position, new Vector3(areaSize.x, 0f, areaSize.y));
        }
    }
}
