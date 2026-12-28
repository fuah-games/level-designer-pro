using System;
using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Areas;
using FuahGames.LevelDesignerPro.Placement;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEngine;
#if UNITY_6000_6_OR_NEWER
using Unity.Scripting.LifecycleManagement;
#endif

namespace FuahGames.LevelDesignerPro
{
    /// <summary>
    /// Scene entry point for Level Designer PRO. Selecting a GameObject with this component
    /// shows the Level Designer controls in the Inspector and Scene view. Placed objects are
    /// parented under it.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("FUAH Level Designer Pro/Level Designer Engine")]
    [Icon(IconPath)]
    public class LevelDesignerEngine : MonoBehaviour
    {
        /// <summary>The name <see cref="Create"/> gives the new GameObject.</summary>
        public const string DefaultName = "Level Designer Engine";
        /// <summary>Project path of the component's icon.</summary>
        public const string IconPath = "Packages/games.fuah.level-designer-pro/Editor/Icons/LevelDesignerEngine.png";

        [SerializeField]
        [Tooltip("Prefabs placed by the placement tool and by ObjectPlacement.")]
        private PrefabPalette palette;

        [SerializeField]
        private int selectedEntry;

        [SerializeField]
        private RandomSettings randomness = new RandomSettings();

        [SerializeField]
        private PrefabGenerationSettings prefabGeneration = new PrefabGenerationSettings();

        [SerializeField]
        [Tooltip("The Terrain whose heightmap Terrain Generation rewrites.")]
        private Terrain terrain;

        [SerializeField]
        [Tooltip("The layers and sea level Terrain Generation builds the terrain from.")]
        private TerrainProfile terrainProfile;

        [SerializeField]
        [Tooltip("The base layer and rules Texture Painting paints the terrain from.")]
        private TextureProfile textureProfile;

        [SerializeField]
        [Tooltip("Paint the textures right after Generate Terrain, in the same step. Needs a Texture Profile with a Base Layer; otherwise only the heights are generated.")]
        private bool paintAfterGenerating;

        [SerializeField]
        [Tooltip("How terrain generation and texture painting run: Burst (jobs on the worker threads, much faster) or Managed (plain C#). Both give the same result within float rounding.")]
        private ExecutionMode execution = ExecutionMode.Burst;

        [SerializeField]
        private List<BlockedArea> blockedAreas = new List<BlockedArea>();

        // Prefabs this engine has placed as terrain trees, so clearing can remove exactly those.
        [SerializeField]
        [HideInInspector]
        private List<GameObject> treePrefabs = new List<GameObject>();

        internal List<GameObject> TreePrefabs => treePrefabs;

        // In play mode, the copy of the terrain's data that generation writes to, so the asset on disk stays untouched.
        private TerrainData runtimeTerrainData;

        /// <summary>
        /// The random seed shared by every generation feature of this engine.
        /// </summary>
        public RandomSettings Randomness => randomness;

        // Set by the Editor assembly: records an Undo step for a change to this engine in edit mode.
        [NoAutoStaticsCleanup]
        internal static Action<LevelDesignerEngine, string> EditorRecordChange;

        // The scope opened by BeginGeneration, if any. Not serialized: a scope only lives while code runs.
        private GenerationScope activeGeneration;

        /// <summary>
        /// Starts a generation that groups several placement calls, for building a whole level from code:
        /// <code>
        /// using (var generation = engine.BeginGeneration())
        /// {
        ///     ObjectPlacement.PlaceInArea(engine, treePrefab, center, Vector3.up);
        ///     ObjectPlacement.PlaceInArea(engine, rockPrefab, center, Vector3.up);
        /// }
        /// </code>
        /// Inside the scope, the calls continue one random sequence (so they don't repeat each other) and the seed is
        /// chosen once (<see cref="RandomSettings.UseFixedSeed"/> decides whether it's kept or replaced). Outside a scope,
        /// each placement call is its own generation and restarts from the seed. Calling this while a scope is open
        /// joins that scope.
        /// </summary>
        /// <returns>The scope. Dispose it to end the generation, preferably with <c>using</c>.</returns>
        public GenerationScope BeginGeneration()
        {
            var scope = new GenerationScope(this, activeGeneration);
            if (activeGeneration == null)
                activeGeneration = scope;
            return scope;
        }

        /// <summary>The open <see cref="BeginGeneration"/> scope, or null.</summary>
        public GenerationScope ActiveGeneration => activeGeneration;

        internal void EndGeneration(GenerationScope scope)
        {
            if (activeGeneration == scope)
                activeGeneration = null;
        }

        // Starts the random sequence of one generation, picking a new seed unless it's fixed.
        internal SeededRandom StartGeneration()
        {
            return randomness.StartGeneration(() => EditorRecordChange?.Invoke(this, "Change Seed"));
        }

        /// <summary>The prefabs the placement tool and <see cref="ObjectPlacement"/> place. Null if none is
        /// assigned.</summary>
        public PrefabPalette Palette
        {
            get => palette;
            set => palette = value;
        }

