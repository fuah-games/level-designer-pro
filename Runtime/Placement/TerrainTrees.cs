using System.Collections.Generic;
using FuahGames.LevelDesignerPro.Terrains;
using UnityEngine;

namespace FuahGames.LevelDesignerPro.Placement
{
    /// <summary>
    /// The terrain trees placed by palette entries with <see cref="PaletteEntry.PlaceAsTerrainTree"/> on: trees drawn by
    /// the engine's <see cref="LevelDesignerEngine.Terrain"/> instead of GameObjects. In play mode they are written to a
    /// copy of the terrain data, so the asset on disk is never modified.
    /// </summary>
    public static class TerrainTrees
    {
        /// <summary>The number of trees on the engine's terrain that came from this engine's tree prefabs.</summary>
        /// <param name="engine">The engine to check.</param>
        /// <returns>The count; 0 without a terrain.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static int Count(LevelDesignerEngine engine)
        {
            if (engine == null)
                throw new System.ArgumentNullException(nameof(engine));

            if (engine.Terrain == null || engine.Terrain.terrainData == null)
                return 0;

            var data = engine.Terrain.terrainData;
            var ours = OwnPrototypes(engine, data.treePrototypes);
            var count = 0;
            foreach (var tree in data.treeInstances)
            {
                if (ours.Contains(tree.prototypeIndex))
                    count++;
            }

            return count;
        }

        /// <summary>
        /// Removes from the engine's terrain every tree of a prefab this engine has placed as a terrain tree (including
        /// trees of the same prefab painted by hand). Trees of other prefabs stay. <see cref="ObjectPlacement.ClearPlaced"/>
        /// calls it. In edit mode it is one Undo step.
        /// </summary>
        /// <param name="engine">The engine to clear.</param>
        /// <returns>The number of trees removed.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="engine"/> is null.</exception>
        public static int Clear(LevelDesignerEngine engine)
        {
            if (engine == null)
                throw new System.ArgumentNullException(nameof(engine));

            var removed = Count(engine);
            if (removed == 0)
                return 0;

            using (engine.ActiveGeneration == null ? ObjectPlacement.EditorBeginBatch?.Invoke($"Clear {engine.name} Trees") : null)
            {
                var data = engine.PrepareTerrainData();
                var ours = OwnPrototypes(engine, data.treePrototypes);
                var kept = new List<TreeInstance>(data.treeInstances.Length - removed);
                foreach (var tree in data.treeInstances)
                {
                    if (!ours.Contains(tree.prototypeIndex))
                        kept.Add(tree);
                }

                if (!Application.isPlaying)
                    TerrainGeneration.EditorRecordTerrain?.Invoke(data, "Clear Trees");

                data.SetTreeInstances(kept.ToArray(), false);
                engine.Terrain.Flush();
            }

            return removed;
        }

        // Whether a tree can stand on this point: it must be inside the engine's terrain.
        internal static bool CanHost(LevelDesignerEngine engine, Vector3 point)
        {
            var terrain = engine.Terrain;
            if (terrain == null || terrain.terrainData == null)
                return false;

            var local = point - terrain.transform.position;
            var size = terrain.terrainData.size;
            return local.x >= 0f && local.x <= size.x && local.z >= 0f && local.z <= size.z;
        }

        // Whether a raycast hit is the engine's terrain itself (a tree can't stand on a rock or another mesh).
        internal static bool IsOwnTerrain(LevelDesignerEngine engine, Collider collider)
        {
            return engine.Terrain != null && collider is TerrainCollider && collider.gameObject == engine.Terrain.gameObject;
        }

        private static HashSet<int> OwnPrototypes(LevelDesignerEngine engine, TreePrototype[] prototypes)
        {
            var result = new HashSet<int>();
            for (var i = 0; i < prototypes.Length; i++)
            {
                if (prototypes[i].prefab != null && engine.TreePrefabs.Contains(prototypes[i].prefab))
                    result.Add(i);
            }

            return result;
        }
    }

    // Trees gathered during one placement call and written to the terrain in one go at its end.
    internal sealed class TreeBatch
    {
        private readonly LevelDesignerEngine engine;
        private readonly List<(GameObject prefab, Vector3 position, float angle, float width, float height)> trees =
            new List<(GameObject, Vector3, float, float, float)>();

        public TreeBatch(LevelDesignerEngine engine) => this.engine = engine;

        public int Count => trees.Count;

        public void Add(GameObject prefab, Vector3 position, float angle, float width, float height) =>
            trees.Add((prefab, position, angle, width, height));

        public void Write()
        {
            if (trees.Count == 0)
                return;

            var terrain = engine.Terrain;
            var data = engine.PrepareTerrainData();
            if (!Application.isPlaying)
            {
                TerrainGeneration.EditorRecordTerrain?.Invoke(data, "Place Trees");
                LevelDesignerEngine.EditorRecordChange?.Invoke(engine, "Place Trees");
            }

            var instances = new List<TreeInstance>(data.treeInstances);
            var prototypes = new List<TreePrototype>(data.treePrototypes);
            var prototypeCount = prototypes.Count;
            var origin = terrain.transform.position;
            var size = data.size;

            foreach (var tree in trees)
            {
                var index = prototypes.FindIndex(prototype => prototype.prefab == tree.prefab);
                if (index < 0)
                {
                    index = prototypes.Count;
                    prototypes.Add(new TreePrototype { prefab = tree.prefab, bendFactor = 1f });
                }

                if (!engine.TreePrefabs.Contains(tree.prefab))
                    engine.TreePrefabs.Add(tree.prefab);

                var local = tree.position - origin;
                instances.Add(new TreeInstance
                {
                    prototypeIndex = index,
                    position = new Vector3(local.x / size.x, local.y / size.y, local.z / size.z),
                    rotation = tree.angle * Mathf.Deg2Rad,
                    widthScale = tree.width,
                    heightScale = tree.height,
                    color = Color.white,
                    lightmapColor = Color.white,
                });
            }

            if (prototypes.Count != prototypeCount)
            {
                data.treePrototypes = prototypes.ToArray();
                data.RefreshPrototypes();
            }

            data.SetTreeInstances(instances.ToArray(), false);
            terrain.Flush();
            trees.Clear();
        }
    }
}
