using FuahGames.LevelDesignerPro.Placement;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Samples
{
    /// <summary>
    /// Builds a whole level from code, from a single seed: it generates the terrain (and paints it, when the engine has a
    /// Texture Profile and Paint After Generating is on) and spreads the palette over the dry land.
    /// Press Play, or use <b>Build Level</b> in the component's context menu in edit mode, where it is one Undo step.
    /// Turn the engine's <b>Fixed</b> seed on to build the same level every time.
    /// </summary>
    public sealed class BuildLevelSample : MonoBehaviour
    {
        [SerializeField] private LevelDesignerEngine engine;

        [Tooltip("A water surface, moved to the profile's sea level after each build. Optional.")]
        [SerializeField] private Transform water;

        [Tooltip("How many objects to place. Fewer are placed if there isn't enough suitable land.")]
        [SerializeField, Min(0)] private int objectCount = 150;

        [Tooltip("Objects stay at least this many meters above the water.")]
        [SerializeField, Min(0f)] private float metersAboveWater = 1f;

        [SerializeField] private bool buildOnStart = true;

        private void Start()
        {
            if (buildOnStart)
                Build();
        }

        [ContextMenu("Build Level")]
        public void Build()
        {
            if (!TerrainGeneration.CanGenerate(engine, out var problem))
            {
                Debug.LogWarning($"Can't build the level: {problem}", this);
                return;
            }

            var settings = engine.PrefabGeneration;
            var previousMinHeight = settings.MinHeight;
            var previousPick = settings.SingleModePick;

            // One scope: one seed and, in edit mode, one Undo step for the whole level.
            using (var generation = engine.BeginGeneration())
            {
                // Old objects go first, so they don't float over the new ground.
                ObjectPlacement.ClearPlaced(engine);
                TerrainGeneration.Generate(engine);
                Physics.SyncTransforms(); // the terrain collider must match the new heights before raycasting

                var waterHeight = TerrainGeneration.SeaLevelWorldY(engine);
                if (water != null)
                    water.position = new Vector3(water.position.x, waterHeight, water.position.z);

                // The height filter keeps everything out of the water: Place returns null below Min Height.
                settings.MinHeight = waterHeight + metersAboveWater;
                settings.SingleModePick = SingleModePick.WeightedRandom;

                var placed = Spread(generation.Random);
                Debug.Log($"Level built from seed {generation.Seed}: {placed} objects.", this);

                // The sample borrowed these settings; give them back.
                settings.MinHeight = previousMinHeight;
                settings.SingleModePick = previousPick;
            }
        }

        // Tries random points over the whole terrain until enough of them are on suitable land. Using the generation's
        // random (not UnityEngine.Random) makes the same seed rebuild the same level.
        private int Spread(SeededRandom random)
        {
            var origin = engine.Terrain.transform.position;
            var size = engine.Terrain.terrainData.size;
            var placed = 0;

            for (var attempt = 0; attempt < objectCount * 20 && placed < objectCount; attempt++)
            {
                var start = origin + new Vector3(random.NextFloat() * size.x, size.y + 10f, random.NextFloat() * size.z);

                if (ObjectPlacement.TryGetSurfacePoint(engine, new Ray(start, Vector3.down), out var hit)
                    && ObjectPlacement.Place(engine, hit.point, hit.normal) != null)
                    placed++;
            }

            return placed;
        }
    }
}
