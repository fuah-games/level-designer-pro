using FuahGames.LevelDesignerPro.Placement;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Samples
{
    /// <summary>
    /// The demo island: terrain, textures, water and groves of plants and rocks, all from the engine's seed. The same
    /// method runs in edit mode (context menu <b>Build Level</b>) and in play mode (the on-screen button).
    /// </summary>
    public sealed class DemoLevel : MonoBehaviour
    {
        [SerializeField] private LevelDesignerEngine engine;

        [Tooltip("The water surface, moved to the profile's sea level after each build.")]
        [SerializeField] private Transform water;

        [Tooltip("How many groves to plant. Each one is an Area placement.")]
        [SerializeField, Min(0)] private int groves = 28;

        private int builtSeed;

        private void Start()
        {
            builtSeed = engine != null ? engine.Randomness.Seed : 0;
        }

        /// <summary>Picks a new seed and builds the level from it.</summary>
        public void BuildNewLevel()
        {
            engine.Randomness.SetNewSeed();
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

            using (var generation = engine.BeginGeneration())
            {
                ObjectPlacement.ClearPlaced(engine);
                TerrainGeneration.Generate(engine);
                Physics.SyncTransforms();

                var waterHeight = TerrainGeneration.SeaLevelWorldY(engine);
                if (water != null)
                    water.position = new Vector3(water.position.x, waterHeight, water.position.z);

                settings.MinHeight = waterHeight + 0.8f;
                PlantGroves(generation.Random);
                settings.MinHeight = previousMinHeight;

                builtSeed = generation.Seed;
            }
        }

        private void PlantGroves(SeededRandom random)
        {
            var origin = engine.Terrain.transform.position;
            var size = engine.Terrain.terrainData.size;
            var planted = 0;

            for (var attempt = 0; attempt < groves * 20 && planted < groves; attempt++)
            {
                var start = origin + new Vector3(random.NextFloat() * size.x, size.y + 10f, random.NextFloat() * size.z);

                // Only start a grove on dry land; the palette's own rules decide what grows where inside it.
                if (!ObjectPlacement.TryGetSurfacePoint(engine, new Ray(start, Vector3.down), out var hit)
                    || hit.point.y < engine.PrefabGeneration.MinHeight)
                    continue;

                ObjectPlacement.PlaceInArea(engine, hit.point, Vector3.up);
                planted++;
            }
        }

        // The on-screen panel, shown in play mode. Immediate-mode GUI needs no UI package.
        private void OnGUI()
        {
            var scale = Mathf.Max(1f, Screen.height / 600f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            GUILayout.BeginArea(new Rect(12f, 12f, 340f, 44f), GUI.skin.box);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New level", GUILayout.Height(32f), GUILayout.Width(100f)))
                BuildNewLevel();
            GUILayout.Label($"Seed {builtSeed}", GUILayout.Height(32f));
            if (GUILayout.Button("Copy", GUILayout.Height(32f), GUILayout.Width(60f)))
                GUIUtility.systemCopyBuffer = builtSeed.ToString();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