        /// <summary>
        /// Index in <see cref="Palette"/> of the entry placed in Single mode with <see cref="SingleModePick.SelectedEntry"/>.
        /// </summary>
        public int SelectedEntryIndex
        {
            get => selectedEntry;
            set => selectedEntry = Mathf.Max(0, value);
        }

        /// <summary>
        /// The selected palette entry, or null when there is no palette or the index is out of range.
        /// </summary>
        public PaletteEntry SelectedEntry =>
            palette != null && selectedEntry < palette.Entries.Count ? palette.Entries[selectedEntry] : null;

        /// <summary>
        /// Options used by the placement tool and by <see cref="ObjectPlacement"/>.
        /// </summary>
        public PrefabGenerationSettings PrefabGeneration => prefabGeneration;

        /// <summary>The Terrain that <see cref="TerrainGeneration"/> rewrites.</summary>
        public Terrain Terrain
        {
            get => terrain;
            set => terrain = value;
        }

        /// <summary>The layers and sea level <see cref="TerrainGeneration"/> builds the terrain from.</summary>
        public TerrainProfile TerrainProfile
        {
            get => terrainProfile;
            set => terrainProfile = value;
        }

        /// <summary>
        /// How <see cref="TerrainGeneration"/> and <see cref="TerrainTexturing"/> run their per-cell loops. Burst (the
        /// default) uses jobs; Managed runs plain C# on the calling thread.
        /// </summary>
        public ExecutionMode Execution
        {
            get => execution;
            set => execution = value;
        }

        /// <summary>
        /// Parts of the level that must stay clear (for example where the player's boat appears). Terrain generation flattens
        /// the ground inside them and keeps islands and rivers out; prefab placement skips them. Positions are in meters from
        /// the center of the <see cref="Terrain"/>. Changes from code are not recorded for Undo.
        /// </summary>
        public List<BlockedArea> BlockedAreas => blockedAreas;

        /// <summary>
        /// Whether a world position is inside one of the <see cref="BlockedAreas"/>' shapes that block prefab placement (their soft
        /// edge isn't counted, and areas with <see cref="BlockedArea.BlocksPlacement"/> off don't count).
        /// Always false when the engine has no <see cref="Terrain"/>, because areas are measured from its center.
        /// </summary>
        /// <param name="worldPoint">The position to test, in world space. Its height is ignored.</param>
        /// <returns>True when a blocked area that blocks prefabs contains it.</returns>
        public bool IsBlockedAt(Vector3 worldPoint)
        {
            if (blockedAreas.Count == 0 || terrain == null || terrain.terrainData == null)
                return false;

            var center = terrain.transform.position + terrain.terrainData.size * 0.5f;
            var offset = new Vector2(worldPoint.x - center.x, worldPoint.z - center.z);
            foreach (var blocked in blockedAreas)
            {
                if (blocked != null && blocked.Enabled && blocked.BlocksPlacement && blocked.Area.Contains(offset))
                    return true;
            }

            return false;
        }

        /// <summary>The base layer and rules <see cref="TerrainTexturing"/> paints from.</summary>
        public TextureProfile TextureProfile
        {
            get => textureProfile;
            set => textureProfile = value;
        }

        /// <summary>
        /// Whether <see cref="TerrainGeneration.Generate"/> also paints the textures, in the same generation and Undo step.
        /// It is skipped when <see cref="TerrainTexturing.CanPaint"/> says it can't paint.
        /// </summary>
        public bool PaintAfterGenerating
        {
            get => paintAfterGenerating;
            set => paintAfterGenerating = value;
        }

        // The terrain data to write the heights to. In play mode, the terrain gets its own copy first (also on its
        // collider), because TerrainData is an asset and changing it would overwrite the file.
        internal TerrainData PrepareTerrainData()
        {
            var data = terrain.terrainData;
            if (!Application.isPlaying || data == runtimeTerrainData)
                return data;

            runtimeTerrainData = UnityEngine.Object.Instantiate(data);
            terrain.terrainData = runtimeTerrainData;
            if (terrain.TryGetComponent<TerrainCollider>(out var terrainCollider))
                terrainCollider.terrainData = runtimeTerrainData;
            return runtimeTerrainData;
        }

        // Set by the Editor assembly; Unity calls Reset when the component is added in edit mode.
        [NoAutoStaticsCleanup]
        internal static Action<LevelDesignerEngine> EditorReset;

        private void Reset()
        {
            EditorReset?.Invoke(this);
        }

        /// <summary>
        /// Creates a new GameObject with a LevelDesignerEngine component.
        /// </summary>
        /// <param name="name">Name of the new GameObject.</param>
        /// <param name="parent">Parent of the new GameObject, or null for the scene root.</param>
        /// <returns>The new engine.</returns>
        public static LevelDesignerEngine Create(string name = DefaultName, Transform parent = null)
        {
            var gameObject = new GameObject(name);
            gameObject.transform.SetParent(parent, false);
            return gameObject.AddComponent<LevelDesignerEngine>();
        }
    }
}
